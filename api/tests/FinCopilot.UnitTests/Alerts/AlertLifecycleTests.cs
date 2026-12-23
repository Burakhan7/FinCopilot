using FinCopilot.Application.Alerts;
using FinCopilot.Domain.Outputs;
using FinCopilot.Domain.Rules;

namespace FinCopilot.UnitTests.Alerts;

/// <summary>Uyarı yaşam döngüsü ve şiddet kuralları (İP5-7).</summary>
public class AlertLifecycleTests
{
    private static readonly Guid User = Guid.NewGuid();
    private static readonly AlertsOptions O = new();
    private static readonly DateTimeOffset T0 = new(2027, 1, 10, 8, 0, 0, TimeSpan.FromHours(3));

    private static AlertCandidate C(string severity = AlertSeverity.Warning, string key = "negative_forecast:total", string title = "Eksi") =>
        new(AlertType.NegativeForecast, key, "total", severity, title, "{}");

    private sealed class Store
    {
        public List<Alert> All { get; } = [];
        public AlertChanges Run(DateTimeOffset at, params AlertCandidate[] candidates)
        {
            var open = All.Where(a => a.ResolvedAt is null).ToList();
            var r = AlertLifecycle.Apply(User, open, candidates, g => All.Count(a => a.GroupKey == g) + 1, at, O);
            All.AddRange(r.Created);
            return r;
        }
    }

    [Fact]
    public void Ongoing_condition_keeps_a_single_record_and_updates_it()
    {
        var s = new Store();
        Assert.Single(s.Run(T0, C()).Created);
        var r = s.Run(T0.AddHours(6), C(title: "Eksi, güncel"));
        Assert.Empty(r.Created);
        var a = Assert.Single(s.All);
        Assert.Equal(("Eksi, güncel", "negative_forecast:total#1", 0), (a.Title, a.DedupeKey, a.MissedCount));
    }

    [Fact]
    public void Condition_gone_for_two_evaluations_resolves_but_one_miss_does_not()
    {
        var s = new Store();
        s.Run(T0, C());
        Assert.Empty(s.Run(T0.AddHours(6)).Resolved);          // tek değerlendirmede yok
        s.Run(T0.AddHours(12), C());                            // geri döndü: çözülmedi, sayaç sıfır
        var a = Assert.Single(s.All);
        Assert.Equal((0, (DateTimeOffset?)null), (a.MissedCount, a.ResolvedAt));

        s.Run(T0.AddHours(18));
        Assert.Single(s.Run(T0.AddHours(19)).Resolved);         // ardışık ikinci
        Assert.NotNull(a.ResolvedAt);
    }

    [Fact]
    public void Condition_gone_for_24_hours_resolves_on_the_first_miss()
    {
        var s = new Store();
        s.Run(T0, C());
        Assert.Single(s.Run(T0.AddHours(24)).Resolved);
    }

    [Fact]
    public void Recurrence_after_resolution_is_a_new_record()
    {
        var s = new Store();
        s.Run(T0, C());
        s.Run(T0.AddDays(1));
        s.Run(T0.AddDays(2), C());
        Assert.Equal(["negative_forecast:total#1", "negative_forecast:total#2"], s.All.Select(a => a.DedupeKey));
        Assert.Single(s.All, a => a.ResolvedAt is null);
    }

    [Fact]
    public void Escalation_raises_severity_and_marks_unread_but_never_lowers()
    {
        var s = new Store();
        s.Run(T0, C(AlertSeverity.Info));
        var a = s.All[0];
        a.ReadAt = T0.AddHours(1);

        var r = s.Run(T0.AddHours(6), C(AlertSeverity.Warning));
        Assert.Same(a, Assert.Single(r.Escalated));
        Assert.Equal((AlertSeverity.Warning, T0.AddHours(6), (DateTimeOffset?)null), (a.Severity, a.EscalatedAt, a.ReadAt));

        Assert.Empty(s.Run(T0.AddHours(12), C(AlertSeverity.Info)).Escalated);
        Assert.Equal(AlertSeverity.Warning, a.Severity);
    }

    // ------------------------------------------------------------ şiddet kuralları

