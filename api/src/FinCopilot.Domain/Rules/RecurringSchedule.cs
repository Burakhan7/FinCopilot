namespace FinCopilot.Domain.Rules;

/// <summary>
/// Düzenli kalemin takvimi (tek kaynak; tahmin, yükümlülükler, maaş günü ve kalemin tarih ilerletmesi bunu kullanır):
/// 30 gün = 1 takvim ayı, 90 gün = 3 takvim ayı, 365 gün = 1 takvim yılı. Ay günü (<c>dayOfMonth</c>, yoksa başlangıç
/// tarihinin günü) korunur: 31 kısa ayda ayın son gününe düşer, sonraki ayda 31'e döner; tarihler başlangıçtan hesaplanır,
/// adım adım kaymaz. Diğer periyotlar (7, 14) gün ekleyerek.
/// </summary>
public static class RecurringSchedule
{
    /// <summary>Takvim ayıyla ilerleyen periyot mu (30/90/365)?</summary>
    public static bool IsCalendar(int periodDays) => periodDays is 30 or 90 or 365;

    /// <summary><paramref name="start"/>'tan <paramref name="k"/> dönem sonrası.</summary>
    public static DateOnly Advance(DateOnly start, int periodDays, int k, int? dayOfMonth = null)
    {
        var day = dayOfMonth ?? start.Day;
        return periodDays switch
        {
            30 => CardRecommender.AddMonths(start, k, day),
            90 => CardRecommender.AddMonths(start, 3 * k, day),
            365 => CardRecommender.AddMonths(start, 12 * k, day),
            _ => start.AddDays(Math.Max(1, periodDays) * k),
        };
    }

    /// <summary>[from, to] aralığındaki beklenen günler.</summary>
    public static IEnumerable<DateOnly> Between(DateOnly start, int periodDays, int? dayOfMonth, DateOnly from, DateOnly to)
    {
        if (periodDays <= 0) yield break;
        for (var k = 0; k < 2000; k++)
        {
            var d = Advance(start, periodDays, k, dayOfMonth);
            if (d > to) yield break;
            if (d >= from) yield return d;
        }
    }

    /// <summary>Geçmiş beklenen tarihi bugüne (dahil) kadar ilerletir: <paramref name="today"/>'den önce olmayan ilk dönem.</summary>
    public static DateOnly RollForward(DateOnly start, int periodDays, int? dayOfMonth, DateOnly today)
    {
        if (periodDays <= 0) return start;
        for (var k = 0; k < 2000; k++)
        {
            var d = Advance(start, periodDays, k, dayOfMonth);
            if (d >= today) return d;
        }
        return today;
    }

    /// <summary><paramref name="today"/>'den sonraki (bugün hariç) ilk beklenen gün.</summary>
    public static DateOnly NextAfter(DateOnly start, int periodDays, int? dayOfMonth, DateOnly today)
    {
        for (var k = 0; k < 2000; k++)
        {
            var d = Advance(start, periodDays, k, dayOfMonth);
            if (d > today) return d;
        }
        return today.AddDays(1);
    }
}
