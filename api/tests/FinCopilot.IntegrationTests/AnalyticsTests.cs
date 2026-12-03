using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Alerts;
using FinCopilot.Application.Analytics;
using FinCopilot.Application.Common;
using FinCopilot.Application.Enrichment;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinCopilot.IntegrationTests;

[Collection(ApiCollection.Name)]
public class AnalyticsTests(ApiFactory factory)
{
    private static readonly TimeSpan Tr = TimeSpan.FromHours(3);

    /// <summary>Bugüne göre: maaş (15'i), kira (5'i), Netflix (12'si, son ay zamlı), kart ekstresi, taksit.</summary>
    internal sealed class Scenario
    {
        public required DateTimeOffset Now { get; init; }
        public required DateOnly Today { get; init; }
        public required FakeHhsClient.BankData Data { get; init; }
        public required DateOnly Cut { get; init; }
        public required DateOnly Due { get; init; }

        public static Scenario Build()
        {
            var now = DateTimeOffset.UtcNow;
            var today = LocalCalendar.DateOf(now);
            DateTimeOffset Noon(DateOnly d) => new(d.ToDateTime(new TimeOnly(12, 0)), Tr);
            IEnumerable<DateOnly> LastDays(int day, int count)
            {
                var d = new DateOnly(today.Year, today.Month, day);
                if (d >= today)
                    d = d.AddMonths(-1);
                for (var i = 0; i < count; i++)
                    yield return d.AddMonths(-i);
            }
            HhsTransaction Tx(string no, DateTimeOffset at, decimal amount, string brcAlc, string islTur, string? amc, string desc, string? who = null) =>
                new(no, "R" + no, amount, "TRY", at, "D", brcAlc, islTur, amc, desc, null, who, null);

            var a1 = new List<HhsTransaction>();
            a1.AddRange(LastDays(15, 4).Select((d, i) => Tx($"SAL-{i}", Noon(d), 35000m, "A", "EFT", "05", "MAAS ODEMESI", "ABC YAZILIM AS")));
            a1.AddRange(LastDays(5, 4).Select((d, i) => Tx($"RENT-{i}", Noon(d), 12000m, "B", "HAVALE", "01", "KIRA", "AHMET KAYA")));
            a1.Add(Tx("KK-PAY", Noon(today.AddDays(-6)), 5000m, "B", "KK_ODEMESI", null, "KREDI KARTI ODEMESI"));
            a1.Add(Tx("MIGROS", now.AddMinutes(-1), 250m, "B", "UYE_ISYERI_ISLEMLERI", null, "MIGROS KADIKOY"));

            var netflixDays = LastDays(12, 4).Reverse().ToList();
            var k1 = netflixDays.Select((d, i) => new HhsCardTransaction($"NF-{i}", Noon(d), i == 3 ? 229.99m : 189.99m, "TRY", "B",
                "YURTDISI_ALISVERIS", "NETFLIX.COM", "NETFLIX.COM", null, null, null)).ToList();
            k1.Add(new HhsCardTransaction("TAKSIT", Noon(today.AddDays(-3)), 3000m, "TRY", "B", "TAKSITLI_ALISVERIS", "TEKNOSA", "TEKNOSA", null, 3, null));

            var cut = today.AddDays(-8);
            var due = today.AddDays(2);
            return new Scenario
            {
                Now = now,
                Today = today,
                Cut = cut,
                Due = due,
                Data = new FakeHhsClient.BankData
                {
                    Accounts = [new HhsAccount("A1", "TR250900205202796328220556", "AYSE", "KADIKOY", "Vadesiz TL", "TRY", "B", "VADESIZ", "Vadesiz TL", "AKTIF", null)],
                    Balances = [new HhsBalance("A1", 20000m, 0m, "TRY", now.AddMinutes(-5), null, null)],
                    Transactions = new() { ["A1"] = a1 },
                    Cards = [new HhsCard("K1", "4321", "K", "A", "F", "B", "A", "M", "Bonus Kart")],
                    CardDetails = new() { ["K1"] = new HhsCardDetail("K1", cut, due, 8000m, 2400m, 20000m, 9000m, "TRY") },
                    CardTransactions = new() { ["K1"] = k1 },
                },
            };
        }
    }

