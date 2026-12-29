using FinCopilot.Application.Recurring;
using FinCopilot.Domain.Rules;

namespace FinCopilot.UnitTests.Rules;

/// <summary>Düzenli kalem takvimi (W7): 30 = takvim ayı, 90 = 3 takvim ayı, 365 = takvim yılı; ay günü korunur, kayma yok.</summary>
public class RecurringScheduleTests
{
    private static DateOnly D(int y, int m, int d) => new(y, m, d);

    [Theory]
    [InlineData(30, 31)]
    [InlineData(30, 15)]
    [InlineData(90, 31)]
    [InlineData(365, 29)]
    public void Twelve_advances_keep_the_day_of_month(int period, int day)
    {
        var start = period == 365 ? D(2028, 2, 29) : D(2027, 1, day);
        var next = start;
        // Kalemin kendi tarih ilerletmesi (adım adım) ile tahminin tarihleri (başlangıçtan) aynı.
        var occurrences = RecurringSchedule.Between(start, period, day, start, start.AddYears(40)).Take(13).ToList();
        for (var k = 1; k <= 12; k++)
        {
            next = RecurringItemWriter.RollForward(next, period, day, next.AddDays(1));
            Assert.Equal(occurrences[k], next);
            Assert.Equal(Math.Min(day, DateTime.DaysInMonth(next.Year, next.Month)), next.Day);
        }
    }

    [Fact]
    public void Thirty_first_falls_to_month_end_and_returns()
    {
        var days = RecurringSchedule.Between(D(2027, 1, 31), 30, 31, D(2027, 1, 1), D(2027, 5, 31)).ToList();
        Assert.Equal([D(2027, 1, 31), D(2027, 2, 28), D(2027, 3, 31), D(2027, 4, 30), D(2027, 5, 31)], days);
        // Saklanan tarih kısa aydaysa (30 Nisan) ay günü 31 olduğu için Mayıs 31.
        Assert.Equal(D(2027, 5, 31), RecurringSchedule.RollForward(D(2027, 4, 30), 30, 31, D(2027, 5, 1)));
    }

    [Fact]
    public void Quarterly_and_yearly_are_calendar_based_weekly_adds_days()
    {
        Assert.Equal(D(2027, 4, 15), RecurringSchedule.RollForward(D(2027, 1, 15), 90, 15, D(2027, 1, 16)));
        Assert.Equal(D(2028, 1, 15), RecurringSchedule.RollForward(D(2027, 1, 15), 365, 15, D(2027, 1, 16)));
        Assert.Equal(D(2029, 2, 28), RecurringSchedule.Advance(D(2028, 2, 29), 365, 1, 29));
        Assert.Equal(D(2032, 2, 29), RecurringSchedule.Advance(D(2028, 2, 29), 365, 4, 29));
        Assert.Equal(D(2027, 1, 15), RecurringSchedule.RollForward(D(2027, 1, 1), 7, null, D(2027, 1, 14)));
        Assert.Equal(D(2027, 1, 2), RecurringSchedule.NextAfter(D(2026, 12, 2), 30, 2, D(2027, 1, 1)));
    }
}
