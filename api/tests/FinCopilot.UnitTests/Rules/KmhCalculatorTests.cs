using System.Globalization;
using FinCopilot.Domain.Rules;

namespace FinCopilot.UnitTests.Rules;

/// <summary>KMH faiz tahmini ve kurtarma önerisi (İP5-4); beklenen değerler elle hesaplandı (aylık %4,25, BSMV %15, KKDF %15).</summary>
public class KmhCalculatorTests
{
    private static readonly FinancialParameters P = CardCycleCalculatorTests.P;
    private static DateOnly D(string iso) => DateOnly.Parse(iso, CultureInfo.InvariantCulture);
    private static DateTimeOffset At(string iso, int hour) => KmhCalculator.StartOf(D(iso)).AddHours(hour);
    private static BalanceMove M(string day, int hour, decimal signed, bool accrual = false) => new(Guid.NewGuid(), At(day, hour), signed, accrual);

    /// <summary>Bakiye görüntüsü 31.01 sonunda; hareketlerden geriye.</summary>
    private static SortedDictionary<DateOnly, decimal> Eod(decimal anchor, params BalanceMove[] moves) =>
        KmhCalculator.EndOfDay(anchor, At("2027-01-31", 23), moves, D("2027-01-01"), D("2027-01-31"));

    [Fact]
    public void Single_negative_day()
    {
        // 1.000 → 10.01'de −4.000 (−3.000), 11.01'de +4.000 (1.000)
        var eod = Eod(1_000m, M("2027-01-10", 12, -4_000m), M("2027-01-11", 9, 4_000m));
        var e = KmhCalculator.Estimate(eod, D("2027-01-01"), D("2027-01-31"), P);

        // 3.000 × 0,0425 / 30 = 4,25; vergi 0,64 + 0,64
        Assert.Equal((1, 3_000m, 4.25m, 1.28m, 5.53m), (e.NegativeDays, e.AverageNegative, e.Interest, e.Taxes, e.Total));
    }

    [Fact]
    public void Negative_for_the_whole_month()
    {
        var eod = KmhCalculator.EndOfDay(-10_000m, At("2027-01-31", 23), [], D("2027-01-01"), D("2027-01-30"));
        var e = KmhCalculator.Estimate(eod, D("2027-01-01"), D("2027-01-30"), P);

        // 30 × 10.000 × 0,0425 / 30 = 425,00; vergi 63,75 × 2
        Assert.Equal((30, 425.00m, 127.50m, 552.50m), (e.NegativeDays, e.Interest, e.Taxes, e.Total));
    }

    [Fact]
    public void Negative_during_the_day_but_closed_by_day_end_has_no_interest()
    {
        var eod = Eod(1_000m, M("2027-01-10", 10, -5_000m), M("2027-01-10", 18, 5_000m));

        Assert.Equal(0, KmhCalculator.Estimate(eod, D("2027-01-01"), D("2027-01-31"), P).NegativeDays);
    }

    [Fact]
    public void Partial_closing_reduces_the_following_days()
    {
        // 29.01 −10.000, 30.01 +4.000 → −6.000, 31.01 −6.000 (görüntü)
        var eod = KmhCalculator.EndOfDay(-6_000m, At("2027-01-31", 23), [M("2027-01-29", 12, -10_000m), M("2027-01-30", 12, 4_000m)],
            D("2027-01-28"), D("2027-01-31"));
        var e = KmhCalculator.Estimate(eod, D("2027-01-28"), D("2027-01-31"), P);

        // 10.000 + 6.000 + 6.000 = 22.000 × 0,0425 / 30 = 31,17; vergi 4,68 × 2
        Assert.Equal((3, 31.17m, 9.36m, 40.53m), (e.NegativeDays, e.Interest, e.Taxes, e.Total));
        Assert.Equal(0m, eod[D("2027-01-28")]);
    }

    [Fact]
    public void Bank_accrual_row_is_booked_after_the_day_close()
    {
        var accrual = M("2027-01-31", 23, -100m, accrual: true);
        var eod = KmhCalculator.EndOfDay(-1_100m, At("2027-02-01", 9), [accrual], D("2027-01-30"), D("2027-02-01"));

        Assert.Equal((-1_000m, -1_000m, -1_100m), (eod[D("2027-01-30")], eod[D("2027-01-31")], eod[D("2027-02-01")]));
    }

    [Fact]
    public void Checkpoint_mismatch_is_reported()
    {
        var moves = new[] { M("2027-01-20", 12, -500m) };
        var checks = KmhCalculator.Check(-200m, At("2027-01-31", 23), moves,
            [new BalanceCheckpoint(At("2027-01-15", 12), 300m), new BalanceCheckpoint(At("2027-01-25", 12), -195m)]);

        Assert.Equal([0m, 5m], checks.Select(c => c.Difference));
        // Dönem yaklaşık işaretlenir: uyuşmazlık günü dönemdeyse (handler); hesap burada
        Assert.True(Math.Abs(checks[1].Difference) > KmhCalculator.CheckpointTolerance);
    }