    private static async Task<T> GetAsync<T>(HttpClient c, string url) => (await c.GetFromJsonAsync<T>(url))!;

    [Fact]
    public async Task Overview_sums_cash_overdraft_and_card_debt()
    {
        var u = await factory.ConnectedWithDataAsync(SyncTests.SampleData(DateTimeOffset.UtcNow));

        var o = await GetAsync<FinancialOverviewDto>(u.Client, "/dashboard/overview");

        // A1 1000,50 · A2 −250 (KMH, kullanılabilir 250) · Gold Kart kullanılan 28754,11 / limit 60000
        Assert.Equal((1000.50m, 250m, 28754.11m), (o.TotalCash, o.OverdraftUsed, o.CardDebt));
        Assert.Equal(250m + 60000m - 28754.11m, o.AvailableCredit);
        Assert.Equal(1000.50m - 28754.11m - 250m, o.NetWorth);
        Assert.Empty(o.ExcludedCurrencies);
    }

    [Fact]
    public async Task Card_cycles_include_a_payment_plan_and_use_the_users_interest_rate()
    {
        var s = Scenario.Build();
        var u = await factory.ConnectedWithDataAsync(s.Data);
        await using (var db = factory.CreateDbContext())
        {
            var settings = await db.UserSettings.SingleAsync(x => x.UserId == u.UserId);
            settings.CardInterestRate = 0.48m; // yıllık → aylık %4
            await db.SaveChangesAsync();
        }

        var c = Assert.Single(await GetAsync<List<CardCycleDto>>(u.Client, "/cards/cycles"));

        Assert.Equal(("Bonus Kart", "4321", 2, s.Due, s.Cut.AddMonths(1)), (c.CardName, c.LastDigits, c.DaysLeft, c.DueDate, c.NextStatementDate));
        Assert.Equal((8000m, 2400m, 11000m), (c.PeriodDebt, c.MinPayment, c.AvailableLimit));
        Assert.Equal((s.Today.AddDays(1), 8000m, "Vadesiz TL", true), (c.PaymentPlan!.PayOn, c.PaymentPlan.Amount, c.PaymentPlan.FromAccountName, c.PaymentPlan.SufficientBalance));
        Assert.Equal(224m, c.PaymentPlan.MinimumOnlyInterest); // (8000 − 2400) × %4
    }

    [Fact]
    public async Task Sync_detects_rent_salary_subscription_and_splits_installments()
    {
        var u = await factory.ConnectedWithDataAsync(Scenario.Build().Data);

        await using var db = factory.CreateDbContext();
        var items = await db.RecurringItems.Where(r => r.UserId == u.UserId).ToListAsync();
        Assert.Contains(items, r => r is { Type: RecurringTypes.Rent, Source: "islAmc", ExpectedAmount: 12000m, PeriodDays: 30, DayOfMonth: 5 });
        Assert.Contains(items, r => r is { Type: RecurringTypes.Salary, ExpectedAmount: 35000m, DayOfMonth: 15 });
        var netflix = Assert.Single(items, r => r.Type == RecurringTypes.Subscription);
        Assert.Equal((RecurringStatus.Suggested, 229.99m), (netflix.Status, netflix.ExpectedAmount));
        Assert.DoesNotContain(items, r => r.Name.Contains("KREDI", StringComparison.OrdinalIgnoreCase));

        var installments = await db.Installments.Where(i => db.Cards.Any(k => k.Id == i.CardId && k.UserId == u.UserId)).ToListAsync();
        Assert.Equal(3, installments.Count);
        Assert.Equal(3000m, installments.Sum(i => i.Amount));
    }

