using System.Net;
using System.Net.Http.Json;
using FinCopilot.Application.Consents;
using FinCopilot.Application.Sync;
using FinCopilot.Domain.Consents;
using FinCopilot.Domain.Enrichment;
using FinCopilot.Domain.Outputs;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinCopilot.IntegrationTests;

/// <summary>
/// D23 izin yenileme ve yeniden bağlama: hesap ve kart satırları yeni izne taşınır (kimlikler, hareketler, kullanıcı düzeltmeleri,
/// ekstreler aynı); bankanın eski izni onayda iptal etmesi (01) yeni iznin jetonundan önce ya da sonra gelebilir, sonuç aynı.
/// </summary>
[Collection(ApiCollection.Name)]
public class ConsentRenewalTests(ApiFactory factory)
{
    private sealed record Pending(Guid ConsentId, string RizaNo, string DrmKod);
    private static readonly int Kira = CategoryCatalog.IdOf("kira");

    private static readonly FakeHhsClient.BankData Data = SyncTests.SampleData(DateTimeOffset.UtcNow);

    private async Task<Pending> StartAsync(HttpClient client, bool renew, FakeHhsClient.BankData? data = null)
    {
        var res = await client.PostAsJsonAsync("/consents", new { hhsKod = ApiFactory.TestBankCode, renew });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var created = (await res.Content.ReadFromJsonAsync<CreateConsentResult>())!;
        var uri = new Uri(created.GkdUrl!);
        var rizaNo = uri.AbsolutePath.Split('/').Last();
        factory.Hhs.Consents[rizaNo].Data = data ?? Data;
        return new Pending(created.ConsentId, rizaNo, QueryHelpers.ParseQuery(uri.Query)["drmKod"].ToString());
    }

    private async Task CompleteAsync(HttpClient client, Pending p, string? yetKod = null)
    {
        var res = await client.PostAsJsonAsync($"/consents/{p.ConsentId}/callback", new { rizaNo = p.RizaNo, drmKod = p.DrmKod, yetKod = yetKod ?? factory.Hhs.Authorize(p.RizaNo) });
        res.EnsureSuccessStatusCode();
    }

    private async Task BackfillAsync(Guid consentId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        Assert.Equal(SyncStatus.Succeeded, await scope.ServiceProvider.GetRequiredService<SyncService>().BackfillAsync(consentId, default));
    }

    private async Task<(HttpClient Client, Pending First, Guid UserId)> ConnectedAsync()
    {
        var client = await factory.RegisteredClientWithTcknAsync();
        var first = await StartAsync(client, renew: false);
        await CompleteAsync(client, first);
        await BackfillAsync(first.ConsentId);
        await using var db = factory.CreateDbContext();
        var userId = await db.Consents.Where(c => c.Id == first.ConsentId).Select(c => c.UserId).SingleAsync();
        return (client, first, userId);
    }

    private sealed record Snapshot(List<(Guid Id, Guid ConsentId, bool Active)> Accounts, List<(Guid Id, Guid ConsentId, bool Active)> Cards,
        int Transactions, int CardTransactions, int Statements);

    private async Task<Snapshot> SnapshotAsync(Guid userId)
    {
        await using var db = factory.CreateDbContext();
        var accounts = (await db.Accounts.Where(a => a.UserId == userId).OrderBy(a => a.HspRef).Select(a => new { a.Id, a.ConsentId, a.IsActive }).ToListAsync())
            .Select(a => (a.Id, a.ConsentId, a.IsActive)).ToList();
        var cards = (await db.Cards.Where(c => c.UserId == userId).OrderBy(c => c.KartRef).Select(c => new { c.Id, c.ConsentId, c.IsActive }).ToListAsync())
            .Select(c => (c.Id, c.ConsentId, c.IsActive)).ToList();
        var ids = accounts.Select(a => a.Id).ToList();
        var cardIds = cards.Select(c => c.Id).ToList();
        return new Snapshot(accounts, cards,
            await db.Transactions.CountAsync(t => ids.Contains(t.AccountId)),
            await db.CardTransactions.CountAsync(t => cardIds.Contains(t.CardId)),
            await db.CardStatements.CountAsync(s => cardIds.Contains(s.CardId)));
    }

