using System.Globalization;

namespace FinCopilot.Domain.Rules;

/// <summary>Kartın son ekstresi (kart detayı, ÖHVPS 08).</summary>
/// <param name="BankNextStatementDate">08 <c>sonrakiHesapKesimTarihi</c>.</param>
/// <param name="BankNextDueDate">08 <c>sonrakiSonOdemeTarihi</c>.</param>
/// <param name="RemainingDebt">08 <c>kalanEkstreBorcu</c>: ekstre borcunun ödenmemiş kısmı.</param>
/// <param name="RemainingMinPayment">08 <c>kalanAsgariOdemeTutari</c>.</param>
public sealed record StatementInfo(
    DateOnly StatementDate,
    DateOnly DueDate,
    decimal PeriodDebt,
    decimal MinPayment,
    decimal? CreditLimit,
    decimal? UsedLimit,
    DateOnly? BankNextStatementDate = null,
    DateOnly? BankNextDueDate = null,
    decimal? RemainingDebt = null,
    decimal? RemainingMinPayment = null);

/// <summary>Sadece asgari ödenirse sonraki ekstreye yansıyacak tahmini faiz.</summary>
public sealed record InterestEstimate(
    decimal CarriedAmount,
    decimal MonthlyRate,
    int Days,
    decimal Interest,
    decimal Taxes,
    decimal Total,
    string Explanation);

/// <summary>Kart döngüsü: son ekstre, sonraki kesim ve son ödeme, asgari ödeme, kalan limit, faiz tahmini.</summary>
/// <param name="UpcomingDueDate">Bugün ya da sonraki ilk son ödeme günü (son ekstreninki geçtiyse sonrakinin).</param>
/// <param name="MinPaymentSource"><c>statement</c>: ekstreden · <c>calculated</c>: BDDK oranıyla hesaplandı.</param>
/// <param name="NextDatesSource"><c>bank</c>: 08'in <c>sonraki*</c> alanlarından · <c>calculated</c>: son kesimden hesaplandı.</param>
/// <param name="RemainingDebt">Ekstre borcunun ödenmemiş kısmı (banka vermediyse dönem borcu).</param>
/// <param name="RemainingMinPaymentSource"><c>bank</c> ya da <c>calculated</c> (asgari − ödenen).</param>
/// <param name="Explanation">Kaynakların Türkçe özeti ("bankadan" / "hesaplandı").</param>
/// <param name="BankDatesInconsistent">08 sonraki tarihleri geldi ama tutarsızdı (kesimden önce); hesaplamaya geçildi.</param>
public sealed record CardCycle(
    StatementInfo LastStatement,
    DateOnly NextStatementDate,
    DateOnly NextDueDate,
    DateOnly UpcomingDueDate,
    int DaysUntilDue,
    decimal MinPayment,
    string MinPaymentSource,
    decimal? AvailableLimit,
    InterestEstimate InterestIfMinPaid,
    string NextDatesSource,
    decimal RemainingDebt,
    decimal RemainingMinPayment,
    string RemainingMinPaymentSource,
    string Explanation,
    bool BankDatesInconsistent);

