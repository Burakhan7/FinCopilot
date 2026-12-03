using System.Globalization;
using FinCopilot.Application.Common;
using FluentValidation;
using MediatR;

namespace FinCopilot.Application.Analytics;

public sealed record RecommendedCardDto(
    Guid CardId, string CardName, string BankName, string? LastDigits,
    int InterestFreeDays, DateOnly PaymentDate, bool LimitSufficient);

public sealed record CardRecommendationDto(string Currency, RecommendedCardDto? Best, string Reason, IReadOnlyList<RecommendedCardDto> Alternatives);

/// <summary>
/// #5 <c>recommend_card</c>: bugünkü harcama için faizsiz süresi en uzun ve limiti yeten kredi kartı.
/// Kesim günü ve son ödeme aralığı kartın son ekstresinden çıkarılır (aylık döngü varsayımı).
/// </summary>
public sealed record RecommendCardQuery(Guid UserId, decimal Amount) : IRequest<CardRecommendationDto>;

public sealed class RecommendCardValidator : AbstractValidator<RecommendCardQuery>
{
    public RecommendCardValidator() => RuleFor(x => x.Amount).GreaterThan(0);
}

public sealed class RecommendCardHandler(FinancialPosition position, TimeProvider clock)
    : IRequestHandler<RecommendCardQuery, CardRecommendationDto>
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public async Task<CardRecommendationDto> Handle(RecommendCardQuery r, CancellationToken ct)
    {
        var today = LocalCalendar.Today(clock);
        var options = (await position.CreditCardsAsync(r.UserId, ct))
            .Where(c => c.Statement is { } s && s.Currency == FinanceMath.BaseCurrency)
            .Select(c =>
            {
                var s = c.Statement!;
                var (cut, pay) = NextCycle(s.StatementDate, s.DueDate, today);
                return (Card: new RecommendedCardDto(c.Card.Id, c.DisplayName, c.BankName, c.Card.SonNo,
                    FinanceMath.DaysBetween(today, pay), pay, FinanceMath.AvailableCardLimit(s) >= r.Amount), Cut: cut,
                    Available: FinanceMath.AvailableCardLimit(s));
            })
            .OrderByDescending(x => x.Card.LimitSufficient)
            .ThenByDescending(x => x.Card.InterestFreeDays)
            .ThenByDescending(x => x.Available)
            .ToList();

        var best = options.FirstOrDefault(x => x.Card.LimitSufficient);
        if (best.Card is null)
            return new CardRecommendationDto(FinanceMath.BaseCurrency, null,
                options.Count == 0 ? "Ekstresi olan kredi kartı yok." : "Bu tutar için limiti yeten kart yok.",
                options.Select(x => x.Card).ToList());

        var reason = $"Kesim {best.Cut.ToString("d MMMM", Tr)}; bugünkü harcamanın ödemesi {best.Card.PaymentDate.ToString("d MMMM", Tr)} tarihinde.";
        return new CardRecommendationDto(FinanceMath.BaseCurrency, best.Card, reason,
            options.Where(x => x.Card.CardId != best.Card.CardId).Select(x => x.Card).ToList());
    }

    /// <summary>Bugünkü harcamanın gireceği kesim ve onun son ödeme günü.</summary>
    public static (DateOnly Cut, DateOnly Pay) NextCycle(DateOnly lastCut, DateOnly lastDue, DateOnly today)
    {
        var grace = lastDue.DayNumber - lastCut.DayNumber;
        DateOnly CutIn(DateOnly month) =>
            new(month.Year, month.Month, Math.Min(lastCut.Day, DateTime.DaysInMonth(month.Year, month.Month)));
        var cut = CutIn(LocalCalendar.FirstOfMonth(today));
        if (cut < today)
            cut = CutIn(LocalCalendar.FirstOfMonth(today).AddMonths(1));
        return (cut, cut.AddDays(grace));
    }
}
