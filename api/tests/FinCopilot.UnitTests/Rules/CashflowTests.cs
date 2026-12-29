using System.Globalization;
using FinCopilot.Domain.Rules;

namespace FinCopilot.UnitTests.Rules;

/// <summary>Nakit akışı tahmini, kart ekstresi tahmini, maaş günü ve günlük limit (İP5-5); beklenen değerler elle hesaplandı.</summary>
public class CashflowTests
{
    private static readonly FinancialParameters P = CardCycleCalculatorTests.P;
    private static DateOnly D(string iso) => DateOnly.Parse(iso, CultureInfo.InvariantCulture);

    // ------------------------------------------------------------ kart harcaması medyanı

    private static CardSpend S(string day, decimal amount) => new(D(day), amount);

    [Fact]
    public void Card_spend_is_the_median_of_three_windows()
    {
        // Pencereler (bugün 01.04 hariç): [01.03, 31.03) [30.01, 01.03) [31.12, 30.01) → 3.000, 6.000, 3.000 → medyan 3.000
        var rows = new[] { S("2027-03-10", 3_000m), S("2027-02-10", 6_000m), S("2027-01-10", 3_000m) };
        var e = CardSpendEstimator.Estimate(rows, D("2027-04-01"), D("2026-01-01"));
        Assert.Equal((3_000m, 100m, 3, 0, (string?)null), (e.Monthly, e.Daily, e.Months, e.Excluded, e.Note));
    }

    [Fact]
    public void One_off_purchase_does_not_move_the_median()
    {
        // 20.000 TL tek alışveriş: ilk medyan 3.000 → 9.000'den büyük tek işlem girmez → 3.000, 3.000, 3.000
        var rows = new[] { S("2027-03-10", 3_000m), S("2027-02-10", 3_000m), S("2027-02-11", 20_000m), S("2027-01-10", 3_000m) };
        var e = CardSpendEstimator.Estimate(rows, D("2027-04-01"), D("2026-01-01"));
        Assert.Equal((3_000m, 1), (e.Monthly, e.Excluded));
    }

    [Fact]
    public void Refunds_are_netted_and_short_history_uses_available_months()
    {
        // Veri 45 gün önce başladı: yalnız son pencere; 2.000 − 500 iade = 1.500
        var e = CardSpendEstimator.Estimate([S("2027-03-10", 2_000m), S("2027-03-12", -500m)], D("2027-04-01"), D("2027-02-15"));
        Assert.Equal((1_500m, 50m, 1), (e.Monthly, e.Daily, e.Months));
        Assert.Contains("1 aylık", e.Note);

        var none = CardSpendEstimator.Estimate([], D("2027-04-01"), null);
        Assert.Equal((0m, 0), (none.Monthly, none.Months));
        Assert.Contains("0 alındı", none.Note);
    }

    // ------------------------------------------------------------ kart ekstresi

    private static CardForecastInput Card(DateOnly next, DateOnly due, decimal openKnown, decimal daily, bool inclusive = true,
        decimal closedRemaining = 0, DateOnly? closedDue = null, Dictionary<int, decimal>? installments = null) =>
        new(Guid.NewGuid(), "Kart", "Banka", null, closedRemaining, closedDue, next, due, openKnown, 0, inclusive, installments ?? [],
            new CardSpendEstimate(daily * 30, daily, 3, 0, null));

    [Fact]
    public void Open_period_mid_month_is_known_plus_days_until_cutoff()
    {
        // 13.01, kesim 25.01 (dahil): 12 gün × 200 = 2.400; son ödeme 04.02
        var c = Card(D("2027-01-25"), D("2027-02-04"), 6_000m, 200m, installments: new() { [1] = 1_000m });
        var dues = CardForecaster.Dues(c, D("2027-01-13"), D("2027-03-31"));

        var open = dues.Single(d => d.Period == 0);
        Assert.Equal((D("2027-02-04"), 6_000m, 2_400m), (open.Due, open.Known, open.Estimated));
        Assert.Contains("bilinen 6.000,00 TL + tahmini 2.400,00 TL (12 gün × 200,00 TL)", open.Text);
        // Sonraki dönem: kesim 25.02, son ödeme 07.03 (aynı gün farkı); taksit + aylık tahmin
        var next = dues.Single(d => d.Period == 1);
        Assert.Equal((D("2027-03-07"), 1_000m, 6_000m), (next.Due, next.Known, next.Estimated));
    }

