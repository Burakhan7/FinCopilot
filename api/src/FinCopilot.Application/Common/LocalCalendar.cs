namespace FinCopilot.Application.Common;

/// <summary>
/// Kullanıcının takvim günü (Türkiye saati). "Bugün", "bu ay", "from/to" gibi gün
/// bazlı filtreler UTC'ye göre değil buna göre hesaplanır.
/// </summary>
public static class LocalCalendar
{
    public const string TimeZoneId = "Europe/Istanbul";

    public static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);

    public static DateOnly Today(TimeProvider clock) => DateOf(clock.GetUtcNow());

    public static DateOnly DateOf(DateTimeOffset instant) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, Zone).DateTime);

    /// <summary>O günün 00:00'ı (yerel saat) — kapalı aralıkların başı.</summary>
    public static DateTimeOffset StartOf(DateOnly day)
    {
        var local = day.ToDateTime(TimeOnly.MinValue);
        return new DateTimeOffset(local, Zone.GetUtcOffset(local));
    }

    /// <summary>[from, to] gün aralığı → [başlangıç, bitiş) anları.</summary>
    public static (DateTimeOffset Start, DateTimeOffset End) Range(DateOnly from, DateOnly to) =>
        (StartOf(from), StartOf(to.AddDays(1)));

    public static DateOnly FirstOfMonth(DateOnly d) => new(d.Year, d.Month, 1);

    public static DateOnly LastOfMonth(DateOnly d) => FirstOfMonth(d).AddMonths(1).AddDays(-1);
}
