using FinCopilot.Application.Analytics;
using FinCopilot.Application.Common;
using FinCopilot.Domain.BankData;

namespace FinCopilot.UnitTests.Analytics;

public class FinanceMathTests
{
    private static CardStatement Statement(decimal debt, decimal? limit = null, decimal? used = null) => new()
    {
        CardId = Guid.NewGuid(),
        StatementDate = new DateOnly(2026, 11, 25),
        DueDate = new DateOnly(2026, 12, 5),
        PeriodDebt = debt,
        MinPayment = debt * 0.3m,
        CreditLimit = limit,
        UsedLimit = used,
        Currency = "TRY",
    };

    [Fact]
    public void Card_debt_prefers_used_limit_which_includes_spending_after_the_statement()
    {
        Assert.Equal(9000m, FinanceMath.CardDebt(Statement(8000m, 20000m, 9000m)));
        Assert.Equal(8000m, FinanceMath.CardDebt(Statement(8000m)));
        Assert.Equal(0m, FinanceMath.CardDebt(Statement(-50m)));
    }

    [Fact]
    public void Available_limit_needs_both_limit_and_usage()
    {
        Assert.Equal(11000m, FinanceMath.AvailableCardLimit(Statement(0, 20000m, 9000m)));
        Assert.Equal(0m, FinanceMath.AvailableCardLimit(Statement(0, 20000m, 25000m)));
        Assert.Equal(0m, FinanceMath.AvailableCardLimit(Statement(0, 20000m)));
    }

    [Fact]
    public void Monthly_rate_uses_the_users_rate_first_and_is_null_when_unknown()
    {
        Assert.Equal(0.04m, FinanceMath.MonthlyRate(0.48m, 0.6m));
        Assert.Equal(0.05m, FinanceMath.MonthlyRate(null, 0.6m));
        Assert.Null(FinanceMath.MonthlyRate(null, null));
    }

    [Fact]
    public void Minimum_only_interest_is_on_the_unpaid_part_and_zero_without_a_rate()
    {
        Assert.Equal(200m, FinanceMath.MinimumOnlyInterest(10000m, 5000m, 0.04m));
        Assert.Equal(0m, FinanceMath.MinimumOnlyInterest(10000m, 5000m, null));
        Assert.Equal(0m, FinanceMath.MinimumOnlyInterest(100m, 150m, 0.04m));
    }

    [Fact]
    public void Suggested_pay_day_is_the_day_before_due_but_never_in_the_past()
    {
        var due = new DateOnly(2026, 12, 5);
        Assert.Equal(new DateOnly(2026, 12, 4), FinanceMath.SuggestedPayDay(due, new DateOnly(2026, 12, 1)));
        Assert.Equal(new DateOnly(2026, 12, 5), FinanceMath.SuggestedPayDay(due, new DateOnly(2026, 12, 5)));
        Assert.Equal(new DateOnly(2026, 12, 9), FinanceMath.SuggestedPayDay(due, new DateOnly(2026, 12, 9)));
    }

    [Fact]
    public void Local_calendar_uses_turkey_time_for_day_boundaries()
    {
        // 2026-12-03 22:30 UTC = 2026-12-04 01:30 TR
        Assert.Equal(new DateOnly(2026, 12, 4), LocalCalendar.DateOf(new DateTimeOffset(2026, 12, 3, 22, 30, 0, TimeSpan.Zero)));
        Assert.Equal(new DateTimeOffset(2026, 12, 3, 21, 0, 0, TimeSpan.Zero), LocalCalendar.StartOf(new DateOnly(2026, 12, 4)).ToUniversalTime());
        Assert.Equal(new DateOnly(2026, 2, 28), LocalCalendar.LastOfMonth(new DateOnly(2026, 2, 10)));
    }
}
