using System.Net;
using System.Net.Http.Json;
using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Consents;
using FinCopilot.Application.Sync;
using FinCopilot.Domain.Consents;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinCopilot.IntegrationTests;

/// <summary>
/// Worker kapalıyken oluşan senkron boşluğu: zamanlı senkron (PSU-Initiated=H) 24 saatten geriye gidemez;
/// boşluk kullanıcı yenilemesiyle (POST /sync → PSU-Initiated=E) kapanır.
/// </summary>
[Collection(ApiCollection.Name)]
public class RefreshTests(ApiFactory factory)
{
    private sealed record Connected(HttpClient Client, Guid ConsentId, string RizaNo, FakeHhsClient.State Bank);

    private async Task<Connected> ConnectAndBackfillAsync()
    {
        var client = await factory.RegisteredClientWithTcknAsync();
        var created = await (await client.PostAsJsonAsync("/consents", new { hhsKod = ApiFactory.TestBankCode })).Content.ReadFromJsonAsync<CreateConsentResult>();
        var uri = new Uri(created!.GkdUrl!);
        var rizaNo = uri.AbsolutePath.Split('/').Last();
        var bank = factory.Hhs.Consents[rizaNo];
        bank.Data = SyncTests.SampleData(DateTimeOffset.UtcNow);
        (await client.PostAsJsonAsync($"/consents/{created.ConsentId}/callback", new
        {
            rizaNo, drmKod = QueryHelpers.ParseQuery(uri.Query)["drmKod"].ToString(), yetKod = factory.Hhs.Authorize(rizaNo),
        })).EnsureSuccessStatusCode();
        Assert.Equal(SyncStatus.Succeeded, await Sync(s => s.BackfillAsync(created.ConsentId, default)));
        return new Connected(client, created.ConsentId, rizaNo, bank);
    }