    [Fact]
    public async Task Subscriptions_can_be_confirmed_and_rejected_ones_are_not_suggested_again()
    {
        var u = await factory.ConnectedWithDataAsync(Scenario.Build().Data);

        var list = await GetAsync<SubscriptionListDto>(u.Client, "/subscriptions");
        var netflix = Assert.Single(list.Items);
        Assert.Equal(("suggested", 0m), (netflix.Status, list.MonthlyTotal));
        Assert.Equal(new PriceIncreaseDto(189.99m, 229.99m), netflix.PriceIncrease);

        (await u.Client.PutAsJsonAsync($"/subscriptions/{netflix.Id}", new { status = "confirmed" })).EnsureSuccessStatusCode();
        Assert.Equal(229.99m, (await GetAsync<SubscriptionListDto>(u.Client, "/subscriptions")).MonthlyTotal);

        (await u.Client.PutAsJsonAsync($"/subscriptions/{netflix.Id}", new { status = "rejected" })).EnsureSuccessStatusCode();
        await using (var scope = factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<RecurringDetector>().DetectAsync(u.UserId, default);
        Assert.Empty((await GetAsync<SubscriptionListDto>(u.Client, "/subscriptions")).Items);

        var bad = await u.Client.PutAsJsonAsync($"/subscriptions/{netflix.Id}", new { status = "paused" });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        var stranger = await factory.RegisteredClientAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PutAsJsonAsync($"/subscriptions/{netflix.Id}", new { status = "confirmed" })).StatusCode);
    }

    [Fact]
    public async Task Obligations_list_card_payment_and_account_rent_but_not_card_subscriptions()
    {
        var s = Scenario.Build();
        var u = await factory.ConnectedWithDataAsync(s.Data);

        var o = await GetAsync<ObligationsDto>(u.Client, "/dashboard/obligations?days=35");

        Assert.Contains(o.Items, i => i is { Type: ObligationTypes.CardPayment, Amount: 8000m } && i.Date == s.Due);
        Assert.Contains(o.Items, i => i is { Type: ObligationTypes.Rent, Amount: 12000m } && i.Date.Day == 5);
        Assert.DoesNotContain(o.Items, i => i.Type == ObligationTypes.Subscription);
        Assert.Equal(o.Items.Sum(i => i.Amount), o.Total);
        Assert.Equal(o.Items.OrderBy(i => i.Date).Select(i => i.Date), o.Items.Select(i => i.Date));
        Assert.Equal(HttpStatusCode.BadRequest, (await u.Client.GetAsync("/dashboard/obligations?days=500")).StatusCode);
    }

    [Fact]
    public async Task Safe_to_spend_runs_until_the_detected_payday()
    {
        var u = await factory.ConnectedWithDataAsync(Scenario.Build().Data);

        var s = await GetAsync<SafeToSpendDto>(u.Client, "/dashboard/safe-to-spend");

        Assert.Equal(("payday", 15), (s.UntilReason, s.Until.Day));
        Assert.Equal(250m, s.SpentToday);
        Assert.Equal(s.DailyLimit - s.SpentToday, s.RemainingToday);
        Assert.Equal(s.Until.DayNumber - s.Date.DayNumber, s.DaysLeft);
        Assert.Contains(s.Status, new[] { SafeToSpend.Ok, SafeToSpend.Tight, SafeToSpend.Negative });
    }

    [Fact]
    public async Task Spending_breakdown_excludes_card_bill_payments()
    {
        var s = Scenario.Build();
        var u = await factory.ConnectedWithDataAsync(s.Data);
        var month = LocalCalendar.FirstOfMonth(s.Today);
        bool ThisMonth(DateTimeOffset t) => LocalCalendar.FirstOfMonth(LocalCalendar.DateOf(t)) == month;
        var expected = s.Data.Transactions["A1"].Where(t => t.BrcAlc == "B" && t.IslTur != "KK_ODEMESI" && ThisMonth(t.Zaman)).Sum(t => t.Tutar)
            + s.Data.CardTransactions["K1"].Where(t => ThisMonth(t.Tarih)).Sum(t => t.Tutar);

        var b = await GetAsync<SpendingBreakdownDto>(u.Client, "/dashboard/spending?period=this_month");

        Assert.Equal((month, expected), (b.From, b.Total));
        var g = Assert.Single(b.Groups);
        Assert.Equal(("Kategorisiz", 100m), (g.Name, g.Percent));
        Assert.Equal(HttpStatusCode.BadRequest, (await u.Client.GetAsync("/dashboard/spending?period=2020")).StatusCode);
    }

    [Fact]
    public async Task Card_recommendation_respects_the_available_limit()
    {
        var u = await factory.ConnectedWithDataAsync(Scenario.Build().Data);

        var ok = await GetAsync<CardRecommendationDto>(u.Client, "/cards/recommendation?amount=1000");
        Assert.Equal(("Bonus Kart", true), (ok.Best!.CardName, ok.Best.LimitSufficient));
        Assert.True(ok.Best.InterestFreeDays > 0);
        Assert.StartsWith("Kesim ", ok.Reason);

        var tooMuch = await GetAsync<CardRecommendationDto>(u.Client, "/cards/recommendation?amount=12000");
        Assert.Null(tooMuch.Best);
        Assert.False(Assert.Single(tooMuch.Alternatives).LimitSufficient);
    }

    [Fact]
    public async Task Simulation_shows_the_effect_on_daily_limit_and_negative_balance()
    {
        var u = await factory.ConnectedWithDataAsync(Scenario.Build().Data);
        var today = LocalCalendar.DateOf(DateTimeOffset.UtcNow);

        var huge = await (await u.Client.PostAsJsonAsync("/simulations/expense",
            new { amount = 1_000_000m, frequency = "once", startDate = today })).Content.ReadFromJsonAsync<SimulationResultDto>();
        Assert.True(huge!.GoesNegative);
        Assert.Equal(today, huge.NegativeDate);
        Assert.Equal(0m, huge.NewDailyLimit);
        Assert.NotEmpty(huge.RiskyMonths);

        var small = await (await u.Client.PostAsJsonAsync("/simulations/expense",
            new { amount = 600m, frequency = "installment", installments = 6, startDate = today })).Content.ReadFromJsonAsync<SimulationResultDto>();
        Assert.Equal(100m, small!.MonthlyImpact);
        Assert.True(small.NewDailyLimit <= small.CurrentDailyLimit);

        var invalid = await u.Client.PostAsJsonAsync("/simulations/expense", new { amount = 600m, frequency = "installment", startDate = today });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task Cashflow_forecast_has_daily_points_and_expected_salary()
    {
        var u = await factory.ConnectedWithDataAsync(Scenario.Build().Data);

        var f = await GetAsync<CashflowForecastDto>(u.Client, "/dashboard/cashflow?days=60");

        Assert.Equal(60, f.Points.Count);
        Assert.Equal(20000m, f.StartBalance);
        Assert.Contains(f.Events, e => e is { Type: "income", Amount: 35000m });
        Assert.Contains(f.Events, e => e is { Type: ObligationTypes.CardPayment, Amount: -8000m });
    }

    [Fact]
    public async Task Alerts_are_created_after_sync_once_and_can_be_marked_read()
    {
        var u = await factory.ConnectedWithDataAsync(Scenario.Build().Data);

        var inbox = await GetAsync<AlertInboxDto>(u.Client, "/alerts");
        var due = Assert.Single(inbox.Items, a => a.Type == AlertTypes.CardDue);
        Assert.Equal(("warning", "Bonus Kart son ödeme 2 gün sonra"), (due.Severity, due.Title));
        Assert.Equal("Dönem borcu 8.000,00 ₺, asgari 2.400,00 ₺.", due.Body);
        Assert.Contains(inbox.Items, a => a.Type == AlertTypes.SubscriptionSuggested && a.Title.Contains("Netflix", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(inbox.Items.Count(a => a.ReadAt is null), inbox.UnreadCount);

        await using (var scope = factory.Services.CreateAsyncScope())
            Assert.Equal(0, await scope.ServiceProvider.GetRequiredService<AlertRules>().EvaluateAsync(u.UserId, default));

        Assert.Equal(HttpStatusCode.NoContent, (await u.Client.PostAsync($"/alerts/{due.Id}/read", null)).StatusCode);
        Assert.Equal(inbox.UnreadCount - 1, (await GetAsync<AlertInboxDto>(u.Client, "/alerts")).UnreadCount);

        var stranger = await factory.RegisteredClientAsync();
        var res = await stranger.PostAsync($"/alerts/{due.Id}/read", null);
        Assert.Equal("alert_not_found", (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }
}
