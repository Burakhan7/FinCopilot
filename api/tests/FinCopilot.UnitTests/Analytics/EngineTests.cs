using FinCopilot.Application.Alerts;
using FinCopilot.Application.Analytics;
using FinCopilot.Application.Enrichment;
using FinCopilot.Domain.BankData;
using FinCopilot.Domain.Enrichment;

namespace FinCopilot.UnitTests.Analytics;

public class RecurringPatternTests
{
    private static readonly DateOnly Today = new(2026, 12, 3);

    private static List<Occurrence> Monthly(int count, decimal amount, int day = 12, DateOnly? lastMonth = null)
    {
        var last = lastMonth ?? new DateOnly(2026, 11, day);
        return Enumerable.Range(0, count).Select(i => new Occurrence(last.AddMonths(-i), amount)).Reverse().ToList();
    }

    [Fact]
    public void Monthly_subscription_is_detected_with_next_date_on_the_same_day()
    {
        var p = RecurringPatterns.Detect(Monthly(6, 229.99m), Today);

        Assert.NotNull(p);
        Assert.Equal((30, 229.99m, 12, new DateOnly(2026, 12, 12)), (p.PeriodDays, p.ExpectedAmount, p.DayOfMonth!.Value, p.NextDate));
        Assert.Null(p.PreviousAmount);
    }

    [Fact]
    public void Price_increase_is_reported_and_still_counts_as_the_same_subscription()
    {
        var items = Monthly(5, 189.99m);
        items[^1] = items[^1] with { Amount = 229.99m };

        var p = RecurringPatterns.Detect(items, Today);

        Assert.Equal((229.99m, 189.99m), (p!.ExpectedAmount, p.PreviousAmount!.Value));
    }

    [Fact]
    public void Weekly_payments_are_detected()
    {
        var items = Enumerable.Range(0, 6).Select(i => new Occurrence(Today.AddDays(-7 * i - 1), 450m)).ToList();

        Assert.Equal(7, RecurringPatterns.Detect(items, Today)!.PeriodDays);
    }

    [Theory]
    [InlineData("too_few")]
    [InlineData("irregular")]
    [InlineData("amount_jumps")]
    [InlineData("stopped")]
    public void Not_recurring(string when)
    {
        var items = when switch
        {
            "too_few" => Monthly(2, 100m),
            "irregular" => [new(new(2026, 6, 1), 100m), new(new(2026, 6, 9), 100m), new(new(2026, 8, 20), 100m), new(new(2026, 11, 2), 100m)],
            "amount_jumps" => [.. Monthly(3, 100m).Take(2), new(new DateOnly(2026, 11, 12), 400m)],
            _ => Monthly(5, 100m, lastMonth: new DateOnly(2026, 8, 12)),
        };

        Assert.Null(RecurringPatterns.Detect(items, Today));
    }

    [Theory]
    [InlineData("NETFLIX.COM 4521 AMSTERDAM", "NETFLIX COM AMSTERDAM")]
    [InlineData("OPENAI *CHATGPT", "OPENAI CHATGPT")]
    [InlineData("istanbul kart dolum", "İSTANBUL KART DOLUM")]
    [InlineData("1234 5678", null)]
    [InlineData(null, null)]
    public void Counterparty_is_normalized(string? raw, string? expected) =>
        Assert.Equal(expected, RecurringPatterns.NormalizeCounterparty(raw));
}

public class CashflowMathTests
{
    [Fact]
    public void Monthly_occurrences_keep_the_day_and_clamp_short_months()
    {
        var dates = CashflowMath.Occurrences(new DateOnly(2026, 12, 31), 30, 31, new DateOnly(2026, 12, 1), new DateOnly(2027, 3, 31)).ToList();

        Assert.Equal([new(2026, 12, 31), new(2027, 1, 31), new(2027, 2, 28), new(2027, 3, 31)], dates);
    }

