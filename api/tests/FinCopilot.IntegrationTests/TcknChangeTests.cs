using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FinCopilot.Application.Auth;
using FinCopilot.Application.Consents;
using FinCopilot.Application.Users;
using FinCopilot.Domain.Consents;
using Microsoft.AspNetCore.WebUtilities;

namespace FinCopilot.IntegrationTests;

/// <summary>
/// TCKN düzeltme (bankada kimlik uyuşmazlığı, iptal kodu 08): SMS bileti + PIN, onaylı banka bağlantısı yokken.
/// </summary>
[Collection(ApiCollection.Name)]
public class TcknChangeTests(ApiFactory factory)
{
    private const string Pin = "482915";

    private sealed record User(HttpClient Client, string Phone, string Tckn);

    private async Task<User> UserWithTcknAsync()
    {
        var phone = TestUsers.NewPhone();
        var tckn = TestUsers.NewTckn();
        var client = await factory.RegisteredClientAsync(phone);
        (await client.PutAsJsonAsync("/me/tckn", new { tckn })).EnsureSuccessStatusCode();
        return new User(client, phone, tckn);
    }

    private async Task<string> TicketAsync(string phone)
    {
        var anon = factory.CreateClient();
        var otp = await (await anon.PostAsJsonAsync("/auth/otp", new { phone })).Content.ReadFromJsonAsync<RequestOtpResult>();
        var res = await anon.PostAsJsonAsync("/auth/otp/verify", new { phone, challengeId = otp!.ChallengeId, code = ApiFactory.OtpCode });
        return (await res.Content.ReadFromJsonAsync<VerifyOtpResult>())!.VerificationToken;
    }

    private static Task<HttpResponseMessage> ChangeAsync(User u, string tckn, string? pin, string? ticket) =>
        u.Client.PutAsJsonAsync("/me/tckn", new { tckn, pin, verificationToken = ticket });

    private static async Task<string?> CodeAsync(HttpResponseMessage res)
    {
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        return doc.RootElement.TryGetProperty("code", out var c) ? c.GetString() : null;
    }

    private static async Task<(Guid Id, string RizaNo, Uri GkdUrl)> CreateConsentAsync(User u)
    {
        var created = await (await u.Client.PostAsJsonAsync("/consents", new { hhsKod = ApiFactory.TestBankCode }))
            .Content.ReadFromJsonAsync<CreateConsentResult>();
        var uri = new Uri(created!.GkdUrl!);
        return (created.ConsentId, uri.AbsolutePath.Split('/').Last(), uri);
    }

    [Fact]
    public async Task Me_shows_masked_tckn()
    {
        var u = await UserWithTcknAsync();

        var me = (await u.Client.GetFromJsonAsync<MeDto>("/me"))!;

        Assert.Equal(u.Tckn[..3] + "******" + u.Tckn[^2..], me.TcknMasked);
    }

    [Fact]
    public async Task Change_needs_sms_ticket_and_pin()
    {
        var u = await UserWithTcknAsync();
        var newTckn = TestUsers.NewTckn();

        Assert.Equal("tckn_already_set", await CodeAsync(await ChangeAsync(u, newTckn, null, null)));
        Assert.Equal("tckn_already_set", await CodeAsync(await ChangeAsync(u, newTckn, Pin, null)));

        // Yanlış PIN: 403 (401 değil; istemci 401'de oturum yeniler ve isteği tekrarlar).
        var wrongPin = await ChangeAsync(u, newTckn, "999999", await TicketAsync(u.Phone));
        Assert.Equal(HttpStatusCode.Forbidden, wrongPin.StatusCode);
        Assert.Equal("invalid_pin", await CodeAsync(wrongPin));

        // Başka numaranın bileti geçmez.
        var otherTicket = await TicketAsync(TestUsers.NewPhone());
        Assert.Equal("verification_invalid", await CodeAsync(await ChangeAsync(u, newTckn, Pin, otherTicket)));

        var ticket = await TicketAsync(u.Phone);
        Assert.Equal(HttpStatusCode.NoContent, (await ChangeAsync(u, newTckn, Pin, ticket)).StatusCode);
        Assert.Equal(newTckn[^2..], (await u.Client.GetFromJsonAsync<MeDto>("/me"))!.TcknMasked![^2..]);

        // Bilet tek kullanımlık.
        Assert.Equal("verification_invalid", await CodeAsync(await ChangeAsync(u, TestUsers.NewTckn(), Pin, ticket)));
    }

    [Fact]
    public async Task Bank_rejected_identity_then_user_fixes_tckn_and_pending_consents_are_cancelled()
    {
        var u = await UserWithTcknAsync();

        // Bankada kimlik uyuşmadı: banka rızayı 08 ile iptal etti ve kullanıcıyı geri gönderdi.
        var rejected = await CreateConsentAsync(u);
        (factory.Hhs.Consents[rejected.RizaNo].Drm, factory.Hhs.Consents[rejected.RizaNo].IptalKodu) = ("I", "08");
        var back = await u.Client.PostAsJsonAsync($"/consents/{rejected.Id}/callback", new
        {
            rizaNo = rejected.RizaNo, drmKod = QueryHelpers.ParseQuery(rejected.GkdUrl.Query)["drmKod"].ToString(),
        });
        var dto = (await back.Content.ReadFromJsonAsync<ConsentDto>())!;
        Assert.Equal((RizaDurumu.YetkiIptal, "08"), (dto.RizaDrm, dto.RizaIptDtyKod));

        // Bu arada yarım kalmış başka bir rıza da var (B).
        var pending = await CreateConsentAsync(u);

        var newTckn = TestUsers.NewTckn();
        Assert.Equal(HttpStatusCode.NoContent, (await ChangeAsync(u, newTckn, Pin, await TicketAsync(u.Phone))).StatusCode);

        // Bekleyen rıza bankada 03 ile kapatıldı; yeni bağlantı yeni numarayla açılır.
        Assert.Equal(("I", "03"), (factory.Hhs.Consents[pending.RizaNo].Drm, factory.Hhs.Consents[pending.RizaNo].IptalKodu));
        var pendingDto = (await u.Client.GetFromJsonAsync<ConsentDto>($"/consents/{pending.Id}"))!;
        Assert.Equal(RizaDurumu.YetkiIptal, pendingDto.RizaDrm);

        var fresh = await CreateConsentAsync(u);
        Assert.Equal(newTckn, factory.Hhs.Consents[fresh.RizaNo].Request.Tckn);
    }

    [Fact]
    public async Task Change_is_blocked_while_a_bank_is_connected()
    {
        var u = await UserWithTcknAsync();
        var c = await CreateConsentAsync(u);
        (await u.Client.PostAsJsonAsync($"/consents/{c.Id}/callback", new
        {
            rizaNo = c.RizaNo, drmKod = QueryHelpers.ParseQuery(c.GkdUrl.Query)["drmKod"].ToString(),
            yetKod = factory.Hhs.Authorize(c.RizaNo),
        })).EnsureSuccessStatusCode();

        var res = await ChangeAsync(u, TestUsers.NewTckn(), Pin, await TicketAsync(u.Phone));

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Equal("tckn_change_blocked", await CodeAsync(res));
        Assert.Equal("K", factory.Hhs.Consents[c.RizaNo].Drm);
    }

    [Fact]
    public async Task Cannot_change_to_a_tckn_of_another_account()
    {
        var u = await UserWithTcknAsync();
        var other = await UserWithTcknAsync();

        var res = await ChangeAsync(u, other.Tckn, Pin, await TicketAsync(u.Phone));

        Assert.Equal("tckn_in_use", await CodeAsync(res));
    }
}
