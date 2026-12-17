using System.Globalization;
using FinCopilot.Application.Rules;
using FinCopilot.Domain.Rules;
using static FinCopilot.Domain.Rules.FinancialParameterKeys;

namespace FinCopilot.UnitTests.Rules;

/// <summary>Beklenen değerler elle hesaplandı (yorumlarda).</summary>
public class CardCycleCalculatorTests
{
    internal static readonly FinancialParameters P = FinancialParameterProvider.Resolve(
        new Dictionary<string, decimal>
        {
            [CardInterestTier1] = 0.0325m, [CardInterestTier2] = 0.0375m, [CardInterestTier3] = 0.0425m,
            [CardInterestTier1Limit] = 30_000m, [CardInterestTier2Limit] = 180_000m,
            [CardLateTier1] = 0.0355m, [CardLateTier2] = 0.0405m, [CardLateTier3] = 0.0455m,
            [KmhRate] = 0.0425m, [KmhLateRate] = 0.0455m,
            [MinPaymentRateLow] = 0.20m, [MinPaymentRateHigh] = 0.40m, [MinPaymentLimitThreshold] = 100_000m,
            [KmhBsmv] = 0.15m, [KmhKkdf] = 0.15m, [CardBsmv] = 0.15m, [CardKkdf] = 0.15m,
        }.Select(kv => new FinancialParameter { Key = kv.Key, Value = kv.Value, EffectiveFrom = new DateOnly(2026, 10, 1), Source = "test" }),
        new DateOnly(2026, 12, 1));

    private static DateOnly D(string iso) => DateOnly.Parse(iso, CultureInfo.InvariantCulture);
    private static decimal M(string s) => decimal.Parse(s, CultureInfo.InvariantCulture);

    [Fact]
    public void Calculates_cycle_limit_and_interest_before_due()
    {
        var s = new StatementInfo(D("2026-11-05"), D("2026-11-15"), 24_000m, 4_800m, 80_000m, 30_000m);

        var c = CardCycleCalculator.Calculate(s, P, today: D("2026-11-10"));

        Assert.Equal((D("2026-12-05"), D("2026-12-15")), (c.NextStatementDate, c.NextDueDate));
        Assert.Equal((D("2026-11-15"), 5), (c.UpcomingDueDate, c.DaysUntilDue));
        Assert.Equal((4_800m, "statement", 50_000m), (c.MinPayment, c.MinPaymentSource, c.AvailableLimit));
        // Kalan 19.200 × %3,25 × 30/30 = 624,00; BSMV 93,60 + KKDF 93,60 = 187,20; toplam 811,20
        var i = c.InterestIfMinPaid;
        Assert.Equal((19_200m, 0.0325m, 30, 624.00m, 187.20m, 811.20m), (i.CarriedAmount, i.MonthlyRate, i.Days, i.Interest, i.Taxes, i.Total));
        Assert.Contains("19.200,00 TL", i.Explanation);
        Assert.Contains("%3,25", i.Explanation);
    }

    [Fact]
    public void After_due_date_the_next_due_is_upcoming()
    {
        var s = new StatementInfo(D("2026-11-05"), D("2026-11-15"), 24_000m, 4_800m, 80_000m, 30_000m);

        var c = CardCycleCalculator.Calculate(s, P, today: D("2026-11-16"));

        Assert.Equal((D("2026-12-15"), 29), (c.UpcomingDueDate, c.DaysUntilDue));
        Assert.Equal(0, CardCycleCalculator.Calculate(s, P, today: D("2026-11-15")).DaysUntilDue); // son gün bugün
    }

    [Theory]
    [InlineData("2027-01-31", "2027-02-10", "2027-02-28", "2027-03-10", 28)] // kısa ay: son güne kırp
    [InlineData("2028-01-31", "2028-02-10", "2028-02-29", "2028-03-10", 29)] // artık yıl
    [InlineData("2026-10-05", "2026-10-15", "2026-11-05", "2026-11-15", 31)]
    [InlineData("2026-12-20", "2027-01-02", "2027-01-20", "2027-02-02", 31)] // yıl geçişi, 13 gün arayla son ödeme
    public void Next_statement_and_due_dates(string statement, string due, string nextStatement, string nextDue, int days)
    {
        var c = CardCycleCalculator.Calculate(new StatementInfo(D(statement), D(due), 1_000m, 200m, 10_000m, 1_000m), P, D(statement));

        Assert.Equal((D(nextStatement), D(nextDue), days), (c.NextStatementDate, c.NextDueDate, c.InterestIfMinPaid.Days));
    }

