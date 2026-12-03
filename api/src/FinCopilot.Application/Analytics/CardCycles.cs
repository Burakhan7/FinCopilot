using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FinCopilot.Application.Analytics;

/// <param name="MinimumOnlyInterest">Sadece asgari ödenirse tahmini aylık faiz; oran bilinmiyorsa 0.</param>
/// <param name="SufficientBalance">Tek bir TL hesabın bakiyesi bu ödemeye yetiyor mu.</param>
public sealed record PaymentPlanDto(
    DateOnly PayOn,
    decimal Amount,
    string? FromAccountName,
    decimal MinimumOnlyInterest,
    bool SufficientBalance);

public sealed record CardCycleDto(
    Guid CardId,
    string CardName,
    string BankName,
    string? LastDigits,
    DateOnly StatementDate,
    DateOnly DueDate,
    int DaysLeft,
    DateOnly NextStatementDate,
    decimal PeriodDebt,
    decimal MinPayment,
    decimal AvailableLimit,
    PaymentPlanDto? PaymentPlan);

/// <summary>
/// #5 <c>get_card_cycles</c> + #6 <c>plan_card_payment</c>: ekstresi olan kredi kartları, son ödemeye
/// kalan güne göre. Sonraki kesim = son kesim + 1 ay (aylık döngü varsayımı).
/// </summary>
public sealed record GetCardCyclesQuery(Guid UserId) : IRequest<IReadOnlyList<CardCycleDto>>;

public sealed class GetCardCyclesHandler(
    FinancialPosition position,
    IAppDbContext db,
    TimeProvider clock,
    IOptions<AnalyticsOptions> options) : IRequestHandler<GetCardCyclesQuery, IReadOnlyList<CardCycleDto>>
{
    public async Task<IReadOnlyList<CardCycleDto>> Handle(GetCardCyclesQuery request, CancellationToken ct)
    {
        var today = LocalCalendar.Today(clock);
        var cards = await position.CreditCardsAsync(request.UserId, ct);
        var accounts = (await position.AccountsAsync(request.UserId, ct))
            .Where(a => a.Balance is { } b && b.ParaBirimi == FinanceMath.BaseCurrency)
            .OrderByDescending(a => a.Balance!.BkyTtr)
            .ToList();
        var settings = await db.UserSettings.AsNoTracking().FirstOrDefaultAsync(s => s.UserId == request.UserId, ct);
        var monthlyRate = FinanceMath.MonthlyRate(settings?.CardInterestRate, options.Value.CardInterestAnnualRate);

        var result = new List<CardCycleDto>();
        foreach (var c in cards)
        {
            if (c.Statement is not { } s)
                continue;

            PaymentPlanDto? plan = null;
            if (s.PeriodDebt > 0)
            {
                var payer = accounts.FirstOrDefault(a => a.Balance!.BkyTtr >= s.PeriodDebt) ?? accounts.FirstOrDefault();
                plan = new PaymentPlanDto(
                    FinanceMath.SuggestedPayDay(s.DueDate, today),
                    s.PeriodDebt,
                    payer?.DisplayName,
                    FinanceMath.MinimumOnlyInterest(s.PeriodDebt, s.MinPayment, monthlyRate),
                    payer is not null && payer.Balance!.BkyTtr >= s.PeriodDebt);
            }

            result.Add(new CardCycleDto(
                c.Card.Id, c.DisplayName, c.BankName, c.Card.SonNo,
                s.StatementDate, s.DueDate, FinanceMath.DaysBetween(today, s.DueDate), s.StatementDate.AddMonths(1),
                s.PeriodDebt, s.MinPayment, FinanceMath.AvailableCardLimit(s), plan));
        }
        return result.OrderBy(r => r.DaysLeft).ToList();
    }
}