    [Fact]
    public void Past_next_date_is_rolled_forward_into_the_window()
    {
        var dates = CashflowMath.Occurrences(new DateOnly(2026, 10, 5), 30, 5, new DateOnly(2026, 12, 3), new DateOnly(2027, 1, 10)).ToList();

        // Ekim'deki "sonraki" tarih geçmişte; pencereye ileri sarılır (Kasım atlanır).
        Assert.Equal([new(2026, 12, 5), new(2027, 1, 5)], dates);
    }

    [Fact]
    public void Installment_is_paid_on_the_due_day_after_its_statement()
    {
        // Kesim 25, son ödeme 5 → aralık taksiti 5 ocakta ödenir.
        Assert.Equal(new DateOnly(2027, 1, 5), CashflowMath.InstallmentPayDate(new DateOnly(2026, 12, 1), 25, 5));
        // Kesim 1, son ödeme 11 → aynı ay.
        Assert.Equal(new DateOnly(2026, 12, 11), CashflowMath.InstallmentPayDate(new DateOnly(2026, 12, 1), 1, 11));
    }

    [Fact]
    public void Forecast_finds_the_first_negative_day()
    {
        var from = new DateOnly(2026, 12, 3);
        var events = new[]
        {
            new CashEvent(from.AddDays(2), -800m, "bill", "Kira"),
            new CashEvent(from.AddDays(4), 5000m, "income", "Maaş"),
        };

        var (points, negative) = CashflowMath.Forecast(500m, events, from, 6);

        Assert.Equal(from.AddDays(2), negative);
        Assert.Equal([500m, 500m, -300m, -300m, 4700m, 4700m], points.Select(p => p.Balance));
    }

    [Fact]
    public void Daily_limit_adds_back_todays_spending_and_never_goes_below_zero()
    {
        Assert.Equal(400m, CashflowMath.DailyLimit(liquid: 4900m, committedUntil: 1100m, spentToday: 200m, daysLeft: 10));
        Assert.Equal(0m, CashflowMath.DailyLimit(1000m, 5000m, 0m, 10));
        Assert.Equal(0m, CashflowMath.DailyLimit(1000m, 0m, 0m, 0));
    }

    [Fact]
    public void Next_payday_is_this_month_if_still_ahead_otherwise_next_month()
    {
        Assert.Equal(new DateOnly(2026, 12, 15), CashflowMath.NextPayday(15, new DateOnly(2026, 12, 3)));
        Assert.Equal(new DateOnly(2027, 1, 15), CashflowMath.NextPayday(15, new DateOnly(2026, 12, 15)));
        Assert.Equal(new DateOnly(2027, 2, 28), CashflowMath.NextPayday(31, new DateOnly(2027, 1, 31)));
    }
}

public class InstallmentAndCardTests
{
    [Fact]
    public void Installments_split_evenly_with_the_remainder_on_the_last_one()
    {
        var t = new CardTransaction
        {
            Id = Guid.NewGuid(), CardId = Guid.NewGuid(), IslemNo = "X", Currency = "TRY", Direction = "B",
            Amount = 1000m, InstallmentCount = 3, OccurredAt = new DateTimeOffset(2026, 11, 20, 10, 0, 0, TimeSpan.FromHours(3)),
        };

        var parts = InstallmentExtractor.Split(t, statementDay: 25).ToList();

        Assert.Equal([333.33m, 333.33m, 333.34m], parts.Select(p => p.Amount));
        Assert.Equal(1000m, parts.Sum(p => p.Amount));
        Assert.Equal([new(2026, 11, 1), new(2026, 12, 1), new(2027, 1, 1)], parts.Select(p => p.DueMonth));
        Assert.Equal(new DateOnly(2026, 12, 1), InstallmentExtractor.Split(t, statementDay: 15).First().DueMonth);
        Assert.Equal(new DateOnly(2026, 12, 1), InstallmentExtractor.Split(t, statementDay: null).First().DueMonth);
    }

