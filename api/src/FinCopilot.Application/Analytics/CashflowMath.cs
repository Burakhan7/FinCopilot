using FinCopilot.Application.Common;

namespace FinCopilot.Application.Analytics;

/// <summary>Gelecekte beklenen para hareketi. <paramref name="Amount"/>: giriş +, çıkış −.</summary>
public sealed record CashEvent(DateOnly Date, decimal Amount, string Type, string Title);

public sealed record ForecastPoint(DateOnly Date, decimal Balance);

/// <summary>
/// <c>forecast_cashflow</c> ve türevlerinin saf hesapları (birim testli).
/// Model: bugünkü likit bakiye + günü gelen olaylar; günlük harcama ayrıca tahmin edilmez
/// (günlük limit tam olarak bunu sınırlamak için var).
/// </summary>
public static class CashflowMath
{
    /// <summary>Periyodik kalemin [from, to] aralığındaki tarihleri. Aylık: ayın aynı günü (kısa ayda son gün).</summary>
    public static IEnumerable<DateOnly> Occurrences(DateOnly next, int periodDays, int? dayOfMonth, DateOnly from, DateOnly to)
    {
        if (periodDays <= 0)
            yield break;
        var d = next;
        var guard = 0;
        while (d < from && guard++ < 1000)
            d = Step(d, periodDays, dayOfMonth);
        while (d <= to && guard++ < 1000)
        {
            yield return d;
            d = Step(d, periodDays, dayOfMonth);
        }
    }

    private static DateOnly Step(DateOnly d, int periodDays, int? dayOfMonth)
    {
        if (periodDays is < 28 or > 31)
            return d.AddDays(periodDays);
        var month = new DateOnly(d.Year, d.Month, 1).AddMonths(1);
        var day = Math.Min(dayOfMonth ?? d.Day, DateTime.DaysInMonth(month.Year, month.Month));
        return new DateOnly(month.Year, month.Month, day);
    }

    /// <summary>
    /// Taksitin ödendiği gün: taksit <paramref name="dueMonth"/> kesimine girer, o ekstrenin son ödeme
    /// günü kesim gününden küçük/eşitse bir sonraki aya düşer.
    /// </summary>
    public static DateOnly InstallmentPayDate(DateOnly dueMonth, int cutDay, int dueDay)
    {
        var month = dueDay <= cutDay ? dueMonth.AddMonths(1) : dueMonth;
        return new DateOnly(month.Year, month.Month, Math.Min(dueDay, DateTime.DaysInMonth(month.Year, month.Month)));
    }

    /// <summary>Gün sonu bakiyeleri ve ilk eksi gün (yoksa null).</summary>
    public static (IReadOnlyList<ForecastPoint> Points, DateOnly? NegativeDate) Forecast(
        decimal startBalance, IEnumerable<CashEvent> events, DateOnly from, int days)
    {
        var byDay = events.GroupBy(e => e.Date).ToDictionary(g => g.Key, g => g.Sum(e => e.Amount));
        var points = new List<ForecastPoint>(days);
        var balance = startBalance;
        DateOnly? negative = startBalance < 0 ? from : null;
        for (var i = 0; i < days; i++)
        {
            var day = from.AddDays(i);
            balance += byDay.GetValueOrDefault(day);
            points.Add(new ForecastPoint(day, balance));
            if (balance < 0 && negative is null)
                negative = day;
        }
        return (points, negative);
    }

    /// <summary>
    /// Günlük limit: maaş gününe kadar (o gün hariç) ödenmesi gereken her şey düşüldükten sonra
    /// kalan para / kalan gün. Bugünkü harcama bakiyeden zaten düşmüş olduğundan geri eklenir ki
    /// limit gün içinde değişmesin.
    /// </summary>
    public static decimal DailyLimit(decimal liquid, decimal committedUntil, decimal spentToday, int daysLeft) =>
        daysLeft <= 0 ? 0 : Math.Max(0, Math.Round((liquid - committedUntil + spentToday) / daysLeft, 2));

    /// <summary>Bir sonraki maaş günü (bugün maaş günüyse bir sonraki ay).</summary>
    public static DateOnly NextPayday(int payday, DateOnly today)
    {
        DateOnly In(DateOnly month) => new(month.Year, month.Month, Math.Min(payday, DateTime.DaysInMonth(month.Year, month.Month)));
        var thisMonth = In(LocalCalendar.FirstOfMonth(today));
        return thisMonth > today ? thisMonth : In(LocalCalendar.FirstOfMonth(today).AddMonths(1));
    }
}
