using FinCopilot.Application.Sync;
using FinCopilot.Domain.Consents;

namespace FinCopilot.UnitTests.Sync;

public class CardPeriodsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Credit_card_periods_never_include_installment_periods()
    {
        Assert.Equal([0, 99, -1, -2, -3], CardPeriods.For("K", 3));
        Assert.Equal([0, 99, -1], CardPeriods.For("K", 0)); // en az bir geçmiş dönem
        Assert.Equal(14, CardPeriods.For("K", 50).Count);   // en fazla 12 geçmiş
        Assert.DoesNotContain(CardPeriods.For("K", 12), d => d is >= 1 and <= 18);
        Assert.Equal([0, -1], CardPeriods.For("B", 12));
    }

    [Fact]
    public void Plan_depends_on_sync_kind_and_gap()
    {
        Assert.Equal(new CardPlan(12, false), CardPeriods.PlanFor(SyncKind.Backfill, Now, null));
        Assert.Equal(new CardPlan(12, false), CardPeriods.PlanFor(SyncKind.UserRefresh, Now, null));
        Assert.Equal(new CardPlan(2, false), CardPeriods.PlanFor(SyncKind.UserRefresh, Now, Now.AddDays(-30)));
        Assert.Equal(new CardPlan(2, false), CardPeriods.PlanFor(SyncKind.UserRefresh, Now, Now.AddHours(-1)));
        Assert.Equal(new CardPlan(12, false), CardPeriods.PlanFor(SyncKind.UserRefresh, Now, Now.AddDays(-400)));
        Assert.Equal(new CardPlan(1, true), CardPeriods.PlanFor(SyncKind.Scheduled, Now, null));
    }

    [Theory]
    [InlineData(null, "2026-12-10", true)]          // hiç çekilmemiş
    [InlineData("2026-11-10", "2026-12-10", true)]  // yeni kesim
    [InlineData("2026-12-10", "2026-12-10", false)] // bu kesim çekildi
    [InlineData("2026-12-10", null, false)]         // henüz ekstre yok
    public void Last_closed_period_is_fetched_only_for_a_newer_cut(string? fetched, string? expected, bool fetch)
    {
        DateOnly? D(string? s) => s is null ? null : DateOnly.Parse(s);
        Assert.Equal(fetch, CardPeriods.ShouldFetchLastClosed(D(fetched), D(expected)));
    }
}
