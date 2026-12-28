using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FinCopilot.Application.Sync;
using FinCopilot.Domain.Consents;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Abstractions;

namespace FinCopilot.E2ETests;

/// <summary>
/// D17: Mock geçmişi sabittir, her gün yalnız yeni gün eklenir. Ece (Marmara 9003, yılda ~1050 hesap hareketi) Mock'un
/// veri saati dünken bağlanır; ertesi gün zamanlı senkron yalnız ilk senkrondaki Mock saatinden sonraki hareketleri
/// getirir, eskiler değişmez, çift kayıt olmaz. Beklenen yeni satırlar Mock'un kendi verisinden (test ucu) hesaplanır.
/// Veri saati yalnız Mock'un veri uçlarını etkiler; rıza, token ve kota gerçek saatle çalışır (backend de gerçek saatte).
/// </summary>
[Collection(E2ECollection.Name)]
public class HistoryE2ETests(E2EEnvironment env, ITestOutputHelper output)
{
    private const string Ece = "10000000696";

    private sealed record Row(string HspRef, string IslNo, decimal Amount, string Direction, DateTimeOffset OccurredAt,
        string? IslTur, string? IslAmc, string? Description, string? Counterparty);

    [Fact]
    public async Task Next_day_sync_adds_only_movements_after_the_first_sync_and_keeps_the_old_ones()
    {
        using var mock = env.CreateMockClient();
        // Zamanlı senkron son 24 saati çeker (SystemWindow); ilk senkrondaki Mock saati bu pencerenin içinde kalmalı.
        // "Dün bu saat" + 20 dk: aradaki ~1 gün (dünün geç saatleri + bugün) ikinci senkronda gelir.
        var t1 = Truncate(DateTimeOffset.Now.ToOffset(TimeSpan.FromHours(3)).AddDays(-1).AddMinutes(20));
        await FreezeAsync(mock, t1);
        try
        {
            var user = await AppUser.RegisterAsync(env, "Ece Kurt", Ece);
            var bank = new BankUser(env, Ece);
            var started = await user.StartConnectingAsync("9003");
            var link = await bank.CompleteRedirectGkdAsync(started.GkdUrl!);
            Assert.Equal("K", (await user.ReturnFromBankAsync(started.ConsentId, link)).RizaDrm);
            var loaded = await Eventually.GetAsync(() => user.ConsentAsync(started.ConsentId),
                c => c.LastSync is { Kind: SyncKind.Backfill, Status: SyncStatus.Succeeded or SyncStatus.Failed }, "ilk yükleme");
            Assert.Equal(SyncStatus.Succeeded, loaded.LastSync!.Status);

            Guid userId;
            DateTimeOffset? consentFrom;
            await using (var db = env.CreateDbContext())
                (userId, consentFrom) = await db.Consents.Where(c => c.Id == started.ConsentId)
                    .Select(c => new ValueTuple<Guid, DateTimeOffset?>(c.UserId, c.HesapIslBslZmn)).SingleAsync();
            await env.WaitForEnrichmentAsync(userId);

            var before = await RowsAsync(started.ConsentId);
            Assert.NotEmpty(before);
            Assert.All(before, r => Assert.True(r.OccurredAt <= t1, $"{r.IslNo} {r.OccurredAt:o} ilk senkronun Mock saatinden sonra"));
            // Mock'un ilk senkronda rıza aralığında gösterdiği her şey backend'de (birebir). Mock'un geçmişi doğum günü − 365'in
            // başından, rıza ise gerçek saatle şimdi − 365 günden başlar: aradaki saatler ilk yüklemede doğru olarak gelmez.
            // Alt sınır backend'inki (SyncService.Window: HesapIslBslZmn + 1 dk, istekte saniyeye yuvarlanır, Mock'ta dahil);
            // test ucu alt sınırı hariç tuttuğu için 1 sn geriden.
            Assert.NotNull(consentFrom);
            var mockBefore = await MockRowsAsync(mock, Truncate(consentFrom.Value.AddMinutes(1)).AddSeconds(-1), t1);
            Assert.Equal(mockBefore.Select(r => r.IslNo).Order(), before.Select(r => r.IslNo).Order());

            // Ertesi gün: Mock'un saati ileri (gerçek ana yakın, sabit: beklenen satırlar kesin hesaplansın).
            var t2 = Truncate(DateTimeOffset.Now.ToOffset(TimeSpan.FromHours(3)));
            await FreezeAsync(mock, t2);
            Assert.True(DateTimeOffset.Now - SyncService.SystemWindow < t1, "zamanlı senkron penceresi ilk senkronun Mock saatini kapsamıyor");
            await using (var scope = env.Services.CreateAsyncScope())
                Assert.Equal(SyncStatus.Succeeded,
                    await scope.ServiceProvider.GetRequiredService<SyncService>().ScheduledSyncAsync(started.ConsentId, default));
            await env.WaitForEnrichmentAsync(userId);

            var after = await RowsAsync(started.ConsentId);
            var expected = await MockRowsAsync(mock, t1, t2);
            var oldIds = before.Select(r => r.IslNo).ToHashSet();
            var added = after.Where(r => !oldIds.Contains(r.IslNo)).ToList();
            output.WriteLine($"Mock saati {t1:o} → {t2:o}: ilk senkronda {before.Count} hareket, ikinci senkronda " +
                             $"Mock'a göre beklenen {expected.Count}, backend'e eklenen {added.Count}");

            Assert.NotEmpty(expected);
            Assert.Equal(expected.OrderBy(r => r.IslNo), added.OrderBy(r => r.IslNo));
            Assert.All(added, r => Assert.True(r.OccurredAt > t1, $"{r.IslNo} {r.OccurredAt:o} ilk senkronun Mock saatinden önce"));
            // Eskiler aynen duruyor, çift kayıt yok.
            Assert.Equal(before.OrderBy(r => r.IslNo), after.Where(r => oldIds.Contains(r.IslNo)).OrderBy(r => r.IslNo));
            Assert.Equal(after.Count, after.Select(r => (r.HspRef, r.IslNo)).Distinct().Count());
            await using (var db = env.CreateDbContext())
            {
                var cards = db.Cards.Where(c => c.ConsentId == started.ConsentId).Select(c => c.Id);
                var cardRows = await db.CardTransactions.Where(m => cards.Contains(m.CardId)).Select(m => new { m.CardId, m.IslemNo }).ToListAsync();
                Assert.NotEmpty(cardRows);
                Assert.Equal(cardRows.Count, cardRows.Distinct().Count());
            }
        }
        finally
        {
            (await mock.DeleteAsync($"_mock/test/saat/{Ece}")).EnsureSuccessStatusCode();
        }
    }

