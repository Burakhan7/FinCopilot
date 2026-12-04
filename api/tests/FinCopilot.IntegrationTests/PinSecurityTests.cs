using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FinCopilot.Application.Auth;
using Microsoft.EntityFrameworkCore;

namespace FinCopilot.IntegrationTests;

/// <summary>
/// SMS doğrulama bileti (/auth/otp/verify), uygulama kilidi (/auth/unlock) ve "PIN'imi unuttum" (/auth/pin/reset).
/// </summary>
[Collection(ApiCollection.Name)]
public class PinSecurityTests(ApiFactory factory)
{
    private const string Pin = "482915";
    private const string NewPin = "730418";
    private readonly HttpClient _client = factory.CreateClient();

    private async Task<VerifyOtpResult> VerifyPhoneAsync(string phone)
    {
        var otp = await (await _client.PostAsJsonAsync("/auth/otp", new { phone })).Content.ReadFromJsonAsync<RequestOtpResult>();
        var res = await _client.PostAsJsonAsync("/auth/otp/verify", new { phone, challengeId = otp!.ChallengeId, code = ApiFactory.OtpCode });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return (await res.Content.ReadFromJsonAsync<VerifyOtpResult>())!;
    }

    private Task<HttpResponseMessage> RegisterWithTicketAsync(string phone, string ticket, string deviceId = "cihaz-1") =>
        _client.PostAsJsonAsync("/auth/register", new { phone, verificationToken = ticket, pin = Pin, deviceId, platform = "android" });

    private async Task<(string Phone, AuthTokens Tokens)> RegisterAsync(string deviceId = "cihaz-1")
    {
        var phone = TestUsers.NewPhone();
        var ticket = await VerifyPhoneAsync(phone);
        var res = await RegisterWithTicketAsync(phone, ticket.VerificationToken, deviceId);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return (phone, (await res.Content.ReadFromJsonAsync<AuthTokens>())!);
    }

    private Task<HttpResponseMessage> UnlockAsync(string refreshToken, string pin, string deviceId = "cihaz-1") =>
        _client.PostAsJsonAsync("/auth/unlock", new { refreshToken, pin, deviceId });

    private Task<HttpResponseMessage> LoginAsync(string phone, string pin, string deviceId, string? verificationToken = null) =>
        _client.PostAsJsonAsync("/auth/login", new { phone, pin, deviceId, platform = "android", verificationToken });

    private Task<HttpResponseMessage> RefreshAsync(string refreshToken) =>
        _client.PostAsJsonAsync("/auth/refresh", new { refreshToken });

    private Task<HttpResponseMessage> ResetAsync(string phone, string ticket, string deviceId = "cihaz-1") =>
        _client.PostAsJsonAsync("/auth/pin/reset", new { phone, verificationToken = ticket, newPin = NewPin, deviceId, platform = "android" });

    private static async Task<string?> CodeAsync(HttpResponseMessage res)
    {
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        return doc.RootElement.TryGetProperty("code", out var c) ? c.GetString() : null;
    }

    [Fact]
    public async Task Verify_tells_whether_phone_is_registered()
    {
        var (phone, _) = await RegisterAsync();

        Assert.True((await VerifyPhoneAsync(phone)).Registered);
        Assert.False((await VerifyPhoneAsync(TestUsers.NewPhone())).Registered);
    }

    [Fact]
    public async Task Wrong_code_gives_no_ticket()
    {
        var phone = TestUsers.NewPhone();
        var otp = await (await _client.PostAsJsonAsync("/auth/otp", new { phone })).Content.ReadFromJsonAsync<RequestOtpResult>();

        var res = await _client.PostAsJsonAsync("/auth/otp/verify", new { phone, challengeId = otp!.ChallengeId, code = "000000" });

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal("otp_invalid", await CodeAsync(res));
    }

    [Fact]
    public async Task Ticket_is_single_use_and_bound_to_phone()
    {
        var phone = TestUsers.NewPhone();
        var ticket = (await VerifyPhoneAsync(phone)).VerificationToken;

        // Başka numara için kullanılamaz.
        var other = await RegisterWithTicketAsync(TestUsers.NewPhone(), ticket);
        Assert.Equal("verification_invalid", await CodeAsync(other));

        Assert.Equal(HttpStatusCode.OK, (await RegisterWithTicketAsync(phone, ticket)).StatusCode);
        var again = await RegisterWithTicketAsync(phone, ticket, "cihaz-2");
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        Assert.Equal("verification_invalid", await CodeAsync(again));
    }