    [Fact]
    public async Task Renewal_moves_rows_to_the_new_consent_and_keeps_ids_transactions_and_corrections()
    {
        var (client, first, userId) = await ConnectedAsync();
        var before = await SnapshotAsync(userId);
        Guid corrected;
        await using (var db = factory.CreateDbContext())
        {
            var tx = await db.Transactions.FirstAsync(t => t.AccountId == before.Accounts[0].Id);
            (tx.CategoryId, tx.CategorySource, corrected) = (Kira, "user", tx.Id);
            db.Alerts.Add(new Alert
            {
                UserId = userId, Type = AlertType.ConsentExpiring, Severity = "warning", Title = "Bitiyor", Payload = "{}",
                DedupeKey = $"{AlertType.ConsentExpiring}:{first.ConsentId}", CreatedAt = DateTimeOffset.UtcNow,
            });
            await db.SaveChangesAsync();
        }

        // Yenileme alanı olmadan bugünkü davranış.
        var plain = await client.PostAsJsonAsync("/consents", new { hhsKod = ApiFactory.TestBankCode });
        Assert.Equal(HttpStatusCode.Conflict, plain.StatusCode);
        Assert.Contains("consent_already_active", await plain.Content.ReadAsStringAsync());

        var renewal = await StartAsync(client, renew: true);
        // Onaya kadar eski izin bağlı ve veri akıyor.
        var list = (await client.GetFromJsonAsync<List<ConsentDto>>("/consents"))!;
        Assert.Equal(RizaDurumu.YetkiKullanildi, list.Single(c => c.Id == first.ConsentId).RizaDrm);
        Assert.Equal(RizaDurumu.YetkiBekleniyor, list.Single(c => c.Id == renewal.ConsentId).RizaDrm);

        await CompleteAsync(client, renewal);
        await using (var db = factory.CreateDbContext())
        {
            var old = await db.Consents.Include(c => c.Token).SingleAsync(c => c.Id == first.ConsentId);
            Assert.Equal((RizaDurumu.YetkiIptal, RizaIptalKodu.YeniRiza), (old.RizaDrm, old.RizaIptDtyKod));
            Assert.Null(old.Token);
            Assert.NotNull(await db.Alerts.Where(a => a.UserId == userId && a.Type == AlertType.ConsentExpiring).Select(a => a.ResolvedAt).SingleAsync());
            // Son eşitleme ve KMH veri başlangıcı bütün izinlerin pencerelerinden: yeni iznin ilk yüklemesi bitmeden de dolu.
            var from = await SyncService.CoverageFromAsync(db, [first.ConsentId, renewal.ConsentId], default);
            Assert.Equal(from[first.ConsentId], from[renewal.ConsentId]);
        }
        var renewed = (await client.GetFromJsonAsync<List<ConsentDto>>("/consents"))!.Single(c => c.Id == renewal.ConsentId);
        Assert.NotNull(renewed.SyncedUntil);

        await BackfillAsync(renewal.ConsentId);
        var after = await SnapshotAsync(userId);
        Assert.Equal(before.Accounts.Select(a => a.Id), after.Accounts.Select(a => a.Id));
        Assert.All(after.Accounts.Concat(after.Cards), r => Assert.Equal((renewal.ConsentId, true), (r.ConsentId, r.Active)));
        Assert.Equal(before.Cards.Select(c => c.Id), after.Cards.Select(c => c.Id));
        Assert.Equal((before.Transactions, before.CardTransactions, before.Statements), (after.Transactions, after.CardTransactions, after.Statements));
        await using (var db = factory.CreateDbContext())
        {
            var tx = await db.Transactions.SingleAsync(t => t.Id == corrected);
            Assert.Equal((Kira, "user"), (tx.CategoryId, tx.CategorySource));
        }
    }

    [Fact]
    public async Task Cancellation_of_the_old_consent_arriving_before_the_new_token_ends_the_same()
    {
        var (client, first, userId) = await ConnectedAsync();
        var before = await SnapshotAsync(userId);
        var renewal = await StartAsync(client, renew: true);
        var yetKod = factory.Hhs.Authorize(renewal.RizaNo); // banka eski izni 01 ile iptal etti

        // İptal önce işlenir (olay → durum tazeleme): eski izin kapanır, satırlar pasifleşir.
        var old = (await client.GetFromJsonAsync<ConsentDto>($"/consents/{first.ConsentId}"))!;
        Assert.Equal(RizaDurumu.YetkiIptal, old.RizaDrm);
        Assert.All((await SnapshotAsync(userId)).Accounts, a => Assert.False(a.Active));

        await CompleteAsync(client, renewal, yetKod);
        var after = await SnapshotAsync(userId);
        Assert.Equal(before.Accounts.Select(a => a.Id), after.Accounts.Select(a => a.Id));
        Assert.All(after.Accounts.Concat(after.Cards), r => Assert.Equal((renewal.ConsentId, true), (r.ConsentId, r.Active)));
    }

