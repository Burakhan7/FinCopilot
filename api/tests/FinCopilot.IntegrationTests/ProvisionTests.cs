using System.Net.Http.Json;
using FinCopilot.Application.Abstractions;
using FinCopilot.Application.BankData;
using FinCopilot.Application.Consents;
using FinCopilot.Application.Sync;
using FinCopilot.Domain.BankData;
using FinCopilot.Domain.Consents;
using FinCopilot.Domain.Enrichment;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinCopilot.IntegrationTests;

/// <summary>Provizyon (99) kesinleşme, iptal ve toplamlar (D1); kapanmış dönemin bir kez çekilmesi (D6).</summary>
[Collection(ApiCollection.Name)]
public class ProvisionTests(ApiFactory factory)
{
    private sealed record Connected(HttpClient Client, Guid ConsentId, FakeHhsClient.State Bank);

    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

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
        var c = new Connected(client, created.ConsentId, bank);
        Assert.Equal(SyncStatus.Succeeded, await SyncAsync(s => s.BackfillAsync(c.ConsentId, default)));
        while (bank.Calls.TryDequeue(out _)) { }
        return c;
    }

    private async Task<string> SyncAsync(Func<SyncService, Task<string>> run)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await run(scope.ServiceProvider.GetRequiredService<SyncService>());
    }

    private Task<string> UserRefreshAsync(Connected c) => SyncAsync(s => s.UserRefreshAsync(c.ConsentId, default));
    private Task<string> ScheduledAsync(Connected c) => SyncAsync(s => s.ScheduledSyncAsync(c.ConsentId, default));

    private static List<HhsCardTransaction> K1(Connected c) => c.Bank.Data.CardTransactions["K1"];

    private static void Move(Connected c, string islemNo, int donem)
    {
        var i = K1(c).FindIndex(m => m.IslemNo == islemNo);
        K1(c)[i] = K1(c)[i] with { DonemDegeri = donem };
    }

    private async Task<Dictionary<string, CardTransaction>> RowsAsync(Connected c)
    {
        await using var db = factory.CreateDbContext();
        return await db.CardTransactions.AsNoTracking()
            .Where(m => db.Cards.Any(k => k.Id == m.CardId && k.ConsentId == c.ConsentId && k.KartRef == "K1"))
            .ToDictionaryAsync(m => m.IslemNo);
    }

    private async Task UpdateAsync(Connected c, string islemNo, Action<CardTransaction> change)
    {
        await using var db = factory.CreateDbContext();
        var row = await db.CardTransactions.SingleAsync(m => m.IslemNo == islemNo && db.Cards.Any(k => k.Id == m.CardId && k.ConsentId == c.ConsentId));
        change(row);
        await db.SaveChangesAsync();
    }

    private static HhsCardTransaction Tx(string no, decimal amount, string shop, int donem, double hoursAgo, HhsFx? fx = null, string mcc = "5814") =>
        new(no, Now.AddHours(-hoursAgo), amount, "TRY", "B", shop, mcc, donem, Doviz: fx);

    private const string Fuel = "5542", Hotel = "7011";

    [Fact]
    public async Task Provision_settles_in_place_when_the_bank_keeps_the_number()
    {
        var c = await ConnectAndBackfillAsync();
        K1(c).Add(Tx("P-SAME", 120m, "BURGER KING", 99, 5));

        Assert.Equal(SyncStatus.Succeeded, await UserRefreshAsync(c));
        var pending = (await RowsAsync(c))["P-SAME"];
        Assert.Equal((true, CardTransactionStatus.Pending), (pending.IsProvisional, pending.Status));
        Assert.NotNull(pending.LastSeenInProvisionAt);
        await UpdateAsync(c, "P-SAME", r => (r.CategoryId, r.CategorySource) = (CategoryCatalog.IdOf("yeme-icme"), CategorySource.User));

        Move(c, "P-SAME", 0);
        Assert.Equal(SyncStatus.Succeeded, await UserRefreshAsync(c));

        var settled = (await RowsAsync(c))["P-SAME"];
        Assert.Equal(pending.Id, settled.Id);
        Assert.Equal((false, CardTransactionStatus.Posted, 0), (settled.IsProvisional, settled.Status, settled.DonemDegeri));
        Assert.Equal((CategoryCatalog.IdOf("yeme-icme"), CategorySource.User), (settled.CategoryId, settled.CategorySource));
    }

    [Fact]
    public async Task Provision_matches_the_posted_row_when_the_number_changes_and_moves_the_category()
    {
        var c = await ConnectAndBackfillAsync();
        K1(c).Add(Tx("P-OLD", 250m, "STARBUCKS", 99, 30));
        await UserRefreshAsync(c);
        await UpdateAsync(c, "P-OLD", r => (r.CategoryId, r.CategorySource) = (CategoryCatalog.IdOf("yeme-icme"), CategorySource.User));

        K1(c).RemoveAll(m => m.IslemNo == "P-OLD");
        K1(c).Add(Tx("N-NEW", 250m, "STARBUCKS", 0, 2)); // bir gün sonra, başka numarayla
        await UserRefreshAsync(c);

        var rows = await RowsAsync(c);
        Assert.Equal((CardTransactionStatus.Settled, rows["N-NEW"].Id), (rows["P-OLD"].Status, rows["P-OLD"].SettledByCardTransactionId));
        Assert.Equal((CategoryCatalog.IdOf("yeme-icme"), CategorySource.User), (rows["N-NEW"].CategoryId, rows["N-NEW"].CategorySource));
    }

    [Fact]
    public async Task Two_candidates_leave_the_provision_pending()
    {
        var c = await ConnectAndBackfillAsync();
        K1(c).Add(Tx("P-AMB", 75m, "SIMIT SARAYI", 99, 30));
        await UserRefreshAsync(c);

        K1(c).RemoveAll(m => m.IslemNo == "P-AMB");
        K1(c).AddRange([Tx("A-1", 75m, "SIMIT SARAYI", 0, 20), Tx("A-2", 75m, "SIMIT SARAYI", 0, 10)]);
        await UserRefreshAsync(c);

        var rows = await RowsAsync(c);
        Assert.Equal((CardTransactionStatus.Pending, (Guid?)null), (rows["P-AMB"].Status, rows["P-AMB"].SettledByCardTransactionId));
    }

    [Fact]
    public async Task Fx_provision_matches_within_the_try_tolerance_only()
    {
        var c = await ConnectAndBackfillAsync();
        var usd = new HhsFx(20m, "USD");
        K1(c).AddRange([Tx("P-FX", 870m, "OPENAI *CHATGPT", 99, 30, usd), Tx("P-FX-FAR", 870m, "NETFLIX.COM", 99, 30, usd)]);
        await UserRefreshAsync(c);

        K1(c).RemoveAll(m => m.IslemNo.StartsWith("P-FX"));
        K1(c).AddRange([
            Tx("N-FX", 882.50m, "OPENAI *CHATGPT", 0, 5, usd),     // %1,4 fark, aynı USD tutarı → eşleşir
            Tx("N-FX-FAR", 920m, "NETFLIX.COM", 0, 5, usd),        // %5,7 fark → eşleşmez
        ]);
        await UserRefreshAsync(c);

        var rows = await RowsAsync(c);
        Assert.Equal((CardTransactionStatus.Settled, rows["N-FX"].Id), (rows["P-FX"].Status, rows["P-FX"].SettledByCardTransactionId));
        Assert.Equal(CardTransactionStatus.Pending, rows["P-FX-FAR"].Status);
    }

    [Fact]
    public async Task Provision_not_seen_for_ten_days_is_cancelled_but_kept()
    {
        var c = await ConnectAndBackfillAsync();
        K1(c).AddRange([Tx("P-VOID", 2500m, "HILTON OTEL ON PROVIZYON", 99, 30), Tx("P-WAIT", 900m, "SHELL AKARYAKIT ON ODEME", 99, 30)]);
        await UserRefreshAsync(c);

        K1(c).RemoveAll(m => m.IslemNo is "P-VOID" or "P-WAIT");
        await UpdateAsync(c, "P-VOID", r => r.LastSeenInProvisionAt = Now.AddDays(-11));
        await UpdateAsync(c, "P-WAIT", r => r.LastSeenInProvisionAt = Now.AddDays(-5));
        await UserRefreshAsync(c);

        var rows = await RowsAsync(c);
        Assert.Equal(CardTransactionStatus.Cancelled, rows["P-VOID"].Status);
        Assert.Equal(CardTransactionStatus.Pending, rows["P-WAIT"].Status); // henüz 10 gün olmadı
    }

    [Fact]
    public async Task Settled_and_cancelled_provisions_are_not_counted_twice()
    {
        var c = await ConnectAndBackfillAsync();
        K1(c).AddRange([Tx("P-OLD", 333.33m, "KAHVE DUNYASI", 99, 3), Tx("P-VOID", 4444.44m, "HILTON OTEL ON PROVIZYON", 99, 2)]);
        await UserRefreshAsync(c);
        K1(c).RemoveAll(m => m.IslemNo is "P-OLD" or "P-VOID");
        K1(c).Add(Tx("N-NEW", 333.33m, "KAHVE DUNYASI", 0, 1));
        await UpdateAsync(c, "P-VOID", r => r.LastSeenInProvisionAt = Now.AddDays(-11));
        await UserRefreshAsync(c);

        await using (var db = factory.CreateDbContext())
        {
            var mine = db.CardTransactions.Where(m => db.Cards.Any(k => k.Id == m.CardId && k.ConsentId == c.ConsentId));
            var counted = await mine.Where(m => CardTransactionStatus.Counted.Contains(m.Status)).Select(m => m.Amount).ToListAsync();
            Assert.Single(counted, a => a == 333.33m);      // provizyon + kesin satır değil, tek satır
            Assert.DoesNotContain(4444.44m, counted);        // iptal edilen sayılmaz
            Assert.True(await mine.AnyAsync(m => m.IslemNo == "P-VOID")); // ama silinmez
        }

        var overview = (await c.Client.GetFromJsonAsync<OverviewDto>("/overview"))!;
        Assert.Single(overview.RecentTransactions, t => t.Description == "KAHVE DUNYASI");
        Assert.DoesNotContain(overview.RecentTransactions, t => t.Description == "HILTON OTEL ON PROVIZYON");
    }

    // ---------------------------------------------------------------- ön provizyon (akaryakıt, otel, araç kiralama)

    /// <summary>Provizyonu 99'da gösterip yazar, sonra 99'dan kaldırıp verilen kesin satırları 0'a koyar.</summary>
    private async Task<Dictionary<string, CardTransaction>> SettleAsync(Connected c, HhsCardTransaction[] provisions, HhsCardTransaction[] finals)
    {
        K1(c).AddRange(provisions);
        await UserRefreshAsync(c);
        K1(c).RemoveAll(m => provisions.Any(p => p.IslemNo == m.IslemNo));
        K1(c).AddRange(finals);
        await UserRefreshAsync(c);
        return await RowsAsync(c);
    }

    [Fact]
    public async Task Fuel_preauth_matches_a_lower_final_amount()
    {
        var c = await ConnectAndBackfillAsync();
        var rows = await SettleAsync(c,
            [Tx("P-FUEL", 1000m, "SHELL KADIKOY", 99, 30, mcc: Fuel)],
            [Tx("N-FUEL", 750m, "SHELL KADIKOY", 0, 6, mcc: Fuel)]);

        Assert.Equal((CardTransactionStatus.Settled, rows["N-FUEL"].Id), (rows["P-FUEL"].Status, rows["P-FUEL"].SettledByCardTransactionId));
    }

    [Fact]
    public async Task Preauth_does_not_match_a_higher_final_amount()
    {
        var c = await ConnectAndBackfillAsync();
        var rows = await SettleAsync(c,
            [Tx("P-FUEL", 1000m, "OPET MASLAK", 99, 30, mcc: Fuel)],
            [Tx("N-FUEL", 1000.01m, "OPET MASLAK", 0, 6, mcc: Fuel)]);

        Assert.Equal(CardTransactionStatus.Pending, rows["P-FUEL"].Status);
    }

    [Fact]
    public async Task Two_preauths_at_the_same_station_do_not_match()
    {
        var c = await ConnectAndBackfillAsync();
        var rows = await SettleAsync(c,
            [Tx("P-F1", 1000m, "BP ATASEHIR", 99, 30, mcc: Fuel), Tx("P-F2", 1000m, "BP ATASEHIR", 99, 28, mcc: Fuel)],
            [Tx("N-F", 750m, "BP ATASEHIR", 0, 6, mcc: Fuel)]);

        Assert.Equal(CardTransactionStatus.Pending, rows["P-F1"].Status);
        Assert.Equal(CardTransactionStatus.Pending, rows["P-F2"].Status);
    }

    [Fact]
    public async Task Hotel_preauth_settles_on_the_sixth_day_but_fuel_window_is_shorter()
    {
        var c = await ConnectAndBackfillAsync();
        var rows = await SettleAsync(c,
            [Tx("P-HOTEL", 5000m, "HILTON ISTANBUL", 99, 6 * 24 + 2, mcc: Hotel), Tx("P-FUEL", 1000m, "TOTAL BESIKTAS", 99, 6 * 24 + 2, mcc: Fuel)],
            [Tx("N-HOTEL", 3200m, "HILTON ISTANBUL", 0, 1, mcc: Hotel), Tx("N-FUEL", 700m, "TOTAL BESIKTAS", 0, 1, mcc: Fuel)]);

        Assert.Equal((CardTransactionStatus.Settled, rows["N-HOTEL"].Id), (rows["P-HOTEL"].Status, rows["P-HOTEL"].SettledByCardTransactionId));
        Assert.Equal(CardTransactionStatus.Pending, rows["P-FUEL"].Status); // 6 gün > akaryakıt penceresi (3)
    }

    [Fact]
    public async Task Preauth_with_a_different_final_amount_is_not_counted_twice()
    {
        var c = await ConnectAndBackfillAsync();
        await SettleAsync(c,
            [Tx("P-FUEL", 1000m, "PETROL OFISI UMRANIYE", 99, 30, mcc: Fuel)],
            [Tx("N-FUEL", 750m, "PETROL OFISI UMRANIYE", 0, 2, mcc: Fuel)]);

        await using (var db = factory.CreateDbContext())
        {
            var mine = db.CardTransactions.Where(m => db.Cards.Any(k => k.Id == m.CardId && k.ConsentId == c.ConsentId));
            var counted = await mine.Where(m => CardTransactionStatus.Counted.Contains(m.Status) && m.DescriptionRaw == "PETROL OFISI UMRANIYE")
                .Select(m => m.Amount).ToListAsync();
            Assert.Equal([750m], counted);
        }
        var overview = (await c.Client.GetFromJsonAsync<OverviewDto>("/overview"))!;
        Assert.Equal([750m], overview.RecentTransactions.Where(t => t.Description == "PETROL OFISI UMRANIYE").Select(t => t.Amount));
    }

    [Fact]
    public async Task Preauth_codes_are_seeded()
    {
        await using var db = factory.CreateDbContext();
        var preauth = await db.MccCategories.Where(m => m.IsPreauth).Select(m => m.Mcc).ToListAsync();
        Assert.Contains("5542", preauth);
        Assert.Contains("7011", preauth);
        Assert.Contains("3501", preauth);
        Assert.Contains("3999", preauth);
        Assert.Contains("7512", preauth);
        Assert.Contains("3441", preauth);
        Assert.Equal(1 + 1 + 499 + 1 + 91, preauth.Count);
    }

    // ---------------------------------------------------------------- D6: -1 bir kez

    private static int ClosedFetches(Connected c, string kartRef) =>
        c.Bank.Calls.Count(x => x.Path == $"/kartlar/{kartRef}/kart-hareketleri?donemDegeri=-1");

    [Fact]
    public async Task Last_closed_period_is_fetched_once_after_each_new_statement()
    {
        var c = await ConnectAndBackfillAsync(); // ilk yükleme -1'i çekti ve kesimi (10.10.2026) kaydetti

        Assert.Equal(SyncStatus.Succeeded, await ScheduledAsync(c));
        Assert.Equal(0, ClosedFetches(c, "K1")); // kesimden önce: çekilmez

        c.Bank.Data.CardDetails["K1"] = c.Bank.Data.CardDetails["K1"] with
        {
            HesapKesimTarihi = new DateOnly(2026, 11, 10), SonOdemeTarihi = new DateOnly(2026, 11, 20),
        };
        Assert.Equal(SyncStatus.Succeeded, await ScheduledAsync(c));
        Assert.Equal(1, ClosedFetches(c, "K1")); // yeni kesimden sonraki ilk senkronda bir kez

        Assert.Equal(SyncStatus.Succeeded, await ScheduledAsync(c));
        Assert.Equal(1, ClosedFetches(c, "K1")); // sonraki senkronlarda tekrar çekilmez

        await using var db = factory.CreateDbContext();
        var card = await db.Cards.SingleAsync(k => k.ConsentId == c.ConsentId && k.KartRef == "K1");
        Assert.Equal(new DateOnly(2026, 11, 10), card.LastClosedPeriodEnd);
    }

    [Fact]
    public async Task Debit_card_previous_month_is_fetched_once_after_the_month_turns()
    {
        var c = await ConnectAndBackfillAsync();
        Assert.Equal(SyncStatus.Succeeded, await ScheduledAsync(c));
        Assert.Equal(0, ClosedFetches(c, "D1"));

        // Ay döndü gibi: kayıtlı son kapanmış ay bir ay geride.
        await using (var db = factory.CreateDbContext())
        {
            var card = await db.Cards.SingleAsync(k => k.ConsentId == c.ConsentId && k.KartRef == "D1");
            card.LastClosedPeriodEnd = card.LastClosedPeriodEnd!.Value.AddMonths(-1);
            await db.SaveChangesAsync();
        }
        await ScheduledAsync(c);
        Assert.Equal(1, ClosedFetches(c, "D1"));
        await ScheduledAsync(c);
        Assert.Equal(1, ClosedFetches(c, "D1"));
    }
}
