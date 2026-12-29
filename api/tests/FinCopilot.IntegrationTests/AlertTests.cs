using System.Net;
using System.Net.Http.Json;
using FinCopilot.Application.Alerts;
using FinCopilot.Application.Consents;
using FinCopilot.Application.Kmh;
using FinCopilot.Application.Sync;
using FinCopilot.Domain.BankData;
using FinCopilot.Domain.Enrichment;
using FinCopilot.Domain.Outputs;
using FinCopilot.Domain.Rules;
using FinCopilot.Infrastructure.Jobs;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinCopilot.IntegrationTests;

/// <summary>
/// İP5-7 uyarıları gerçek DB ile. Örnek veri (SyncTests.SampleData): A1 vadesiz, A2 KMH'de (−250); Gold Kart kalan ekstre
/// 27.182,54, son ödeme testte ayarlanır. Düzenli kalemler testte elle eklenir.
/// </summary>
[Collection(ApiCollection.Name)]
public class AlertTests(ApiFactory factory)
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TurkeyTime.Offset).DateTime);
    private static readonly AlertsOptions O = new();

    private sealed record User(HttpClient Client, Guid UserId, Guid A1, Guid A2, Guid CardId, FakeHhsClient.State Bank);

    private async Task<User> ConnectedUserAsync(decimal? a1Balance = null, int dueInDays = 20)
    {
        var client = await factory.RegisteredClientWithTcknAsync();
        var created = await (await client.PostAsJsonAsync("/consents", new { hhsKod = ApiFactory.TestBankCode })).Content.ReadFromJsonAsync<CreateConsentResult>();
        var uri = new Uri(created!.GkdUrl!);
        var rizaNo = uri.AbsolutePath.Split('/').Last();
        var data = SyncTests.SampleData(DateTimeOffset.UtcNow);
        data.CardDetails["K1"] = data.CardDetails["K1"] with { HesapKesimTarihi = Today.AddDays(dueInDays - 10), SonOdemeTarihi = Today.AddDays(dueInDays) };
        factory.Hhs.Consents[rizaNo].Data = data;
        (await client.PostAsJsonAsync($"/consents/{created.ConsentId}/callback", new
        {
            rizaNo, drmKod = QueryHelpers.ParseQuery(uri.Query)["drmKod"].ToString(), yetKod = factory.Hhs.Authorize(rizaNo),
        })).EnsureSuccessStatusCode();
        await using (var scope = factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<SyncService>().BackfillAsync(created.ConsentId, default);

        await using var db = factory.CreateDbContext();
        var userId = (await db.Consents.SingleAsync(c => c.Id == created.ConsentId)).UserId;
        var accounts = await db.Accounts.Where(a => a.UserId == userId).ToDictionaryAsync(a => a.HspRef, a => a.Id);
        if (a1Balance is { } b) await SnapshotAsync(accounts["A1"], b);
        await db.RecurringItems.Where(r => r.UserId == userId).ExecuteDeleteAsync();
        await db.Alerts.Where(a => a.UserId == userId).ExecuteDeleteAsync();
        var card = await db.Cards.Where(c => c.UserId == userId && c.KartRef == "K1").Select(c => c.Id).SingleAsync();
        return new User(client, userId, accounts["A1"], accounts["A2"], card, factory.Hhs.Consents[rizaNo]);
    }

    private async Task SnapshotAsync(Guid account, decimal balance)
    {
        await using var db = factory.CreateDbContext();
        db.Add(new BalanceSnapshot { Id = Guid.NewGuid(), AccountId = account, BkyTtr = balance, ParaBirimi = "TRY", BkyZmn = DateTimeOffset.UtcNow.AddSeconds(1), Source = "sync" });
        await db.SaveChangesAsync();
    }

    private async Task<Guid> AddItemAsync(Guid userId, string type, string direction, decimal amount, DateOnly next, Guid? account = null,
        Action<RecurringItem>? edit = null, string name = "Kalem")
    {
        await using var db = factory.CreateDbContext();
        var item = new RecurringItem
        {
            Id = Guid.NewGuid(), UserId = userId, Type = type, Name = name, Direction = direction, ExpectedAmount = amount, ForecastAmount = amount,
            PeriodDays = 30, NextExpectedDate = next, Status = RecurringStatus.Confirmed, Activity = RecurringActivity.Active, Source = "detected",
            Occurrences = 3, CounterpartyKey = "test:" + Guid.NewGuid().ToString("N")[..8],
        };
        edit?.Invoke(item);
        db.Add(item);
        if (account is { } a)
            db.Add(new Transaction
            {
                Id = Guid.NewGuid(), AccountId = a, IslNo = "R-" + Guid.NewGuid().ToString("N")[..8], Amount = amount, Currency = "TRY",
                Direction = direction, OccurredAt = DateTimeOffset.UtcNow.AddDays(-30), DescriptionRaw = name, RecurringItemId = item.Id,
            });
        await db.SaveChangesAsync();
        return item.Id;
    }

    private async Task<AlertChanges> EvaluateAsync(Guid userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AlertEvaluator>().RunAsync(userId, default);
    }

    private async Task<List<Alert>> AlertsAsync(Guid userId, string type)
    {
        await using var db = factory.CreateDbContext();
        return await db.Alerts.Where(a => a.UserId == userId && a.Type == type).OrderBy(a => a.CreatedAt).ToListAsync();
    }

    private static async Task<KmhAccountDto> KmhAsync(HttpClient c, Guid account) =>
        (await c.GetFromJsonAsync<KmhOverviewDto>("/kmh"))!.InKmh.Single(a => a.AccountId == account);

    [Fact]
    public async Task Kmh_alert_is_single_gets_linked_when_a_source_appears_and_resolves_when_closed()
    {
        var u = await ConnectedUserAsync(); // A1 1.000,50: aktarılabilecek fazla yok (tampon) → info
        await EvaluateAsync(u.UserId);
        await EvaluateAsync(u.UserId);
        var a = Assert.Single(await AlertsAsync(u.UserId, AlertType.KmhInUse));
        var k = await KmhAsync(u.Client, u.A2);
        Assert.NotEqual(KmhRescueKind.Transfer, k.Rescue!.Kind);
        Assert.Equal(AlertRules.Kmh(false, k.NegativeStreakDays, k.Current.Total, O), a.Severity);
        Assert.Contains("KMH'de: 250,00 TL", a.Title);

        // Kaynak sonradan oluşur (A1'e para geldi): öneri bağlanır, uyarı "aksiyon alınabilir" olarak bir kademe yükselir.
        await using (var db = factory.CreateDbContext())
            await db.Alerts.Where(x => x.Id == a.Id).ExecuteUpdateAsync(x => x.SetProperty(v => v.ReadAt, DateTimeOffset.UtcNow));
        await SnapshotAsync(u.A1, 60_000m); // kart son ödemesi (27.182,54, hesabı bilinmiyor) + tampon düşülünce fazla kalır
        var r = await EvaluateAsync(u.UserId);
        var up = Assert.Single(r.Escalated);
        Assert.Equal((a.Id, "actionable", (DateTimeOffset?)null), (up.Id, up.Subtype, up.ReadAt));
        Assert.Equal(AlertSeverity.Raise(a.Severity), up.Severity);
        await using (var db = factory.CreateDbContext())
            Assert.Equal(a.Id, (await db.KmhRecommendations.SingleAsync(x => x.AccountId == u.A2)).AlertId);

        // Borç kapandı: ardışık iki değerlendirmede yok → çözülür.
        await SnapshotAsync(u.A2, 100m);
        Assert.DoesNotContain((await EvaluateAsync(u.UserId)).Resolved, x => x.Id == a.Id);
        Assert.Contains((await EvaluateAsync(u.UserId)).Resolved, x => x.Id == a.Id);
    }

    [Fact]
    public async Task Negative_forecast_trend_is_info_and_escalates_to_warning_with_known_events()
    {
        var u = await ConnectedUserAsync(a1Balance: 40_000m);
        // A2 +50; değişken harcama ~10 TL/gün → yalnız tam tahminde 7 gün içinde eksi
        await SnapshotAsync(u.A2, 50m);
        await EvaluateAsync(u.UserId);
        var trend = Assert.Single(await AlertsAsync(u.UserId, AlertType.NegativeForecast), x => x.GroupKey == $"negative_forecast:{u.A2}");
        Assert.Equal(("trend", AlertSeverity.Info, (DateTimeOffset?)null), (trend.Subtype, trend.Severity, trend.SentAt)); // push yok
        Assert.StartsWith("Bu hızla harcarsan", trend.Title);

        // Kira 3 gün sonra bu hesaptan: bilinen olaylarla eksi → aynı kayıt warning'e yükselir, push işaretlenir.
        await AddItemAsync(u.UserId, RecurringTypes.Rent, "B", 3_000m, Today.AddDays(3), u.A2, name: "Kira");
        var r = await EvaluateAsync(u.UserId);
        var up = Assert.Single(r.Escalated, x => x.Id == trend.Id);
        Assert.Equal(("kmh_risk", AlertSeverity.Warning), (up.Subtype, up.Severity));
        Assert.NotNull(up.SentAt);
        Assert.Contains("\"basis\":\"known\"", up.Payload);
        Assert.Contains("aktar", up.Payload); // önleyici aktarım A1'den
    }

    [Fact]
    public async Task Card_due_with_insufficient_balance_warns_and_resolves_when_covered()
    {
        var u = await ConnectedUserAsync(dueInDays: 2);
        await EvaluateAsync(u.UserId);
        var a = Assert.Single(await AlertsAsync(u.UserId, AlertType.CardDueInsufficient));
        Assert.Equal(("shortfall", AlertSeverity.Critical), (a.Subtype, a.Severity));
        Assert.Contains("bakiye yetmiyor", a.Title);
        Assert.Equal($"card_due_insufficient:{u.CardId}:{Today.AddDays(2):yyyy-MM-dd}#1", a.DedupeKey);

        await SnapshotAsync(u.A1, 60_000m);
        await EvaluateAsync(u.UserId);
        await EvaluateAsync(u.UserId);
        Assert.NotNull(Assert.Single(await AlertsAsync(u.UserId, AlertType.CardDueInsufficient)).ResolvedAt);
    }

    [Fact]
    public async Task Price_increase_alerts_once_only_for_recent_changes_and_not_for_user_set_amounts()
    {
        var u = await ConnectedUserAsync();
        var recent = DateTimeOffset.UtcNow.AddDays(-10);
        var dizi = await AddItemAsync(u.UserId, RecurringTypes.Subscription, "B", 120m, Today.AddDays(10), u.A1,
            i => (i.PriceIncrease, i.PreviousAmount, i.AmountChangedAt, i.Name) = (true, 100m, recent, "Dizi platformu"), "Dizi platformu");
        await AddItemAsync(u.UserId, RecurringTypes.Subscription, "B", 90m, Today.AddDays(12), u.A1,
            i => (i.PriceIncrease, i.PreviousAmount, i.AmountChangedAt, i.AmountUserSet) = (true, 60m, recent, true), "Müzik");
        await AddItemAsync(u.UserId, RecurringTypes.Subscription, "B", 90m, Today.AddDays(12), u.A1,
            i => (i.PriceIncrease, i.PreviousAmount, i.AmountChangedAt, i.AmountVariable) = (true, 60m, recent, true), "Değişken");
        // Zam 60 günden eski (Alerts:PriceIncreaseDays): uyarı olmaz, kalemin priceIncrease alanı yine doğru.
        var old = await AddItemAsync(u.UserId, RecurringTypes.Subscription, "B", 80m, Today.AddDays(14), u.A1,
            i => (i.PriceIncrease, i.PreviousAmount, i.AmountChangedAt) = (true, 50m, DateTimeOffset.UtcNow.AddDays(-61)), "Eski zam");
        await EvaluateAsync(u.UserId);
        await EvaluateAsync(u.UserId);

        var a = Assert.Single(await AlertsAsync(u.UserId, AlertType.SubscriptionPriceIncrease));
        Assert.Contains("Dizi platformu", a.Title);
        Assert.Contains("yılda +240,00 TL", a.Title);
        Assert.Contains("\"yearlyImpact\":240", a.Payload);

        // Açık uyarının zammı 60 günü geçince normal yoldan (2 değerlendirme) kapanır.
        await using (var db = factory.CreateDbContext())
        {
            await db.RecurringItems.Where(r => r.Id == dizi).ExecuteUpdateAsync(x => x.SetProperty(r => r.AmountChangedAt, DateTimeOffset.UtcNow.AddDays(-61)));
            Assert.True(await db.RecurringItems.Where(r => r.Id == old).Select(r => r.PriceIncrease).SingleAsync());
        }
        await EvaluateAsync(u.UserId);
        await EvaluateAsync(u.UserId);
        Assert.NotNull(Assert.Single(await AlertsAsync(u.UserId, AlertType.SubscriptionPriceIncrease)).ResolvedAt);
    }

    [Fact]
    public async Task Missing_salary_is_info_then_warning_then_resolved()
    {
        var u = await ConnectedUserAsync();
        var item = await AddItemAsync(u.UserId, RecurringTypes.Salary, "A", 35_000m, Today.AddDays(-2), u.A1,
            i => i.Activity = RecurringActivity.Overdue, "Maaş");
        await AddItemAsync(u.UserId, RecurringTypes.TransferIn, "A", 4_000m, Today.AddDays(-2), u.A1,
            i => i.Activity = RecurringActivity.Overdue, "Harçlık"); // transfer_in için uyarı yok
        await EvaluateAsync(u.UserId);
        var a = Assert.Single(await AlertsAsync(u.UserId, AlertType.SalaryMissing));
        Assert.Equal(AlertSeverity.Info, a.Severity);

        await using (var db = factory.CreateDbContext())
            await db.RecurringItems.Where(r => r.Id == item).ExecuteUpdateAsync(x => x.SetProperty(r => r.NextExpectedDate, Today.AddDays(-6)));
        Assert.Equal(AlertSeverity.Warning, Assert.Single((await EvaluateAsync(u.UserId)).Escalated).Severity);

        await using (var db = factory.CreateDbContext())
            await db.RecurringItems.Where(r => r.Id == item).ExecuteUpdateAsync(x => x
                .SetProperty(r => r.Activity, RecurringActivity.Active).SetProperty(r => r.NextExpectedDate, Today.AddDays(24)));
        await EvaluateAsync(u.UserId);
        await EvaluateAsync(u.UserId);
        Assert.NotNull(Assert.Single(await AlertsAsync(u.UserId, AlertType.SalaryMissing)).ResolvedAt);
    }

    [Fact]
    public async Task Daily_job_makes_no_bank_calls_and_disabled_types_are_skipped()
    {
        var u = await ConnectedUserAsync();
        await using (var db = factory.CreateDbContext())
            await db.UserSettings.Where(x => x.UserId == u.UserId).ExecuteUpdateAsync(x => x.SetProperty(v => v.DisabledAlertTypes, "negative_forecast"));
        while (u.Bank.Calls.TryDequeue(out _)) { }

        await using (var scope = factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<AlertJobs>().DailyAsync(default);

        Assert.Empty(u.Bank.Calls);
        Assert.Single(await AlertsAsync(u.UserId, AlertType.KmhInUse));
        Assert.Empty(await AlertsAsync(u.UserId, AlertType.NegativeForecast));
    }

    [Fact]
    public async Task Alert_endpoints_list_open_filter_unread_and_mark_read()
    {
        var u = await ConnectedUserAsync();
        await EvaluateAsync(u.UserId);
        var list = (await u.Client.GetFromJsonAsync<List<AlertDto>>("/alerts"))!;
        Assert.NotEmpty(list);
        var kmh = Assert.Single(list, a => a.Type == AlertType.KmhInUse);
        Assert.Equal(u.A2.ToString(), kmh.Payload.GetProperty("accountId").GetString());

        Assert.Equal(HttpStatusCode.NoContent, (await u.Client.PutAsync($"/alerts/{kmh.Id}/read", null)).StatusCode);
        Assert.DoesNotContain((await u.Client.GetFromJsonAsync<List<AlertDto>>("/alerts?unread=true"))!, a => a.Id == kmh.Id);
        Assert.Contains((await u.Client.GetFromJsonAsync<List<AlertDto>>("/alerts?unread=false"))!, a => a.Id == kmh.Id);

        // Çözülmüş: varsayılan listede yok, include=resolved ile var.
        await SnapshotAsync(u.A2, 100m);
        await EvaluateAsync(u.UserId);
        await EvaluateAsync(u.UserId);
        Assert.DoesNotContain((await u.Client.GetFromJsonAsync<List<AlertDto>>("/alerts"))!, a => a.Id == kmh.Id);
        Assert.NotNull(Assert.Single((await u.Client.GetFromJsonAsync<List<AlertDto>>("/alerts?include=resolved"))!, a => a.Id == kmh.Id).ResolvedAt);

        var other = await factory.RegisteredClientAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsync($"/alerts/{kmh.Id}/read", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/alerts")).StatusCode);
    }
}