    private static DateTimeOffset Truncate(DateTimeOffset t) => new(t.Ticks - t.Ticks % TimeSpan.TicksPerSecond, t.Offset);

    private static async Task FreezeAsync(HttpClient mock, DateTimeOffset when)
    {
        var res = await mock.PutAsJsonAsync($"_mock/test/saat/{Ece}", new { zaman = when.ToString("yyyy-MM-ddTHH:mm:sszzz") });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    private async Task<List<Row>> RowsAsync(Guid consentId)
    {
        await using var db = env.CreateDbContext();
        return await db.Transactions
            .Join(db.Accounts.Where(a => a.ConsentId == consentId), t => t.AccountId, a => a.Id, (t, a) => new Row(
                a.HspRef, t.IslNo, t.Amount, t.Direction, t.OccurredAt, t.IslTur, t.IslAmc, t.DescriptionRaw, t.CounterpartyName))
            .ToListAsync();
    }

    /// <summary>Mock'un kendi verisi: bas &lt; islGrckZaman ≤ bts (veri saatine kadar), ÖHVPS biçiminden.</summary>
    private static async Task<List<Row>> MockRowsAsync(HttpClient mock, DateTimeOffset bas, DateTimeOffset bts)
    {
        var q = $"bas={Uri.EscapeDataString(bas.ToString("o"))}&bts={Uri.EscapeDataString(bts.ToString("o"))}";
        var doc = await mock.GetFromJsonAsync<JsonElement>($"_mock/test/islemler/{Ece}?{q}");
        var rows = new List<Row>();
        foreach (var acc in doc.GetProperty("hesaplar").EnumerateObject())
            foreach (var item in acc.Value.EnumerateArray())
            {
                var t = item.GetProperty("islTml");
                var d = item.TryGetProperty("islDty", out var dty) ? dty : default;
                rows.Add(new Row(acc.Name, t.GetProperty("islNo").GetString()!, decimal.Parse(t.GetProperty("islTtr").GetString()!,
                        System.Globalization.CultureInfo.InvariantCulture), t.GetProperty("brcAlc").GetString()!,
                    DateTimeOffset.Parse(t.GetProperty("islGrckZaman").GetString()!, System.Globalization.CultureInfo.InvariantCulture),
                    Str(t, "islTur"), Str(t, "islAmc"), Str(t, "islAcklm"), Str(d, "odmKsnm")));
            }
        return rows;
    }

    private static string? Str(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
