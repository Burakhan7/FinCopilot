using System.Globalization;

namespace FinCopilot.Domain.Rules;

/// <summary>Kartın son ekstresi (kart detayı, ÖHVPS 08).</summary>
public sealed record StatementInfo(
    DateOnly StatementDate,
    DateOnly DueDate,
    decimal PeriodDebt,
    decimal MinPayment,
    decimal? CreditLimit,
    decimal? UsedLimit);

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
public sealed record CardCycle(
    StatementInfo LastStatement,
    DateOnly NextStatementDate,
    DateOnly NextDueDate,
    DateOnly UpcomingDueDate,
    int DaysUntilDue,
    decimal MinPayment,
    string MinPaymentSource,
    decimal? AvailableLimit,
    InterestEstimate InterestIfMinPaid);

/// <summary>
/// Kart döngüsü, asgari ödeme ve faiz tahmini (İP5-2). Deterministik; parametreler <see cref="FinancialParameters"/>'tan.
/// <list type="bullet">
/// <item>Sonraki kesim = son kesim + 1 ay (aynı gün; kısa ayda ayın son günü).</item>
/// <item>Sonraki son ödeme = sonraki kesim + (son ödeme − son kesim) gün.</item>
/// <item>Asgari ödeme: ekstrede varsa o; yoksa limit ≤ eşik → düşük oran, değilse yüksek oran (limit bilinmiyorsa yüksek).</item>
/// <item>Faiz (sadeleştirilmiş): kalan = dönem borcu − asgari; kalan × aylık akdi oran (dönem borcu kademesi) ×
/// gün/30, gün = sonraki kesim − son kesim; üstüne faiz tutarı üzerinden BSMV + KKDF.</item>
/// </list>
/// </summary>
public static class CardCycleCalculator
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public static CardCycle Calculate(StatementInfo s, FinancialParameters p, DateOnly today)
    {
        var nextStatement = s.StatementDate.AddMonths(1); // AddMonths ay sonunda son güne kırpar (31 Oca → 28/29 Şub)
        var nextDue = nextStatement.AddDays(s.DueDate.DayNumber - s.StatementDate.DayNumber);
        var upcoming = s.DueDate >= today ? s.DueDate : nextDue;

        var (minPayment, minSource) = MinPayment(s, p);
        var available = s.CreditLimit is { } limit && s.UsedLimit is { } used ? limit - used : (decimal?)null;

        return new CardCycle(
            s, nextStatement, nextDue, upcoming, upcoming.DayNumber - today.DayNumber,
            minPayment, minSource, available,
            InterestIfMinPaid(s.PeriodDebt, minPayment, s.StatementDate, nextStatement, p));
    }

    public static (decimal Amount, string Source) MinPayment(StatementInfo s, FinancialParameters p)
    {
        if (s.MinPayment > 0 || s.PeriodDebt <= 0) return (Math.Max(0, s.MinPayment), "statement");
        var rate = s.CreditLimit is { } limit ? p.MinPaymentRate(limit) : p.MinPaymentRateHigh;
        return (Money(s.PeriodDebt * rate), "calculated");
    }

    public static InterestEstimate InterestIfMinPaid(
        decimal periodDebt, decimal minPayment, DateOnly statementDate, DateOnly nextStatementDate, FinancialParameters p)
    {
        var carried = Math.Max(0, periodDebt - minPayment);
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
