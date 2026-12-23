using FinCopilot.Application.Obligations;

namespace FinCopilot.UnitTests.Rules;

public class InstallmentCalendarTests
{
    [Fact]
    public void Card_cut_on_the_31st_has_a_february_period_and_returns_to_the_31st()
    {
        var next = new DateOnly(2027, 1, 31);
        Assert.Equal(
            [new DateOnly(2027, 1, 31), new DateOnly(2027, 2, 28), new DateOnly(2027, 3, 31), new DateOnly(2027, 4, 30)],
            Enumerable.Range(0, 4).Select(k => GetInstallmentScheduleHandler.PeriodStatement(next, k)));
        Assert.Equal(new DateOnly(2028, 2, 29), GetInstallmentScheduleHandler.PeriodStatement(new DateOnly(2028, 1, 31), 1));
    }
}