    [Fact]
    public async Task Expired_ticket_is_rejected()
    {
        var phone = TestUsers.NewPhone();
        var ticket = (await VerifyPhoneAsync(phone)).VerificationToken;
        var hash = SecretHash.Sha256(ticket);
        await using (var db = factory.CreateDbContext())
            await db.OtpChallenges.Where(c => c.TicketHash == hash)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.TicketExpiresAt, DateTimeOffset.UtcNow.AddSeconds(-1)));

        Assert.Equal("verification_invalid", await CodeAsync(await RegisterWithTicketAsync(phone, ticket)));
    }

    [Fact]
    public async Task Same_ticket_used_concurrently_succeeds_only_once()
    {
        var phone = TestUsers.NewPhone();
        await RegisterWithTicketAsync(phone, (await VerifyPhoneAsync(phone)).VerificationToken);
        var ticket = (await VerifyPhoneAsync(phone)).VerificationToken;

        // Aynı bilet iki farklı yeni cihazdan aynı anda.
        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(i => LoginAsync(phone, Pin, $"yeni-{i}", ticket)));

        Assert.Single(results, r => r.StatusCode == HttpStatusCode.OK);
        Assert.All(results.Where(r => r.StatusCode != HttpStatusCode.OK),
            r => Assert.Contains(r.StatusCode, new[] { HttpStatusCode.BadRequest, HttpStatusCode.Conflict }));
    }

    [Fact]
    public async Task New_device_logs_in_with_ticket()
    {
        var (phone, _) = await RegisterAsync("eski");

        Assert.Equal("device_verification_required", await CodeAsync(await LoginAsync(phone, Pin, "yeni")));

        var ticket = (await VerifyPhoneAsync(phone)).VerificationToken;
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(phone, Pin, "yeni", ticket)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(phone, Pin, "yeni")).StatusCode);
    }

    [Fact]
    public async Task Wrong_pin_with_ticket_on_new_device_does_not_burn_the_ticket()
    {
        var (phone, _) = await RegisterAsync("eski");
        var ticket = (await VerifyPhoneAsync(phone)).VerificationToken;

        Assert.Equal("invalid_credentials", await CodeAsync(await LoginAsync(phone, "999999", "yeni", ticket)));
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(phone, Pin, "yeni", ticket)).StatusCode);
    }

    [Fact]
    public async Task Unlock_rotates_existing_session()
    {
        var (_, tokens) = await RegisterAsync();

        var res = await UnlockAsync(tokens.RefreshToken, Pin);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var unlocked = (await res.Content.ReadFromJsonAsync<AuthTokens>())!;

        Assert.NotEqual(tokens.RefreshToken, unlocked.RefreshToken);

        // Yeni oturum açılmadı: aynı oturum döndürüldü, kullanıcının tek oturumu var.
        var hash = SecretHash.Sha256(tokens.RefreshToken);
        await using var db = factory.CreateDbContext();
        var userId = await db.UserSessions.Where(s => s.PreviousRefreshTokenHash == hash).Select(s => s.UserId).SingleAsync();
        Assert.Equal(1, await db.UserSessions.CountAsync(s => s.UserId == userId));
        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(unlocked.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task Unlock_with_wrong_pin_reports_remaining_attempts_and_shares_lock_with_login()
    {
        var (phone, tokens) = await RegisterAsync();

        var wrong = await UnlockAsync(tokens.RefreshToken, "999999");
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal("invalid_pin", await CodeAsync(wrong));
        Assert.Contains("4 deneme", await wrong.Content.ReadAsStringAsync());

        for (var i = 0; i < 3; i++)
            await UnlockAsync(tokens.RefreshToken, "999999");
        // Beşinci hatalı deneme girişten: aynı sayaç.
        Assert.Equal((HttpStatusCode)423, (await LoginAsync(phone, "999999", "cihaz-1")).StatusCode);

        var right = await UnlockAsync(tokens.RefreshToken, Pin);
        Assert.Equal((HttpStatusCode)423, right.StatusCode);
        Assert.Equal("account_locked", await CodeAsync(right));
    }

    [Fact]
    public async Task Unlock_from_another_device_revokes_the_session()
    {
        var (_, tokens) = await RegisterAsync("telefonum");

        var stolen = await UnlockAsync(tokens.RefreshToken, Pin, "baska-cihaz");

        Assert.Equal("invalid_refresh_token", await CodeAsync(stolen));
        Assert.Equal(HttpStatusCode.Unauthorized, (await UnlockAsync(tokens.RefreshToken, Pin, "telefonum")).StatusCode);
    }

    [Fact]
    public async Task Unlock_with_rotated_refresh_token_is_reuse()
    {
        var (_, tokens) = await RegisterAsync();
        var rotated = (await (await RefreshAsync(tokens.RefreshToken)).Content.ReadFromJsonAsync<AuthTokens>())!;

        Assert.Equal(HttpStatusCode.Unauthorized, (await UnlockAsync(tokens.RefreshToken, Pin)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await UnlockAsync(rotated.RefreshToken, Pin)).StatusCode);
    }

    [Fact]
    public async Task Pin_reset_unlocks_and_ends_all_sessions()
    {
        var (phone, phoneSession) = await RegisterAsync("telefon");
        var tablet = (await (await LoginAsync(phone, Pin, "tablet", (await VerifyPhoneAsync(phone)).VerificationToken))
            .Content.ReadFromJsonAsync<AuthTokens>())!;
        for (var i = 0; i < 5; i++)
            await LoginAsync(phone, "999999", "telefon");
        Assert.Equal((HttpStatusCode)423, (await LoginAsync(phone, Pin, "telefon")).StatusCode);

        var res = await ResetAsync(phone, (await VerifyPhoneAsync(phone)).VerificationToken, "telefon");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var fresh = (await res.Content.ReadFromJsonAsync<AuthTokens>())!;

        // Bütün eski oturumlar kapandı, yenisi çalışıyor.
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(phoneSession.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(tablet.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await UnlockAsync(fresh.RefreshToken, NewPin, "telefon")).StatusCode);

        // Kilit kalktı; eski PIN geçmez, yenisi geçer (tablet hâlâ kayıtlı cihaz).
        Assert.Equal("invalid_credentials", await CodeAsync(await LoginAsync(phone, Pin, "tablet")));
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(phone, NewPin, "tablet")).StatusCode);

        await using var db = factory.CreateDbContext();
        var reasons = await db.UserSessions
            .Where(s => s.RevokedAt != null && db.Users.Any(u => u.Id == s.UserId && u.Phone == PhoneNumber.Normalize(phone)))
            .Select(s => s.RevokeReason).ToListAsync();
        Assert.Equal(2, reasons.Count(r => r == "pin_reset"));
    }

    [Fact]
    public async Task Pin_reset_on_new_device_registers_it()
    {
        var (phone, _) = await RegisterAsync("eski");

        Assert.Equal(HttpStatusCode.OK, (await ResetAsync(phone, (await VerifyPhoneAsync(phone)).VerificationToken, "yeni")).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(phone, NewPin, "yeni")).StatusCode);
    }

    [Fact]
    public async Task Pin_reset_needs_registered_phone_and_valid_ticket()
    {
        var unknown = TestUsers.NewPhone();
        var notFound = await ResetAsync(unknown, (await VerifyPhoneAsync(unknown)).VerificationToken);
        Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
        Assert.Equal("user_not_found", await CodeAsync(notFound));

        var (phone, _) = await RegisterAsync();
        var forged = await ResetAsync(phone, new string('A', 43));
        Assert.Equal("verification_invalid", await CodeAsync(forged));
    }

    [Fact]
    public async Task Pin_reset_rejects_weak_pin()
    {
        var (phone, _) = await RegisterAsync();

        var res = await _client.PostAsJsonAsync("/auth/pin/reset", new
        {
            phone, verificationToken = (await VerifyPhoneAsync(phone)).VerificationToken, newPin = "111111", deviceId = "cihaz-1", platform = "android",
        });

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Contains("NewPin", await res.Content.ReadAsStringAsync());
    }
}