    [Fact]
    public void Interest_for_an_amount_and_days()
    {
        // 6.000 × 0,0425 × 3 / 30 = 25,50; vergi 3,83 × 2 = 7,66
        Assert.Equal(33.16m, KmhCalculator.InterestFor(6_000m, 3, P));
        Assert.Equal(0m, KmhCalculator.InterestFor(6_000m, 0, P));
    }

    [Fact]
    public void Formula_note_mentions_the_simplification()
    {
        var note = KmhCalculator.FormulaNote(P);
        Assert.Contains("/ 30", note);
        Assert.Contains("BSMV", note);
        Assert.Contains("365", note);
    }
}

public class KmhRescuePlannerTests
{
    private static readonly FinancialParameters P = CardCycleCalculatorTests.P;
    private static DateOnly D(string iso) => DateOnly.Parse(iso, CultureInfo.InvariantCulture);
    private static readonly DateOnly Today = D("2027-01-10");

    private static SourceAccount Src(string name, decimal balance, string bank = "9001", decimal obligations = 0, decimal kmh = 0) =>
        new(Guid.NewGuid(), name, "Banka " + bank, bank, balance, kmh, obligations, []);

    private static KmhRescueInput Input(decimal debt, DateOnly? income, params SourceAccount[] sources) =>
        new(debt, "9001", "Banka 9001", "Artı Hesap", Today, income, income is null ? 0 : 30_000m, income is null ? null : "Maaş",
            1_000m, 0, sources, 10m);

    [Fact]
    public void Source_account_closes_kmh_fully_and_gain_is_interest_until_salary()
    {
        var r = KmhRescuePlanner.Plan(Input(6_000m, D("2027-01-13"), Src("Vadesiz", 20_000m)), P);

        Assert.Equal((KmhRescueKind.Transfer, 6_000m, 3, 33.16m), (r.Kind, r.Transfer, r.Days, r.Gain));
        Assert.Contains("tamamen", r.Explanation);
        Assert.Contains("Maaş 13.01.2027", r.Explanation);
        Assert.False(Assert.Single(r.Steps).Transfer);
    }

    [Fact]
    public void Partial_closing_when_surplus_is_short()
    {
        // 4.000 − 1.000 tampon = 3.000; 3.000 × 0,0425 × 3/30 = 12,75 + 1,91 × 2 = 16,57
        var r = KmhRescuePlanner.Plan(Input(6_000m, D("2027-01-13"), Src("Vadesiz", 4_000m)), P);

        Assert.Equal((3_000m, 16.57m), (r.Transfer, r.Gain));
        Assert.Contains("Kalan 3.000,00 TL", r.Explanation);
    }

    [Fact]
    public void Without_source_informs_about_the_salary_date()
    {
        var r = KmhRescuePlanner.Plan(Input(6_000m, D("2027-01-25"), Src("Boş", 800m)), P);

        // 15 gün: 6.000 × 0,0425 × 15/30 = 127,50 + 19,13 × 2 = 165,76
        Assert.Equal((KmhRescueKind.WaitIncome, 0m, 165.76m), (r.Kind, r.Transfer, r.InterestIfNothing));
        Assert.Contains("Maaş 25.01.2027 tarihinde bu hesaba gelir", r.Explanation);
    }

    [Fact]
    public void Small_gain_is_hidden()
    {
        // 200 TL, 3 gün: 0,85 + 0,13 × 2 = 1,11 < 10
        var r = KmhRescuePlanner.Plan(Input(200m, D("2027-01-13"), Src("Vadesiz", 20_000m)), P);

        Assert.Equal(KmhRescueKind.Hidden, r.Kind);
    }

    [Fact]
    public void No_income_assumes_thirty_days()
    {
        var r = KmhRescuePlanner.Plan(Input(6_000m, null, Src("Vadesiz", 20_000m)), P);

        Assert.True(r.HorizonAssumed);
        Assert.Equal((D("2027-02-09"), 30), (r.Horizon, r.Days));
        Assert.Contains("gelir bulunamadı, 30 gün varsayıldı", r.Explanation);
    }

    [Fact]
    public void Other_bank_needs_fast_and_kmh_account_is_never_a_source()
    {
        var r = KmhRescuePlanner.Plan(Input(6_000m, D("2027-01-13"), Src("Diğer KMH", -500m, kmh: 500m), Src("Başka", 20_000m, bank: "9002")), P);

        var step = Assert.Single(r.Steps);
        Assert.Equal(("Başka", true), (step.AccountName, step.Transfer));
        Assert.Contains("FAST", step.Text);
    }

    [Fact]
    public void Obligations_until_the_horizon_reduce_the_surplus()
    {
        // 10.000 − 8.000 yükümlülük − 1.000 tampon = 1.000
        var r = KmhRescuePlanner.Plan(Input(6_000m, null, Src("Vadesiz", 10_000m, obligations: 8_000m)), P);

        Assert.Equal(1_000m, r.Transfer);
    }
}