    [Fact]
    public void Card_due_severity_follows_the_plan_and_rises_one_day_before()
    {
        Assert.Equal(AlertSeverity.Info, AlertRules.CardDue(PaymentPlanStatus.FullAfterIncome, 3));
        Assert.Equal(AlertSeverity.Warning, AlertRules.CardDue(PaymentPlanStatus.Partial, 3));
        Assert.Equal(AlertSeverity.Critical, AlertRules.CardDue(PaymentPlanStatus.Partial, 1));
        Assert.Equal(AlertSeverity.Critical, AlertRules.CardDue(PaymentPlanStatus.Shortfall, 0));
        Assert.Null(AlertRules.CardDue(PaymentPlanStatus.Full, 1));
    }

    [Fact]
    public void Negative_forecast_known_is_warning_or_critical_trend_is_info()
    {
        Assert.Equal(AlertSeverity.Warning, AlertRules.Negative(true, -500m, O));
        Assert.Equal(AlertSeverity.Critical, AlertRules.Negative(true, -6_000m, O));
        Assert.Equal(AlertSeverity.Info, AlertRules.Negative(false, -6_000m, O));
        // KMH'si olmayan hesapta bilinen ödeme bakiyeyi aşıyor: tutardan bağımsız critical
        Assert.Equal(AlertSeverity.Critical, AlertRules.Negative(true, -10m, O, "payment_failure"));
        Assert.Equal(AlertSeverity.Info, AlertRules.Negative(false, -10m, O, "trend"));
    }

    [Fact]
    public void Kmh_escalates_on_the_8th_day_of_the_current_negative_streak_even_after_an_accrual()
    {
        // 25.01'de eksiye düşer (−2.000), 01.02'de bankanın faiz satırı (−30) gelir; seri faiz satırıyla bölünmez.
        DateTimeOffset At(int month, int day, int hour) => KmhCalculator.StartOf(new DateOnly(2027, month, day)).AddHours(hour);
        var moves = new List<BalanceMove>
        {
            new(Guid.NewGuid(), At(1, 25, 12), -3_000m, false),
            new(Guid.NewGuid(), At(2, 1, 2), -30m, true),
        };
        int Streak(DateOnly today)
        {
            var anchor = KmhCalculator.BalanceAt(-2_030m, At(2, 1, 23), moves, KmhCalculator.StartOf(today.AddDays(1)).AddTicks(-1));
            var eod = KmhCalculator.EndOfDay(anchor, KmhCalculator.StartOf(today.AddDays(1)).AddTicks(-1), moves, new DateOnly(2027, 1, 1), today);
            return KmhCalculator.NegativeStreak(eod, today);
        }

        Assert.Equal(7, Streak(new DateOnly(2027, 1, 31)));
        Assert.Equal(AlertSeverity.Info, AlertRules.Kmh(false, 7, 20m, O));
        Assert.Equal(8, Streak(new DateOnly(2027, 2, 1)));
        Assert.Equal(AlertSeverity.Warning, AlertRules.Kmh(false, 8, 20m, O));
    }

    [Fact]
    public void Kmh_small_is_info_actionable_is_warning_and_long_or_costly_rises_once()
    {
        Assert.Equal(AlertSeverity.Info, AlertRules.Kmh(false, 2, 3m, O));
        Assert.Equal(AlertSeverity.Warning, AlertRules.Kmh(true, 2, 3m, O));
        Assert.Equal(AlertSeverity.Warning, AlertRules.Kmh(false, 8, 3m, O));     // 8. gün
        Assert.Equal(AlertSeverity.Critical, AlertRules.Kmh(true, 3, 120m, O));   // faiz > 100 TL
        Assert.Equal(AlertSeverity.Critical, AlertRules.Kmh(true, 30, 500m, O));  // bir kademe, iki değil
    }

    [Fact]
    public void Salary_is_info_then_warning_after_five_days()
    {
        var expected = new DateOnly(2027, 1, 15);
        Assert.Equal(AlertSeverity.Info, AlertRules.Salary(new DateOnly(2027, 1, 19), expected, O));
        Assert.Equal(AlertSeverity.Warning, AlertRules.Salary(new DateOnly(2027, 1, 20), expected, O));
    }

    [Fact]
    public void Yearly_impact_of_a_monthly_price_increase()
    {
        Assert.Equal(240m, AlertRules.YearlyImpact(100m, 120m, 30));
    }
}