    [Fact]
    public async Task Giving_up_or_bank_rejection_keeps_the_old_consent_connected()
    {
        var (client, first, userId) = await ConnectedAsync();
        var before = await SnapshotAsync(userId);

        // Kullanıcı vazgeçer: bekleyen yeni izin kaldırılır.
        var renewal = await StartAsync(client, renew: true);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/consents/{renewal.ConsentId}")).StatusCode);
        // Bankada reddeder.
        var rejected = await StartAsync(client, renew: true);
        factory.Hhs.CancelAtBank(rejected.RizaNo, "04");
        Assert.Equal(RizaDurumu.YetkiIptal, (await client.GetFromJsonAsync<ConsentDto>($"/consents/{rejected.ConsentId}"))!.RizaDrm);

        var list = (await client.GetFromJsonAsync<List<ConsentDto>>("/consents"))!;
        Assert.Equal(RizaDurumu.YetkiKullanildi, list.Single(c => c.Id == first.ConsentId).RizaDrm);
        Assert.Equal(before.Accounts, (await SnapshotAsync(userId)).Accounts);
        await using var scope = factory.Services.CreateAsyncScope();
        Assert.Equal(SyncStatus.Succeeded, await scope.ServiceProvider.GetRequiredService<SyncService>().ScheduledSyncAsync(first.ConsentId, default));
    }

    [Fact]
    public async Task Account_not_selected_in_the_renewal_becomes_inactive_and_is_kept()
    {
        var (client, _, userId) = await ConnectedAsync();
        var before = await SnapshotAsync(userId);
        var onlyA1 = new FakeHhsClient.BankData
        {
            Accounts = [.. Data.Accounts.Where(a => a.HspRef == "A1")], Balances = [.. Data.Balances.Where(b => b.HspRef == "A1")],
            Transactions = new() { ["A1"] = Data.Transactions["A1"] }, Cards = Data.Cards, CardDetails = Data.CardDetails,
            CardTransactions = Data.CardTransactions,
        };
        var renewal = await StartAsync(client, renew: true, onlyA1);
        await CompleteAsync(client, renewal);
        await BackfillAsync(renewal.ConsentId);

        var after = await SnapshotAsync(userId);
        Assert.Equal(before.Accounts.Select(a => a.Id), after.Accounts.Select(a => a.Id)); // A2 silinmedi
        Assert.Equal([true, false], after.Accounts.Select(a => a.Active));
        Assert.Equal(before.Transactions, after.Transactions);
    }

    [Fact]
    public async Task Removing_and_reconnecting_brings_the_history_back_without_duplicates()
    {
        var (client, first, userId) = await ConnectedAsync();
        var before = await SnapshotAsync(userId);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/consents/{first.ConsentId}")).StatusCode);
        Assert.All((await SnapshotAsync(userId)).Accounts, a => Assert.False(a.Active));

        var again = await StartAsync(client, renew: false);
        await CompleteAsync(client, again);
        await BackfillAsync(again.ConsentId);
        var after = await SnapshotAsync(userId);
        Assert.Equal(before.Accounts.Select(a => a.Id), after.Accounts.Select(a => a.Id));
        Assert.All(after.Accounts.Concat(after.Cards), r => Assert.Equal((again.ConsentId, true), (r.ConsentId, r.Active)));
        Assert.Equal((before.Transactions, before.CardTransactions, before.Statements), (after.Transactions, after.CardTransactions, after.Statements));
    }

    [Fact]
    public async Task Failure_while_saving_the_connection_leaves_the_old_consent_untouched()
    {
        var (client, first, userId) = await ConnectedAsync();
        var before = await SnapshotAsync(userId);
        var renewal = await StartAsync(client, renew: true);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<Application.Abstractions.IAppDbContext>();
            var consents = scope.ServiceProvider.GetRequiredService<ConsentService>();
            var consent = await db.Consents.Include(c => c.Token).SingleAsync(c => c.Id == renewal.ConsentId);
            consents.StoreTokens(consent, new Application.Abstractions.HhsToken("a", TimeSpan.FromMinutes(5), "r", TimeSpan.FromDays(1)));
            consent.GkdYontem = "YY"; // aynı SaveChanges'te sütun sınırını aşar: kayıt hatası
            await Assert.ThrowsAsync<DbUpdateException>(async () =>
            {
                // Callback'in yaptığı gibi: durum uygulanır, sonra kaydedilir.
                await consents.ApplyStatusAsync(consent, RizaDurumu.YetkiKullanildi, null, default);
                await db.SaveChangesAsync();
            });
        }

        await using (var db = factory.CreateDbContext())
        {
            var old = await db.Consents.Include(c => c.Token).SingleAsync(c => c.Id == first.ConsentId);
            Assert.Equal((RizaDurumu.YetkiKullanildi, (string?)null), (old.RizaDrm, old.RizaIptDtyKod));
            Assert.NotNull(old.Token);
            var renewed = await db.Consents.Include(c => c.Token).SingleAsync(c => c.Id == renewal.ConsentId);
            Assert.Equal(RizaDurumu.YetkiBekleniyor, renewed.RizaDrm);
            Assert.Null(renewed.Token);
        }
        var after = await SnapshotAsync(userId);
        Assert.Equal(before.Accounts, after.Accounts);
        Assert.Equal(before.Cards, after.Cards);
        await using var sync = factory.Services.CreateAsyncScope();
        Assert.Equal(SyncStatus.Succeeded, await sync.ServiceProvider.GetRequiredService<SyncService>().ScheduledSyncAsync(first.ConsentId, default));
    }
}