    [Fact]
    public void Day_after_cutoff_has_closed_statement_and_almost_empty_open_period()
    {
        var c = Card(D("2027-02-25"), D("2027-03-07"), 300m, 200m, closedRemaining: 8_000m, closedDue: D("2027-02-04"));
        var dues = CardForecaster.Dues(c, D("2027-01-26"), D("2027-03-31"));

        var closed = dues.Single(d => d.Period == -1);
        Assert.Equal((D("2027-02-04"), 8_000m, 0m), (closed.Due, closed.Known, closed.Estimated));
        var open = dues.Single(d => d.Period == 0);
        Assert.Equal((300m, 30 * 200m), (open.Known, open.Estimated)); // 26.01 → 25.02: 30 gün
    }

    [Fact]
    public void Exclusive_cutoff_counts_one_day_less_and_overdue_statement_is_due_today()
    {
        var c = Card(D("2027-01-25"), D("2027-02-04"), 0m, 100m, inclusive: false, closedRemaining: 500m, closedDue: D("2027-01-05"));
        var dues = CardForecaster.Dues(c, D("2027-01-13"), D("2027-02-28"));
        Assert.Equal(1_100m, dues.Single(d => d.Period == 0).Estimated); // 11 gün
        Assert.Equal(D("2027-01-13"), dues.Single(d => d.Period == -1).Due);
    }

    [Fact]
    public void Installments_land_in_their_future_periods()
    {
        var c = Card(D("2027-01-25"), D("2027-02-04"), 0m, 0m, installments: new() { [1] = 1_000m, [2] = 1_000m, [3] = 500m });
        var dues = CardForecaster.Dues(c, D("2027-01-13"), D("2027-05-31"));
        Assert.Equal([(D("2027-03-07"), 1_000m), (D("2027-04-04"), 1_000m), (D("2027-05-05"), 500m)],
            dues.Where(d => d.Period > 0).Select(d => (d.Due, d.Total)).ToList());
    }

    [Fact]
    public void Period_of_follows_the_cutoff_rule()
    {
        Assert.Equal((0, D("2027-02-04")), CardForecaster.PeriodOf(D("2027-01-25"), D("2027-02-04"), true, D("2027-01-25")));
        Assert.Equal((1, D("2027-03-07")), CardForecaster.PeriodOf(D("2027-01-25"), D("2027-02-04"), false, D("2027-01-25")));
        Assert.Equal((1, D("2027-03-07")), CardForecaster.PeriodOf(D("2027-01-25"), D("2027-02-04"), true, D("2027-01-26")));
    }

    // ------------------------------------------------------------ nakit akışı

    private static readonly Guid A = Guid.NewGuid(), B = Guid.NewGuid();

    /// <summary>
    /// 10 günlük elle hesaplanmış senaryo, her olay türü bir kez: A (KMH'li, 5.000, değişken 100/gün), B (KMH yok, 2.000).
    /// 01.01 A fatura −200; 03.01 B kira −2.500; 05.01 hesabı bilinmeyen −300; 07.01 A kart −1.000; 08.01 A maaş +4.000.
    /// </summary>
    private static CashflowResult TenDays() => CashflowProjector.Project(new CashflowInput(D("2027-01-01"), D("2027-01-10"),
        [new CashAccount(A, "Maaş hesabı", "Anadolu", "9001", 5_000m, true, 100m), new CashAccount(B, "Kira hesabı", "Ege", "9002", 2_000m, false, 0m)],
        [
            new CashEvent(D("2027-01-01"), A, -200m, "expense", "Fatura"),
            new CashEvent(D("2027-01-03"), B, -2_500m, "expense", "Kira"),
            new CashEvent(D("2027-01-05"), null, -300m, "expense", "Spor salonu"),
            new CashEvent(D("2027-01-07"), A, -1_000m, "card", "Kart"),
            new CashEvent(D("2027-01-08"), A, 4_000m, "income", "Maaş"),
        ], 1_000m, P));