    private async Task<string> Sync(Func<SyncService, Task<string>> run)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await run(scope.ServiceProvider.GetRequiredService<SyncService>());
    }

    /// <summary>İlk yükleme 30 gün önce yapılmış ve Worker o günden beri kapalıymış gibi; bu arada bankada yeni hareketler oldu.</summary>
    private async Task<DateTimeOffset> SimulateWorkerDownFor30DaysAsync(Connected c)
    {
        var now = DateTimeOffset.UtcNow;
        var lastSynced = now.AddDays(-30);
        await using (var db = factory.CreateDbContext())
            await db.SyncJobs.Where(j => j.ConsentId == c.ConsentId)
                .ExecuteUpdateAsync(s => s.SetProperty(j => j.WindowEnd, lastSynced));

        c.Bank.Data.Transactions["A1"].Add(new HhsTransaction("T-GAP", "RG", 4500m, "TRY", now.AddDays(-20), "D", "B", "FAST", "01", "FAST - KIRA EKIM", null, null, null));
        // Kart hareketi dönem bazlı: -2 ekstresinde. Zamanlı senkron yalnız 0, 99, -1'i çeker; kullanıcı yenilemesi boşluk
        // kadar (30 gün → 2 dönem) geriye iner.
        c.Bank.Data.CardTransactions["K1"].Add(new HhsCardTransaction("C-GAP", now.AddDays(-28), 349.90m, "TRY", "B", "SPOTIFY", "5815", -2));
        return lastSynced;
    }

    private async Task<(bool Tx, bool CardTx)> GapDataPresentAsync(Guid consentId)
    {
        await using var db = factory.CreateDbContext();
        return (
            await db.Transactions.AnyAsync(t => t.IslNo == "T-GAP" && db.Accounts.Any(a => a.Id == t.AccountId && a.ConsentId == consentId)),
            await db.CardTransactions.AnyAsync(m => m.IslemNo == "C-GAP" && db.Cards.Any(k => k.Id == m.CardId && k.ConsentId == consentId)));
    }

    [Fact]
    public async Task Scheduled_sync_cannot_close_a_long_gap_but_user_refresh_does()
    {
        var c = await ConnectAndBackfillAsync();
        var lastSynced = await SimulateWorkerDownFor30DaysAsync(c);

        // Worker geri geldi: zamanlı senkron sadece son 24 saati çekebilir.
        Assert.Equal(SyncStatus.Succeeded, await Sync(s => s.ScheduledSyncAsync(c.ConsentId, default)));
        Assert.Equal((false, false), await GapDataPresentAsync(c.ConsentId));

        // Boşluk görünür kalır: zamanlı senkron "şimdi"ye kadar çekse de kapsama 30 gün önce kopuk.
        var before = (await c.Client.GetFromJsonAsync<ConsentDto>($"/consents/{c.ConsentId}"))!;
        Assert.Equal(lastSynced, before.SyncedUntil!.Value, TimeSpan.FromSeconds(1));

        // Kullanıcı uygulamayı açtı / aşağı çekti.
        var res = await c.Client.PostAsync("/sync", null);
        Assert.Equal(HttpStatusCode.Accepted, res.StatusCode);
        Assert.Contains(c.ConsentId, (await res.Content.ReadFromJsonAsync<RefreshRequestDto>())!.Queued);
        Assert.Contains(c.ConsentId, factory.Jobs.UserRefreshes);

        while (c.Bank.Calls.TryDequeue(out _)) { }
        Assert.Equal(SyncStatus.Succeeded, await Sync(s => s.UserRefreshAsync(c.ConsentId, default)));

        Assert.Equal((true, true), await GapDataPresentAsync(c.ConsentId));
        // Kullanıcı tetikli (E), 30 günlük pencereler, kapsamanın sonundan (1 saat örtüşmeyle) başlayarak.
        var windows = c.Bank.Calls.Where(x => x.Window is not null).Select(x => x.Window!).ToList();
        Assert.All(c.Bank.Calls, call => Assert.True(call.Psu));
        Assert.All(windows, w => Assert.True(w.End - w.Start <= SyncService.PsuWindow));
        Assert.Equal(lastSynced - SyncService.RefreshOverlap, windows.Min(w => w.Start), TimeSpan.FromSeconds(1));

        var after = (await c.Client.GetFromJsonAsync<ConsentDto>($"/consents/{c.ConsentId}"))!;
        Assert.True(after.SyncedUntil > DateTimeOffset.UtcNow.AddMinutes(-1), $"kapsama bugüne gelmeli: {after.SyncedUntil}");
        Assert.Equal((SyncKind.UserRefresh, SyncStatus.Succeeded), (after.LastSync!.Kind, after.LastSync.Status));
    }

    [Fact]
    public async Task Refresh_is_not_repeated_within_cooldown()
    {
        var c = await ConnectAndBackfillAsync();
        await c.Client.PostAsync("/sync", null);
        await Sync(s => s.UserRefreshAsync(c.ConsentId, default));

        var again = (await (await c.Client.PostAsync("/sync", null)).Content.ReadFromJsonAsync<RefreshRequestDto>())!;

        Assert.DoesNotContain(c.ConsentId, again.Queued);
        Assert.Contains(c.ConsentId, again.Skipped);
    }

    [Fact]
    public async Task Refresh_only_touches_own_connected_banks_and_requires_login()
    {
        var c = await ConnectAndBackfillAsync();
        var stranger = await factory.RegisteredClientAsync();

        var dto = (await (await stranger.PostAsync("/sync", null)).Content.ReadFromJsonAsync<RefreshRequestDto>())!;

        Assert.Empty(dto.Queued);
        Assert.Empty(dto.Skipped);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().PostAsync("/sync", null)).StatusCode);
        Assert.NotNull((await c.Client.GetFromJsonAsync<ConsentDto>($"/consents/{c.ConsentId}"))!.SyncedUntil);
    }
}