    [Fact]
    public void Card_cycle_for_todays_purchase()
    {
        // Son kesim 25 kasım, son ödeme 5 aralık (10 gün). Bugün 3 aralık → kesim 25 aralık, ödeme 4 ocak.
        var (cut, pay) = RecommendCardHandler.NextCycle(new DateOnly(2026, 11, 25), new DateOnly(2026, 12, 5), new DateOnly(2026, 12, 3));
        Assert.Equal((new DateOnly(2026, 12, 25), new DateOnly(2027, 1, 4)), (cut, pay));

        // Kesimden hemen sonra harcama bir sonraki aya kalır.
        var (cut2, _) = RecommendCardHandler.NextCycle(new DateOnly(2026, 11, 25), new DateOnly(2026, 12, 5), new DateOnly(2026, 12, 26));
        Assert.Equal(new DateOnly(2027, 1, 25), cut2);
    }

    [Fact]
    public void Simulation_installments_sum_to_the_amount()
    {
        var cmd = new SimulateExpenseCommand(Guid.Empty, 1000m, ExpenseFrequency.Installment, new DateOnly(2026, 12, 10), 3);

        var events = SimulateExpenseHandler.Expand(cmd, cmd.StartDate, new DateOnly(2027, 6, 1)).ToList();

        Assert.Equal(3, events.Count);
        Assert.Equal(-1000m, events.Sum(e => e.Amount));
        Assert.Equal([new(2026, 12, 10), new(2027, 1, 10), new(2027, 2, 10)], events.Select(e => e.Date));
    }
}

public class SafeToSpendTests
{
    private static readonly DateOnly Today = new(2026, 12, 3);

    private static CashflowContext Context(decimal liquid, int? payday = 15, decimal spentToday = 0, params RecurringItem[] recurring) =>
        new(Today, liquid, [], [], recurring, [], payday, spentToday);

    private static RecurringItem Rent(decimal amount, DateOnly next) => new()
    {
        Id = Guid.NewGuid(), UserId = Guid.Empty, Type = RecurringTypes.Rent, Name = "Kira", Status = RecurringStatus.Confirmed,
        Source = "islAmc", CounterpartyKey = "acct:out:EV SAHIBI", ExpectedAmount = amount, PeriodDays = 30, DayOfMonth = next.Day,
        NextExpectedDate = next,
    };

    [Fact]
    public void Limit_spreads_what_is_left_after_known_payments_until_payday()
    {
        var c = Context(6000m, 15, 100m, Rent(1200m, new DateOnly(2026, 12, 10)));

        var s = SafeToSpend.Compute(c, [], new AnalyticsOptions());

        // (6000 − 1200 + 100) / 12 gün
        Assert.Equal((408.33m, 308.33m, 12, "payday", "ok"), (s.DailyLimit, s.RemainingToday, s.DaysLeft, s.UntilReason, s.Status));
    }

    [Fact]
    public void Without_payday_it_runs_to_month_end_inclusive()
    {
        var s = SafeToSpend.Compute(Context(2900m, payday: null), [], new AnalyticsOptions());

        Assert.Equal((new DateOnly(2026, 12, 31), "month_end", 29, 100m), (s.Until, s.UntilReason, s.DaysLeft, s.DailyLimit));
    }

    [Fact]
    public void Overspending_today_is_tight_and_not_enough_money_is_negative()
    {
        var tight = SafeToSpend.Compute(Context(1200m, 15, spentToday: 150m), [], new AnalyticsOptions());
        Assert.Equal(("tight", 112.5m, -37.5m), (tight.Status, tight.DailyLimit, tight.RemainingToday));

        var negative = SafeToSpend.Compute(Context(500m, 15, 0m, Rent(1200m, new DateOnly(2026, 12, 10))), [], new AnalyticsOptions());
        Assert.Equal(("negative", 0m, new DateOnly(2026, 12, 10)), (negative.Status, negative.DailyLimit, negative.ProjectedNegativeDate!.Value));
    }

    [Fact]
    public void Alert_body_is_read_from_payload_and_money_is_turkish()
    {
        Assert.Equal("Dönem borcu", ListAlertsHandler.BodyOf("""{"body":"Dönem borcu","data":{}}"""));
        Assert.Null(ListAlertsHandler.BodyOf("""{"consentId":"x"}"""));
        Assert.Equal("8.420,50 ₺", AlertRules.Money(8420.5m));
    }
}