    [Fact]
    public void Ten_day_scenario_matches_hand_calculation()
    {
        var r = TenDays();
        var a = r.Days.Select(d => d.Accounts[A]).ToList();
        Assert.Equal([4_800m, 4_700m, 4_600m, 4_500m, 4_400m, 4_300m, 3_200m, 7_100m, 7_000m, 6_900m], a);
        Assert.Equal([2_000m, 2_000m, -500m], r.Days.Take(3).Select(d => d.Accounts[B]).ToList());
        Assert.Equal([0m, 0m, 0m, 0m, -300m], r.Days.Take(5).Select(d => d.Unattributed).ToList());
        Assert.Equal((2_400m, D("2027-01-07"), (DateOnly?)null), (r.Lowest, r.LowestDate, r.FirstNegative));
    }

    [Fact]
    public void Accounts_plus_unattributed_equal_total()
    {
        Assert.All(TenDays().Days, d => Assert.Equal(d.Total, d.Accounts.Values.Sum() + d.Unattributed));
    }

    [Fact]
    public void Account_without_kmh_going_negative_may_fail_and_gets_a_preventive_transfer()
    {
        var r = TenDays();
        var risk = Assert.Single(r.Risks);
        Assert.Equal((B, "payment_failure", D("2027-01-03"), -500m), (risk.AccountId, risk.Kind, risk.FirstNegative, risk.Lowest));
        Assert.Contains("ödeme başarısız olabilir", risk.Text);
        Assert.Contains("Kira", risk.Text);

        // D20: B'nin D'ye kadar en düşüğü −500 → güvenlik payıyla 1.500; A'nın bilinen en düşüğü 3.800 (değişken harcama yok) − 1.000 = 2.800
        var t = Assert.Single(r.Transfers);
        Assert.Equal((B, D("2027-01-03"), 1_500m, 1_500m, 0m), (t.AccountId, t.Before, t.Needed, t.Amount, t.Shortfall));
        var step = Assert.Single(t.Steps);
        Assert.True(step.Transfer);
        Assert.Contains("03.01.2027 tarihinden önce Anadolu Maaş hesabı hesabından 1.500,00 TL'yi FAST ile", step.Text);
        // S9: hedef ve kaynak; bu projeksiyonla (A'da değişken harcama dahil) aktarmazsan / bugün aktarırsan en düşük
        Assert.Collection(t.Balances!,
            b => Assert.Equal(("target", 2_000m, -500m, D("2027-01-03"), 1_000m, D("2027-01-03")),
                (b.Role, b.Today, b.LowestWithout, b.LowestWithoutDate, b.LowestWith, b.LowestWithDate)),
            b => Assert.Equal(("source", A, 5_000m, 3_200m, D("2027-01-07"), 1_700m, D("2027-01-07")),
                (b.Role, b.AccountId, b.Today, b.LowestWithout, b.LowestWithoutDate, b.LowestWith, b.LowestWithDate)));
    }

    [Fact]
    public void Rent_account_in_kmh_reports_interest_and_same_bank_transfer()
    {
        var rent = Guid.NewGuid();
        var r = CashflowProjector.Project(new CashflowInput(D("2027-01-01"), D("2027-01-10"),
            [new CashAccount(rent, "Kira hesabı", "Anadolu", "9001", 1_000m, true, 0m), new CashAccount(A, "Birikim", "Anadolu", "9001", 10_000m, false, 0m)],
            [new CashEvent(D("2027-01-05"), rent, -3_000m, "expense", "Kira")], 1_000m, P));

        var risk = Assert.Single(r.Risks);
        // −2.000 × 6 gün × 0,0425 / 30 = 17,00 faiz + 2,55 × 2 vergi
        Assert.Equal(("kmh_risk", D("2027-01-05"), 22.10m), (risk.Kind, risk.FirstNegative, risk.KmhInterest));
        // Limit bankadan gelmiyor: faiz "limit yeterse" diye yazılır (sayı aynı).
        Assert.EndsWith("KMH limitin yeterse tahmini faiz 22,10 TL; yetmezse ödeme gerçekleşmeyebilir.", risk.Text);
        var step = Assert.Single(Assert.Single(r.Transfers).Steps);
        Assert.Equal((A, 3_000m, false), (step.AccountId, step.Amount, step.Transfer));
        Assert.Contains("05.01.2027 tarihinden önce Birikim hesabından 3.000,00 TL'yi Kira hesabı hesabına aktar.", step.Text);
    }

