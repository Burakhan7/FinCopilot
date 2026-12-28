using System.Net;
using System.Net.Http.Json;
using FinCopilot.Application.Consents;
using FinCopilot.Application.Kmh;
using FinCopilot.Application.Sync;
using FinCopilot.Domain.BankData;
using FinCopilot.Domain.Consents;
using FinCopilot.Domain.Enrichment;
using FinCopilot.Domain.Outputs;
using FinCopilot.Domain.Rules;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinCopilot.IntegrationTests;

/// <summary>
/// İP5-4 uçları. Örnek veri (SyncTests.SampleData): A2 KMH'de (−250), A1 vadesiz; testte A1'e güncel 20.000 TL bakiye görüntüsü
/// eklenir (kaynak hesap). 250 TL, gelir yok → 30 gün: 250 × 0,0425 = 10,63 faiz + 1,59 × 2 vergi = 13,81 TL kazanç.
/// </summary>
[Collection(ApiCollection.Name)]
public class KmhTests(ApiFactory factory)
{
    private const decimal Gain = 13.81m;

    private async Task<(HttpClient Client, Guid UserId, Guid KmhAccount, Guid Source)> ConnectedUserAsync()
    {
        var client = await factory.RegisteredClientWithTcknAsync();
        var created = await (await client.PostAsJsonAsync("/consents", new { hhsKod = ApiFactory.TestBankCode })).Content.ReadFromJsonAsync<CreateConsentResult>();
        var uri = new Uri(created!.GkdUrl!);
        var rizaNo = uri.AbsolutePath.Split('/').Last();
        factory.Hhs.Consents[rizaNo].Data = SyncTests.SampleData(DateTimeOffset.UtcNow);
        (await client.PostAsJsonAsync($"/consents/{created.ConsentId}/callback", new
        {
            rizaNo, drmKod = QueryHelpers.ParseQuery(uri.Query)["drmKod"].ToString(), yetKod = factory.Hhs.Authorize(rizaNo),
        })).EnsureSuccessStatusCode();
        await using (var scope = factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<SyncService>().BackfillAsync(created.ConsentId, default);

        await using var db = factory.CreateDbContext();
        var userId = (await db.Consents.SingleAsync(c => c.Id == created.ConsentId)).UserId;
        var accounts = await db.Accounts.Where(a => a.UserId == userId).ToDictionaryAsync(a => a.HspRef, a => a.Id);
        db.Add(new BalanceSnapshot { Id = Guid.NewGuid(), AccountId = accounts["A1"], BkyTtr = 20_000m, ParaBirimi = "TRY", BkyZmn = DateTimeOffset.UtcNow, Source = "sync" });
        await db.SaveChangesAsync();
        return (client, userId, accounts["A2"], accounts["A1"]);
    }

    private static async Task<KmhAccountDto> KmhAsync(HttpClient client, Guid account)
    {
        var o = (await client.GetFromJsonAsync<KmhOverviewDto>("/kmh"))!;
        return o.InKmh.Concat(o.PastUse).Single(a => a.AccountId == account);
    }

    private Task AddIncomeAsync(Guid account, decimal amount, DateTimeOffset at, string category) =>
        AddRowAsync(account, amount, "A", at, "GELEN", null, CategoryCatalog.IdOf(category));

    private async Task AddRowAsync(Guid account, decimal amount, string direction, DateTimeOffset at, string description, string? islTur, int? category)
    {
        await using var db = factory.CreateDbContext();
        db.Add(new Transaction
        {
            Id = Guid.NewGuid(), AccountId = account, IslNo = "T-" + Guid.NewGuid().ToString("N")[..8], Amount = amount, Currency = "TRY",
            Direction = direction, OccurredAt = at, DescriptionRaw = description, IslTur = islTur, CategoryId = category,
            CategorySource = category is null ? null : "rule",
        });
        await db.SaveChangesAsync();
    }

    private async Task AddSnapshotAsync(Guid account, decimal balance, DateTimeOffset at)
    {
        await using var db = factory.CreateDbContext();
        db.Add(new BalanceSnapshot { Id = Guid.NewGuid(), AccountId = account, BkyTtr = balance, ParaBirimi = "TRY", BkyZmn = at, Source = "sync" });
        await db.SaveChangesAsync();
    }

    private async Task<int> EvaluateAsync(Guid userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<KmhSavingsEvaluator>().RunAsync(userId, default);
    }

    private async Task ShiftRecommendationAsync(Guid id, int days)
    {
        await using var db = factory.CreateDbContext();
        await db.KmhRecommendations.Where(r => r.Id == id).ExecuteUpdateAsync(u => u.SetProperty(r => r.ShownAt, r => r.ShownAt.AddDays(days)));
    }

    [Fact]
    public async Task Reports_usage_and_shows_one_transfer_recommendation()
    {
        var (client, _, kmh, source) = await ConnectedUserAsync();

        var a = await KmhAsync(client, kmh);
        Assert.True(a.InKmh);
        Assert.Equal(-250m, a.Balance);
        Assert.True(a.Current.NegativeDays > 0);
        Assert.Equal(0.0425m, a.Current.MonthlyRate);
        var r = a.Rescue!;
        Assert.Equal((KmhRescueKind.Transfer, 250m, 30, true, Gain), (r.Kind, r.Transfer, r.Days, r.HorizonAssumed, r.Gain));
        Assert.Equal(source, Assert.Single(r.Steps).AccountId);
        Assert.Contains("30 gün varsayıldı", r.Explanation);

        // Aynı öneri tekrar gösterilince yeni kayıt açılmaz.
        Assert.Equal(r.RecommendationId, (await KmhAsync(client, kmh)).Rescue!.RecommendationId);
        await using var db = factory.CreateDbContext();
        Assert.Equal(1, await db.KmhRecommendations.CountAsync(x => x.AccountId == kmh));
    }

    [Fact]
    public async Task Paid_interest_splits_current_and_past_accounts()
    {
        var (client, _, kmh, source) = await ConnectedUserAsync();
        // A1 şu an artıda, iki ay önce bankanın faiz satırları var (14 ay önceki sayılmaz).
        var twoMonths = DateTimeOffset.UtcNow.AddMonths(-2);
        await AddRowAsync(source, 30m, "B", twoMonths, "KMH FAIZ TAHAKKUKU", "UCRET_KOMISYON_FAIZ", null);
        await AddRowAsync(source, 4.5m, "B", twoMonths, "KMH FAIZ BSMV", "UCRET_KOMISYON_FAIZ", null);
        await AddRowAsync(source, 4.5m, "B", twoMonths, "KMH FAIZ KKDF", "UCRET_KOMISYON_FAIZ", null);
        await AddRowAsync(source, 99m, "B", DateTimeOffset.UtcNow.AddMonths(-14), "KMH FAIZ TAHAKKUKU", "UCRET_KOMISYON_FAIZ", null);

        var o = (await client.GetFromJsonAsync<KmhOverviewDto>("/kmh"))!;
        var now = Assert.Single(o.InKmh);
        var past = Assert.Single(o.PastUse);
        Assert.Equal((kmh, source), (now.AccountId, past.AccountId));
        Assert.Equal(("bank", 30m, 9m, 39m), (past.Paid.Source, past.Paid.Interest, past.Paid.Taxes, past.Paid.Total));
        // A2'de faiz satırı yok: gün sonu eksi bakiyelerinden tahmin.
        Assert.Equal("estimate", now.Paid.Source);
        Assert.True(now.Paid.Total > 0);
        Assert.Equal(39m + now.Paid.Total, o.PaidTotal);
        Assert.True(o.PaidIncludesEstimate);
        Assert.Null(past.Rescue);
    }

    [Fact]
    public async Task Changed_debt_updates_the_same_recommendation()
    {
        var (client, userId, kmh, _) = await ConnectedUserAsync();
        var first = (await KmhAsync(client, kmh)).Rescue!;
        await using (var db = factory.CreateDbContext())
            Assert.Equal(20_000m, (await db.KmhRecommendations.SingleAsync(x => x.Id == first.RecommendationId)).SourceBalance);

        // Borç %2 değişti: kayıt aynı kalır.
        var t = DateTimeOffset.UtcNow.AddSeconds(1);
        await AddRowAsync(kmh, 5m, "B", t, "MARKET", null, null);
        await AddSnapshotAsync(kmh, -255m, t.AddSeconds(1));
        Assert.Equal(first.RecommendationId, (await KmhAsync(client, kmh)).Rescue!.RecommendationId);
        await using (var db = factory.CreateDbContext())
        {
            var r = await db.KmhRecommendations.SingleAsync(x => x.Id == first.RecommendationId);
            Assert.Equal((250m, Gain, (DateTimeOffset?)null), (r.TransferAmount, r.ExpectedGain, r.UpdatedAt));
        }

        // Borç %60 arttı: aynı kimlikle tutarlar güncellenir, yeni kayıt açılmaz, pencere ilk gösterimden.
        await AddRowAsync(kmh, 145m, "B", t.AddSeconds(2), "MARKET", null, null);
        await AddSnapshotAsync(kmh, -400m, t.AddSeconds(3));
        var second = (await KmhAsync(client, kmh)).Rescue!;
        Assert.Equal(first.RecommendationId, second.RecommendationId);
        Assert.Equal(400m, second.Transfer);
        await using (var db = factory.CreateDbContext())
        {
            var r = await db.KmhRecommendations.SingleAsync(x => x.AccountId == kmh);
            Assert.Equal((400m, 400m, second.Gain), (r.KmhDebt, r.TransferAmount, r.ExpectedGain));
            Assert.NotNull(r.UpdatedAt);
            Assert.True(r.ShownAt < r.UpdatedAt);
        }

        // Kazanç kaydının üst sınırı güncel öneri.
        await AddIncomeAsync(kmh, 400m, DateTimeOffset.UtcNow.AddMinutes(1), "kendi-hesaplari-arasi");
        Assert.Equal(1, await EvaluateAsync(userId));
        await using (var db = factory.CreateDbContext())
            Assert.Equal(second.Gain, (await db.SavingsEvents.SingleAsync(e => e.UserId == userId)).AmountSaved);
    }

    [Fact]
    public async Task Own_transfer_within_window_writes_savings_once()
    {
        var (client, userId, kmh, _) = await ConnectedUserAsync();
        var rec = (await KmhAsync(client, kmh)).Rescue!.RecommendationId!.Value;
        await AddIncomeAsync(kmh, 250m, DateTimeOffset.UtcNow.AddMinutes(1), "kendi-hesaplari-arasi");

        Assert.Equal(1, await EvaluateAsync(userId));
        Assert.Equal(0, await EvaluateAsync(userId));

        await using var db = factory.CreateDbContext();
        var ev = await db.SavingsEvents.SingleAsync(e => e.UserId == userId);
        Assert.Equal(("kmh", Gain), (ev.Type, ev.AmountSaved));
        Assert.Contains(rec.ToString(), ev.Evidence);
        Assert.Equal(KmhRecommendationStatus.Realized, (await db.KmhRecommendations.SingleAsync(x => x.Id == rec)).Status);
    }

    [Fact]
    public async Task Partial_transfer_gives_proportional_savings()
    {
        var (client, userId, kmh, _) = await ConnectedUserAsync();
        await KmhAsync(client, kmh);
        await AddIncomeAsync(kmh, 100m, DateTimeOffset.UtcNow.AddMinutes(1), "kendi-hesaplari-arasi");

        await EvaluateAsync(userId);

        await using var db = factory.CreateDbContext();
        // 13,81 × 100 / 250 = 5,52
        Assert.Equal(5.52m, (await db.SavingsEvents.SingleAsync(e => e.UserId == userId)).AmountSaved);
    }

    [Fact]
    public async Task Salary_closing_or_transfer_after_the_window_writes_nothing()
    {
        var (client, userId, kmh, _) = await ConnectedUserAsync();
        await KmhAsync(client, kmh);
        await AddIncomeAsync(kmh, 5_000m, DateTimeOffset.UtcNow.AddMinutes(1), "maas");
        Assert.Equal(0, await EvaluateAsync(userId));

        var (client2, user2, kmh2, _) = await ConnectedUserAsync();
        var rec = (await KmhAsync(client2, kmh2)).Rescue!.RecommendationId!.Value;
        await ShiftRecommendationAsync(rec, -4); // aktarım 4. günde
        await AddIncomeAsync(kmh2, 250m, DateTimeOffset.UtcNow.AddMinutes(1), "kendi-hesaplari-arasi");
        Assert.Equal(0, await EvaluateAsync(user2));

        await using var db = factory.CreateDbContext();
        Assert.False(await db.SavingsEvents.AnyAsync(e => e.UserId == userId || e.UserId == user2));
        Assert.Equal(KmhRecommendationStatus.Expired, (await db.KmhRecommendations.SingleAsync(x => x.Id == rec)).Status);
    }

    [Fact]
    public async Task Snapshot_that_disagrees_with_rebuilt_balance_marks_the_period_approximate()
    {
        var (client, _, kmh, _) = await ConnectedUserAsync();
        Assert.Null((await KmhAsync(client, kmh)).ApproximateReason);

        // Dün −250 olması gereken bakiye bankada −200 görünüyor: arada eksik hareket var.
        await using (var db = factory.CreateDbContext())
        {
            db.Add(new BalanceSnapshot { Id = Guid.NewGuid(), AccountId = kmh, BkyTtr = -200m, ParaBirimi = "TRY", BkyZmn = DateTimeOffset.UtcNow.AddDays(-1), Source = "sync" });
            await db.SaveChangesAsync();
        }

        var a = await KmhAsync(client, kmh);
        Assert.Contains("50,00 TL", a.ApproximateReason);
        Assert.True(a.Current.Approximate);
    }

    [Fact]
    public async Task Month_that_starts_before_our_data_is_approximate_only_there()
    {
        var (client, _, kmh, _) = await ConnectedUserAsync();
        // Verinin ilk günü: ilk yüklemenin penceresi (rızanın kendi başlangıcı değil).
        DateOnly first;
        await using (var db = factory.CreateDbContext())
        {
            var consentId = await db.Accounts.Where(a => a.Id == kmh).Select(a => a.ConsentId).SingleAsync();
            first = KmhCalculator.DayOf(await db.SyncJobs.Where(j => j.ConsentId == consentId && j.Resource == SyncKind.Backfill)
                .Select(j => j.WindowStart!.Value).SingleAsync());
        }
        var monthStart = new DateOnly(first.Year, first.Month, 1);
        DateTimeOffset Accrual(DateOnly day) => KmhCalculator.StartOf(day).AddHours(23).AddMinutes(30);
        await AddRowAsync(kmh, 10m, "B", Accrual(monthStart.AddMonths(1).AddDays(-1)), "KMH FAIZ TAHAKKUKU", "UCRET_KOMISYON_FAIZ", null);
        await AddRowAsync(kmh, 12m, "B", Accrual(monthStart.AddMonths(2).AddDays(-1)), "KMH FAIZ TAHAKKUKU", "UCRET_KOMISYON_FAIZ", null);

        var a = await KmhAsync(client, kmh);
        var h = a.History.OrderBy(x => x.Estimate.To).ToList();
        Assert.Equal(2, h.Count);
        // Bankanın faiz satırı aynen; yalnız tahmin ilk veri gününden ve yaklaşık (ay 1'inde başladıysa bilinmeyen gün yok).
        Assert.Equal((10m, 12m), (h[0].Actual, h[1].Actual));
        var partial = first > monthStart;
        Assert.Equal((partial ? first : monthStart, partial), (h[0].Estimate.From, h[0].Estimate.Approximate));
        Assert.Equal(partial, h[0].Estimate.Note?.Contains($"ilk {first.DayNumber - monthStart.DayNumber} günü bilinmiyor") ?? false);
        Assert.Equal((false, (string?)null), (h[1].Estimate.Approximate, h[1].Estimate.Note));
        // Hesabın geneli ve şimdiki dönem etkilenmez.
        Assert.Null(a.ApproximateReason);
        Assert.False(a.Current.Approximate);
    }

    [Fact]
    public async Task Requires_login_and_lists_nothing_without_accounts()
    {
        var o = (await (await factory.RegisteredClientAsync()).GetFromJsonAsync<KmhOverviewDto>("/kmh"))!;
        Assert.Empty(o.InKmh.Concat(o.PastUse));
        Assert.Equal((0m, false), (o.PaidTotal, o.PaidIncludesEstimate));
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/kmh")).StatusCode);
    }
}
