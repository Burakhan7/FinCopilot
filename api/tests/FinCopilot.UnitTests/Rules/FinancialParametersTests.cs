using System.Globalization;
using FinCopilot.Application.Rules;
using FinCopilot.Domain.Rules;
using static FinCopilot.Domain.Rules.FinancialParameterKeys;

namespace FinCopilot.UnitTests.Rules;

public class FinancialParametersTests
{
    private static readonly DateOnly Oct2026 = new(2026, 10, 1);

    private static decimal D(string s) => decimal.Parse(s, CultureInfo.InvariantCulture);

    /// <summary>Seed ile aynı değerler (2026-10-01).</summary>
    private static List<FinancialParameter> Seed()
    {
        var values = new Dictionary<string, decimal>
        {
            [CardInterestTier1] = 0.0325m, [CardInterestTier2] = 0.0375m, [CardInterestTier3] = 0.0425m,
            [CardInterestTier1Limit] = 30_000m, [CardInterestTier2Limit] = 180_000m,
            [CardLateTier1] = 0.0355m, [CardLateTier2] = 0.0405m, [CardLateTier3] = 0.0455m,
            [KmhRate] = 0.0425m, [KmhLateRate] = 0.0455m,
            [MinPaymentRateLow] = 0.20m, [MinPaymentRateHigh] = 0.40m, [MinPaymentLimitThreshold] = 100_000m,
            [KmhBsmv] = 0.15m, [KmhKkdf] = 0.15m, [CardBsmv] = 0.15m, [CardKkdf] = 0.15m,
        };
        return values.Select(kv => new FinancialParameter { Key = kv.Key, Value = kv.Value, EffectiveFrom = Oct2026, Source = "test" }).ToList();
    }

    [Theory]
    [InlineData("29999.99", "0.0325", "0.0355")]
    [InlineData("30000", "0.0375", "0.0405")]
    [InlineData("180000", "0.0375", "0.0405")]
    [InlineData("180000.01", "0.0425", "0.0455")]
    public void Card_rate_tiers_follow_statement_debt(string debt, string interest, string late)
    {
        var p = FinancialParameterProvider.Resolve(Seed(), Oct2026);

        Assert.Equal(D(interest), p.CardInterestRate(D(debt)));
        Assert.Equal(D(late), p.CardLateRate(D(debt)));
    }

    [Theory]
    [InlineData("100000", "0.20")]
    [InlineData("100000.01", "0.40")]
    public void Min_payment_rate_depends_on_card_limit(string limit, string rate)
    {
        var p = FinancialParameterProvider.Resolve(Seed(), Oct2026);

        Assert.Equal(D(rate), p.MinPaymentRate(D(limit)));
    }

    [Fact]
    public void Taxes_apply_to_interest()
    {
        var p = FinancialParameterProvider.Resolve(Seed(), Oct2026);

        Assert.Equal(1.30m, p.KmhTaxFactor);
        Assert.Equal(1.30m, p.CardTaxFactor);
        // K10: 10.000 TL, 15 gün KMH → 10.000 × 0,0425 × 15/30 × 1,30 = 276,25
        Assert.Equal(276.25m, 10_000m * p.KmhRate * 15 / 30 * p.KmhTaxFactor);
    }

    [Fact]
    public void Latest_effective_value_wins_on_and_after_its_date()
    {
        var rows = Seed();
        rows.Add(new FinancialParameter { Key = KmhRate, Value = 0.0400m, EffectiveFrom = new DateOnly(2027, 1, 1), Source = "test" });

        Assert.Equal(0.0425m, FinancialParameterProvider.Resolve(rows, new DateOnly(2026, 12, 31)).KmhRate);
        Assert.Equal(0.0400m, FinancialParameterProvider.Resolve(rows, new DateOnly(2027, 1, 1)).KmhRate);
        Assert.False(FinancialParameterProvider.Resolve(rows, new DateOnly(2027, 1, 1)).IsApproximate);
    }

    [Fact]
    public void Date_before_any_value_uses_earliest_and_is_approximate()
    {
        var p = FinancialParameterProvider.Resolve(Seed(), new DateOnly(2026, 9, 30));

        Assert.True(p.IsApproximate);
        Assert.Equal(0.0425m, p.KmhRate);
        Assert.False(FinancialParameterProvider.Resolve(Seed(), Oct2026).IsApproximate);
    }

    [Fact]
    public void Missing_key_is_an_error()
    {
        var rows = Seed().Where(r => r.Key != KmhKkdf);

        var ex = Assert.Throws<InvalidOperationException>(() => FinancialParameterProvider.Resolve(rows, Oct2026));
        Assert.Contains(KmhKkdf, ex.Message);
    }

    [Fact]
    public void User_rates_override_regulatory_maximums()
    {
        var p = FinancialParameterProvider.Resolve(Seed(), Oct2026).WithUserRates(kmhRate: 0.039m, cardInterestRate: 0.031m, lateInterestRate: null);

        Assert.Equal(0.039m, p.KmhRate);
        Assert.Equal(0.031m, p.CardInterestRate(10_000m));
        Assert.Equal(0.031m, p.CardInterestRate(500_000m));
        Assert.Equal(0.0455m, p.CardLateRate(500_000m)); // verilmeyen oran düzenleyici değerde kalır
        Assert.Equal(0.0455m, p.KmhLateRate);
    }
}