    [Fact]
    public void No_transfer_when_the_total_is_negative_too()
    {
        var r = CashflowProjector.Project(new CashflowInput(D("2027-01-01"), D("2027-01-05"),
            [new CashAccount(A, "A", "Anadolu", "9001", 100m, true, 0m), new CashAccount(B, "B", "Ege", "9002", 100m, false, 0m)],
            [new CashEvent(D("2027-01-02"), A, -1_000m, "expense", "Kira")], 1_000m, P));
        Assert.Equal(D("2027-01-02"), r.FirstNegative);
        Assert.Empty(r.Transfers);
    }

    [Fact]
    public void No_income_and_no_card_only_variable_spending_runs_down()
    {
        // 1.000 TL, günde 150 (yarından): 08.01 −50, 10.01 −350; KMH yok → ödeme başarısız olabilir; başka hesap yok → aktarım yok
        var r = CashflowProjector.Project(new CashflowInput(D("2027-01-01"), D("2027-01-10"),
            [new CashAccount(A, "A", "Anadolu", "9001", 1_000m, false, 150m)], [], 1_000m, P));
        Assert.Equal((D("2027-01-08"), -350m, D("2027-01-10")), (r.FirstNegative, r.Lowest, r.LowestDate));
        Assert.Equal("payment_failure", Assert.Single(r.Risks).Kind);
        Assert.Empty(r.Transfers);
        Assert.Empty(r.KnownRisks!); // yalnız harcama hızından: bilinen risk değil (8A)
    }

    // ------------------------------------------------------------ maaş günü

    private static IncomeItem I(string type, string activity, string next, decimal amount, string name = "Gelir") =>
        new(type, activity, 30, D(next), amount, name);

    [Fact]
    public void Payday_setting_31_is_clamped_to_month_end()
    {
        Assert.Equal(D("2027-11-30"), PaydayResolver.Resolve(31, [], D("2027-11-10")).Until);
        Assert.Equal(D("2027-12-31"), PaydayResolver.Resolve(31, [], D("2027-11-30")).Until);
        Assert.Equal("setting", PaydayResolver.Resolve(31, [I("salary", "active", "2027-11-15", 30_000m)], D("2027-11-10")).Source);
    }

    [Fact]
    public void Payday_falls_back_from_salary_to_allowance_to_rolling_30_days()
    {
        var allowance = I("transfer_in", "active", "2027-01-03", 4_000m, "Harçlık");
        Assert.Equal((D("2027-01-15"), "salary"),
            P2(PaydayResolver.Resolve(null, [I("salary", "active", "2027-01-15", 30_000m), allowance], D("2027-01-10"))));

        // Maaş kalemi yok ya da overdue (güvenilmez) → harçlık günü
        var p = PaydayResolver.Resolve(null, [allowance, I("transfer_in", "active", "2027-01-20", 500m)], D("2027-01-10"));
        Assert.Equal((D("2027-02-03"), "transfer_in"), P2(p));
        Assert.Contains("Harçlık kaleminden, her ayın 3. günü", p.Text);
        Assert.Equal(D("2027-02-03"), PaydayResolver.Resolve(null, [I("salary", "overdue", "2027-01-05", 30_000m), allowance], D("2027-01-10")).Until);

        // D18: düzenli gelir yoksa bugünden itibaren 30 gün (bugün dahil, bitiş hariç).
        var none = PaydayResolver.Resolve(null, [], D("2027-01-10"));
        Assert.Equal((D("2027-02-09"), "rolling_30"), P2(none));
        Assert.Contains("Düzenli gelir bulunamadı; önümüzdeki 30 gün (08.02.2027 dahil)", none.Text);
    }