/// <summary>
/// Kart döngüsü, asgari ödeme ve faiz tahmini (İP5-2). Deterministik; parametreler <see cref="FinancialParameters"/>'tan.
/// <list type="bullet">
/// <item>Banka değeri önce (İP4-3d-6): 08'in <c>sonrakiHesapKesimTarihi</c>/<c>sonrakiSonOdemeTarihi</c>,
/// <c>asgariOdemeTutari</c>, <c>kalanEkstreBorcu</c>, <c>kalanAsgariOdemeTutari</c>. Yalnız eksikse aşağıdaki hesap.</item>
/// <item>Sonraki kesim = son kesim + 1 ay (aynı gün; kısa ayda ayın son günü).</item>
/// <item>Sonraki son ödeme = sonraki kesim + (son ödeme − son kesim) gün.</item>
/// <item>Asgari ödeme: ekstrede varsa o; yoksa limit ≤ eşik → düşük oran, değilse yüksek oran (limit bilinmiyorsa yüksek).
/// Kalan asgari = asgari − (dönem borcu − kalan borç), en az 0.</item>
/// <item>Ekstre borcu tamamen ödendiyse yaklaşan son ödeme sonraki dönemindir.</item>
/// <item>Faiz (sadeleştirilmiş): taşınan = kalan borç − kalan asgari; taşınan × aylık akdi oran (dönem borcu kademesi) ×
/// gün/30, gün = sonraki kesim − son kesim; üstüne faiz tutarı üzerinden BSMV + KKDF.</item>
/// </list>
/// </summary>
public static class CardCycleCalculator
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public static CardCycle Calculate(StatementInfo s, FinancialParameters p, DateOnly today)
    {
        // Banka tarihi tutarsızsa (kesimden önce) kullanılmaz; ikisi birlikte kaynak sayılır.
        var bankDates = s.BankNextStatementDate is { } bs && bs > s.StatementDate
                        && s.BankNextDueDate is { } bd && bd > bs;
        var inconsistent = !bankDates && (s.BankNextStatementDate is not null || s.BankNextDueDate is not null);
        var nextStatement = bankDates ? s.BankNextStatementDate!.Value : s.StatementDate.AddMonths(1); // AddMonths ay sonunda kırpar
        var nextDue = bankDates ? s.BankNextDueDate!.Value : nextStatement.AddDays(s.DueDate.DayNumber - s.StatementDate.DayNumber);

        var (minPayment, minSource) = MinPayment(s, p);
        var remainingDebt = s.RemainingDebt is { } rd ? Math.Clamp(rd, 0, Math.Max(0, s.PeriodDebt)) : Math.Max(0, s.PeriodDebt);
        var (remainingMin, remainingMinSource) = s.RemainingMinPayment is { } rm
            ? (Math.Max(0, rm), "bank")
            : (Math.Max(0, minPayment - (Math.Max(0, s.PeriodDebt) - remainingDebt)), "calculated");
        remainingMin = Math.Min(remainingMin, remainingDebt);

        var upcoming = s.DueDate >= today && remainingDebt > 0 ? s.DueDate : nextDue;
        var available = s.CreditLimit is { } limit && s.UsedLimit is { } used ? limit - used : (decimal?)null;

        var explanation = string.Format(Tr,
            "Sonraki kesim ve son ödeme tarihi {0}. Asgari ödeme {1}. Kalan ekstre borcu {2}, kalan asgari ödeme {3}.",
            bankDates ? "bankadan" : inconsistent ? "bankanın değeri tutarsızdı, hesaplandı" : "hesaplandı",
            minSource == "statement" ? "bankadan" : "hesaplandı (BDDK oranı)",
            s.RemainingDebt is null ? "hesaplandı (ödeme bilgisi yok)" : "bankadan",
            remainingMinSource == "bank" ? "bankadan" : "hesaplandı");

        return new CardCycle(
            s, nextStatement, nextDue, upcoming, upcoming.DayNumber - today.DayNumber,
            minPayment, minSource, available,
            Interest(remainingDebt - remainingMin, s.PeriodDebt, s.StatementDate, nextStatement, p),
            bankDates ? "bank" : "calculated", remainingDebt, remainingMin, remainingMinSource, explanation, inconsistent);
    }

    public static (decimal Amount, string Source) MinPayment(StatementInfo s, FinancialParameters p)
    {
        if (s.MinPayment > 0 || s.PeriodDebt <= 0) return (Math.Max(0, s.MinPayment), "statement");
        var rate = s.CreditLimit is { } limit ? p.MinPaymentRate(limit) : p.MinPaymentRateHigh;
        return (Money(s.PeriodDebt * rate), "calculated");
    }

    public static InterestEstimate InterestIfMinPaid(
        decimal periodDebt, decimal minPayment, DateOnly statementDate, DateOnly nextStatementDate, FinancialParameters p) =>
        Interest(periodDebt - minPayment, periodDebt, statementDate, nextStatementDate, p);

    /// <summary>Taşınan tutara faiz; oran kademesi dönem borcuna göre.</summary>
    private static InterestEstimate Interest(
        decimal carried, decimal periodDebt, DateOnly statementDate, DateOnly nextStatementDate, FinancialParameters p)
    {
        carried = Math.Max(0, carried);
        var rate = p.CardInterestRate(periodDebt);
        var days = nextStatementDate.DayNumber - statementDate.DayNumber;
        if (carried == 0)
            return new InterestEstimate(0, rate, days, 0, 0, 0, "Dönem borcunun tamamı asgari ödemeyle kapanıyor; faiz yok.");

        var interest = Money(carried * rate * days / 30);
        var taxes = Money(interest * p.CardBsmv) + Money(interest * p.CardKkdf);
        var explanation = string.Format(Tr,
            "Sadece asgari ödenirse kalan {0:N2} TL'ye aylık %{1:0.##} akdi faiz, {2} gün için {3:N2} TL; " +
            "faiz üzerinden BSMV ve KKDF {4:N2} TL; toplam {5:N2} TL bir sonraki ekstreye yansır. " +
            "Tahmindir: banka faizi harcama tarihlerinden işletebilir.",
            carried, rate * 100, days, interest, taxes, interest + taxes);
        return new InterestEstimate(carried, rate, days, interest, taxes, interest + taxes, explanation);
    }

    private static decimal Money(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);
}
