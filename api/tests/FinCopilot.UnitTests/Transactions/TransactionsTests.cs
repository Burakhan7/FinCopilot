using FinCopilot.Application.Common;
using FinCopilot.Application.Recurring;
using FinCopilot.Application.Transactions;

namespace FinCopilot.UnitTests.Transactions;

public class TransactionsTests
{
    [Fact]
    public void Cursor_round_trips_and_rejects_garbage()
    {
        var at = new DateTimeOffset(2026, 12, 22, 10, 30, 15, TimeSpan.FromHours(3)).AddTicks(1234);
        var id = Guid.NewGuid();
        var c = TransactionCursor.Decode(TransactionCursor.Encode(at, "card", id));
        Assert.Equal((at, "card", id), (c.At, c.Kind, c.Id));
        Assert.DoesNotContain('+', TransactionCursor.Encode(at, "account", id));
        foreach (var bad in new[] { "bozuk!", "", "YWJj", TransactionCursor.Encode(at, "card", id)[..10] })
            Assert.Equal(400, Assert.Throws<AppProblemException>(() => TransactionCursor.Decode(bad)).StatusCode);
    }

    [Theory]
    [InlineData("2026-12-01", "2026-12-22", "2026-11-01", "2026-11-22")] // ay başından: önceki ayın aynı günleri
    [InlineData("2026-03-01", "2026-03-31", "2026-02-01", "2026-02-28")] // ay sonu kırpılır
    [InlineData("2026-12-10", "2026-12-16", "2026-12-03", "2026-12-09")] // diğer: eşit uzunlukta önceki aralık
    public void Previous_period(string from, string to, string prevFrom, string prevTo)
    {
        Assert.Equal((DateOnly.Parse(prevFrom), DateOnly.Parse(prevTo)),
            GetSpendingBreakdownHandler.PreviousPeriod(DateOnly.Parse(from), DateOnly.Parse(to)));
    }

    [Fact]
    public void Manual_items_next_date_rolls_forward_keeping_the_day_of_month()
    {
        var today = new DateOnly(2026, 12, 22);
        Assert.Equal(new DateOnly(2027, 1, 5), RecurringItemWriter.RollForward(new DateOnly(2026, 10, 5), 30, 5, today));
        Assert.Equal(new DateOnly(2027, 2, 28), RecurringItemWriter.RollForward(new DateOnly(2026, 12, 31), 30, 31, new DateOnly(2027, 2, 1)));
        Assert.Equal(new DateOnly(2026, 12, 24), RecurringItemWriter.RollForward(new DateOnly(2026, 12, 10), 7, null, today));
        Assert.Equal(new DateOnly(2026, 12, 25), RecurringItemWriter.RollForward(new DateOnly(2026, 12, 25), 30, 25, today)); // gelecekte: değişmez
    }
}
