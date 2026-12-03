using FinCopilot.Domain.BankData;

namespace FinCopilot.Application.Analytics;

/// <summary>Deterministik finans hesapları (birim testli). Para birimi kontrolü çağıranın işi.</summary>
public static class FinanceMath
{
    public const string BaseCurrency = "TRY";

    /// <summary>Kartın şu anki toplam borcu: kullanılan limit (ekstre sonrası harcamalar dahil), yoksa dönem borcu.</summary>
    public static decimal CardDebt(CardStatement s) => Math.Max(0, s.UsedLimit ?? s.PeriodDebt);

    public static decimal AvailableCardLimit(CardStatement s) =>
        s.CreditLimit is { } limit && s.UsedLimit is { } used ? Math.Max(0, limit - used) : 0;

    /// <summary>Yıllık orandan aylık; kullanıcının oranı varsayılandan önce gelir. İkisi de yoksa null.</summary>
    public static decimal? MonthlyRate(decimal? userAnnual, decimal? defaultAnnual) =>
        (userAnnual ?? defaultAnnual) is { } annual ? annual / 12m : null;

    /// <summary>
    /// Sadece asgari ödenirse bir ayda işleyecek akdi faiz (basit; BSMV/KKDF hariç).
    /// Oran bilinmiyorsa 0.
    /// </summary>
    public static decimal MinimumOnlyInterest(decimal periodDebt, decimal minPayment, decimal? monthlyRate) =>
        monthlyRate is { } rate ? Math.Round(Math.Max(0, periodDebt - minPayment) * rate, 2) : 0;

    /// <summary>Ödeme önerisi günü: son ödemeden bir gün önce, geçmişte kalıyorsa bugün.</summary>
    public static DateOnly SuggestedPayDay(DateOnly due, DateOnly today) =>
        due.AddDays(-1) < today ? today : due.AddDays(-1);

    public static int DaysBetween(DateOnly from, DateOnly to) => to.DayNumber - from.DayNumber;
}