    [Theory]
    [InlineData("100000", "2000.00")]    // limit = eşik → %20
    [InlineData("100000.01", "4000.00")] // eşik üstü → %40
    [InlineData(null, "4000.00")]        // limit bilinmiyor → yüksek oran (temkinli)
    public void Min_payment_is_calculated_when_statement_has_none(string? limit, string expected)
    {
        var s = new StatementInfo(D("2026-11-05"), D("2026-11-15"), 10_000m, 0m, limit is null ? null : M(limit), null);

        var (amount, source) = CardCycleCalculator.MinPayment(s, P);

        Assert.Equal((M(expected), "calculated"), (amount, source));
    }

    [Theory]
    [InlineData("29999.99", "0.0325")]
    [InlineData("30000", "0.0375")]
    [InlineData("180000", "0.0375")]
    [InlineData("180000.01", "0.0425")]
    public void Interest_rate_follows_period_debt_tier(string debt, string rate)
    {
        var i = CardCycleCalculator.InterestIfMinPaid(M(debt), 0m, D("2026-11-05"), D("2026-12-05"), P);

        Assert.Equal(M(rate), i.MonthlyRate);
        Assert.Equal(Math.Round(M(debt) * M(rate), 2, MidpointRounding.AwayFromZero), i.Interest);
    }

    [Fact]
    public void Interest_scales_with_days_and_rounds_each_tax()
    {
        // 10.000 × %3,25 × 31/30 = 335,8333 → 335,83; vergi 335,83 × %15 = 50,3745 → 50,37 (iki kez) = 100,74
        var i = CardCycleCalculator.InterestIfMinPaid(12_000m, 2_000m, D("2026-10-05"), D("2026-11-05"), P);

        Assert.Equal((335.83m, 100.74m, 436.57m), (i.Interest, i.Taxes, i.Total));
    }

    [Theory]
    [InlineData("0", "0")]       // borç yok
    [InlineData("1500", "1500")] // asgari borcun tamamı
    public void No_interest_when_nothing_is_carried(string debt, string min)
    {
        var c = CardCycleCalculator.Calculate(new StatementInfo(D("2026-11-05"), D("2026-11-15"), M(debt), M(min), 50_000m, 0m), P, D("2026-11-06"));

        Assert.Equal((0m, 0m, 0m), (c.InterestIfMinPaid.CarriedAmount, c.InterestIfMinPaid.Total, c.InterestIfMinPaid.Taxes));
        Assert.Equal("statement", c.MinPaymentSource);
    }

    // ---------------------------------------------------------------- İP4-3d-6: banka değeri önce

    [Fact]
    public void Uses_bank_dates_and_remaining_amounts_without_calculating()
    {
        // Banka kesimi hafta sonundan öne çekmiş: hesap 05.12 / 15.12 derdi, banka 04.12 / 14.12 diyor.
        var s = new StatementInfo(D("2026-11-05"), D("2026-11-15"), 24_000m, 4_800m, 80_000m, 30_000m,
            BankNextStatementDate: D("2026-12-04"), BankNextDueDate: D("2026-12-14"), RemainingDebt: 24_000m, RemainingMinPayment: 4_800m);

        var c = CardCycleCalculator.Calculate(s, P, today: D("2026-11-10"));

        Assert.Equal((D("2026-12-04"), D("2026-12-14"), "bank"), (c.NextStatementDate, c.NextDueDate, c.NextDatesSource));
        Assert.Equal((4_800m, "statement", 4_800m, "bank"), (c.MinPayment, c.MinPaymentSource, c.RemainingMinPayment, c.RemainingMinPaymentSource));
        Assert.Equal(29, c.InterestIfMinPaid.Days); // faiz günü banka kesimine göre
        Assert.DoesNotContain("hesaplandı", c.Explanation);
        Assert.StartsWith("Sonraki kesim ve son ödeme tarihi bankadan.", c.Explanation);
    }