    /// <summary>
    /// D18: ufuk ay sonu değil 30 gün olduğu için limit ay dönümünde sıçramaz. Yılın her günü: aylık ödemeler (kira 5'inde, fatura
    /// 15'inde, SGK 26'sında) ödendikleri gün nakitten düşer, ödenmemişleri 30 günlük pencerede ayrılır. Gün değişince limit yalnız
    /// pencereye yeni giren ödeme kadar (/ 30) değişir; ayın 29'u ile ertesi ayın 1'i arasında ödeme yoksa limit aynı.
    /// </summary>
    [Fact]
    public void Daily_limit_without_income_does_not_jump_at_month_turn()
    {
        (int Day, decimal Amount)[] monthly = [(5, 22_000m), (15, 1_500m), (26, 9_000m)];
        IEnumerable<(DateOnly Date, decimal Amount)> Payments(DateOnly from, DateOnly to)
        {
            for (var m = -1; m <= 14; m++)
                foreach (var (day, amount) in monthly)
                {
                    var d = CardRecommender.AddMonths(D("2027-01-01"), m, day);
                    if (d >= from && d <= to) yield return (d, amount);
                }
        }
        var start = D("2026-12-01");
        SafeToSpend On(DateOnly today)
        {
            var payday = PaydayResolver.Resolve(null, [], today);
            var cash = 600_000m - Payments(start, today.AddDays(-1)).Sum(x => x.Amount);
            var reserved = Payments(today, payday.Until.AddDays(-1)).Sum(x => x.Amount);
            return SafeToSpendCalculator.Compute(today, payday, cash, reserved, 1_000m, 0m);
        }

        for (var d = start; d < D("2028-01-01"); d = d.AddDays(1))
        {
            var (a, b) = (On(d), On(d.AddDays(1)));
            Assert.Equal(30, a.Days);
            var entering = Payments(d.AddDays(30), d.AddDays(30)).Sum(x => x.Amount);
            Assert.True(Math.Abs(b.DailyLimit - a.DailyLimit) <= entering / 30 + 0.02m, $"{d:dd.MM.yyyy} → {b.DailyLimit - a.DailyLimit}");
        }

        // 29 Aralık: 5 Ocak kirası ve 26 Ocak SGK ayrılır (ay sonu ufkuyla 3 gün kalıyor, ikisi de görünmüyordu).
        var dec29 = On(D("2026-12-29"));
        Assert.Equal((D("2027-01-28"), 30, 32_500m), (dec29.Until, dec29.Days, dec29.Reserved));
        Assert.Equal(dec29.DailyLimit, On(D("2027-01-01")).DailyLimit);
    }

    private static (DateOnly, string) P2(Payday p) => (p.Until, p.Source);

    // ------------------------------------------------------------ günlük limit

    [Fact]
    public void Safe_to_spend_divides_free_cash_by_days_until_payday()
    {
        var payday = new Payday(D("2027-01-15"), "salary", "Maaş günü: maaş kaleminden (15.01.2027).");
        // (10.000 − 3.000 − 1.000) / 5 gün = 1.200; bugün 200 harcandı → kalan 1.000
        var s = SafeToSpendCalculator.Compute(D("2027-01-10"), payday, 10_000m, 3_000m, 1_000m, 200m);
        Assert.Equal((5, 1_200m, 1_000m, 0m), (s.Days, s.DailyLimit, s.RemainingToday, s.Deficit));

        var gap = SafeToSpendCalculator.Compute(D("2027-01-10"), payday, 1_000m, 3_000m, 1_000m, 0m);
        Assert.Equal((0m, 3_000m), (gap.DailyLimit, gap.Deficit));
        Assert.Contains("Bütçe açığı 3.000,00 TL (güvenlik payı dahil): ayrılan ödemeler gün başı nakdi aşıyor.", gap.Explanation);

        // Ödemelere para yetiyor, yalnız tampon eksik: açık var ama "nakdi aşıyor" denmez; sayılar aynı formülden.
        var buffer = SafeToSpendCalculator.Compute(D("2027-01-10"), payday, 3_500m, 3_000m, 1_000m, 0m);
        Assert.Equal((0m, 0m, 500m), (buffer.DailyLimit, buffer.RemainingToday, buffer.Deficit));
        Assert.Contains("Ayrılan ödemeler gün başı nakitle karşılanıyor, ama güvenlik payından 500,00 TL eksik kalıyor.", buffer.Explanation);
        Assert.DoesNotContain("aşıyor", buffer.Explanation);

        // Ayrılan tam nakit kadarsa ödemeler karşılanıyor sayılır.
        var equal = SafeToSpendCalculator.Compute(D("2027-01-10"), payday, 3_000m, 3_000m, 1_000m, 0m);
        Assert.Equal(1_000m, equal.Deficit);
        Assert.Contains("güvenlik payından 1.000,00 TL eksik", equal.Explanation);
    }
}