    [Fact]
    public void Calculates_when_bank_values_are_missing()
    {
        var c = CardCycleCalculator.Calculate(
            new StatementInfo(D("2026-11-05"), D("2026-11-15"), 24_000m, 4_800m, 80_000m, 30_000m), P, today: D("2026-11-10"));

        Assert.Equal((D("2026-12-05"), D("2026-12-15"), "calculated"), (c.NextStatementDate, c.NextDueDate, c.NextDatesSource));
        Assert.Equal((24_000m, 4_800m, "calculated"), (c.RemainingDebt, c.RemainingMinPayment, c.RemainingMinPaymentSource));
        Assert.Contains("tarihi hesaplandı", c.Explanation);
        Assert.False(c.BankDatesInconsistent); // banka hiç vermedi: tutarsızlık değil
        Assert.Contains("kalan ekstre borcu hesaplandı", c.Explanation, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("2026-11-01", "2026-12-14")] // sonraki kesim son kesimden önce: tutarsız
    [InlineData("2026-12-04", "2026-12-01")] // son ödeme kesimden önce
    public void Ignores_inconsistent_bank_dates(string next, string due)
    {
        var c = CardCycleCalculator.Calculate(new StatementInfo(D("2026-11-05"), D("2026-11-15"), 24_000m, 4_800m, 80_000m, 30_000m,
            BankNextStatementDate: D(next), BankNextDueDate: D(due)), P, today: D("2026-11-10"));

        Assert.Equal((D("2026-12-05"), D("2026-12-15"), "calculated"), (c.NextStatementDate, c.NextDueDate, c.NextDatesSource));
        Assert.True(c.BankDatesInconsistent);
        Assert.StartsWith("Sonraki kesim ve son ödeme tarihi bankanın değeri tutarsızdı, hesaplandı.", c.Explanation);
    }

    [Fact]
    public void Partial_payment_lowers_remaining_minimum_and_interest()
    {
        // 24.000 borç, 4.800 asgari; 4.000 ödenmiş → kalan 20.000, kalan asgari 800, taşınan 19.200.
        var s = new StatementInfo(D("2026-11-05"), D("2026-11-15"), 24_000m, 4_800m, 80_000m, 30_000m, RemainingDebt: 20_000m);

        var c = CardCycleCalculator.Calculate(s, P, today: D("2026-11-10"));

        Assert.Equal((20_000m, 800m, "calculated"), (c.RemainingDebt, c.RemainingMinPayment, c.RemainingMinPaymentSource));
        Assert.Equal(19_200m, c.InterestIfMinPaid.CarriedAmount);
        Assert.Equal(0.0325m, c.InterestIfMinPaid.MonthlyRate); // kademe dönem borcuna göre (24.000 → 1. kademe)
        Assert.Contains("kalan ekstre borcu bankadan, kalan asgari ödeme hesaplandı", c.Explanation, StringComparison.OrdinalIgnoreCase);

        // Banka kalan asgariyi verdiyse o kullanılır; asgari ödendiyse 0.
        var paidMin = CardCycleCalculator.Calculate(s with { RemainingDebt = 19_000m, RemainingMinPayment = 0m }, P, D("2026-11-10"));
        Assert.Equal((0m, "bank", 19_000m), (paidMin.RemainingMinPayment, paidMin.RemainingMinPaymentSource, paidMin.InterestIfMinPaid.CarriedAmount));
    }

    [Fact]
    public void Fully_paid_statement_points_to_next_due_without_interest()
    {
        var s = new StatementInfo(D("2026-11-05"), D("2026-11-15"), 24_000m, 4_800m, 80_000m, 30_000m,
            BankNextStatementDate: D("2026-12-05"), BankNextDueDate: D("2026-12-15"), RemainingDebt: 0m, RemainingMinPayment: 0m);

        var c = CardCycleCalculator.Calculate(s, P, today: D("2026-11-10"));

        Assert.Equal((D("2026-12-15"), 35), (c.UpcomingDueDate, c.DaysUntilDue));
        Assert.Equal((0m, 0m), (c.RemainingMinPayment, c.InterestIfMinPaid.Total));
    }

    [Fact]
    public void Available_limit_needs_both_limit_and_usage()
    {
        var c = CardCycleCalculator.Calculate(new StatementInfo(D("2026-11-05"), D("2026-11-15"), 1_000m, 200m, 10_000m, null), P, D("2026-11-06"));

        Assert.Null(c.AvailableLimit);
    }
}
