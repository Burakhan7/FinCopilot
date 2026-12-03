using FinCopilot.Application.Common;
using MediatR;

namespace FinCopilot.Application.Analytics;

/// <param name="ExcludedCurrencies">TL dışı hesap/kartlar toplama katılmaz (kur çevrimi ⚖).</param>
public sealed record FinancialOverviewDto(
    DateTimeOffset AsOf,
    string Currency,
    decimal TotalCash,
    decimal CardDebt,
    decimal OverdraftUsed,
    decimal AvailableCredit,
    decimal NetWorth,
    IReadOnlyList<string> ExcludedCurrencies);

/// <summary>#1 <c>get_financial_overview</c>: toplam nakit, kart borcu, KMH kullanımı, kullanılabilir limit, net durum.</summary>
public sealed record GetFinancialOverviewQuery(Guid UserId) : IRequest<FinancialOverviewDto>;

public sealed class GetFinancialOverviewHandler(FinancialPosition position, TimeProvider clock)
    : IRequestHandler<GetFinancialOverviewQuery, FinancialOverviewDto>
{
    public async Task<FinancialOverviewDto> Handle(GetFinancialOverviewQuery request, CancellationToken ct)
    {
        var accounts = await position.AccountsAsync(request.UserId, ct);
        var cards = await position.CreditCardsAsync(request.UserId, ct);
        var excluded = new SortedSet<string>();

        decimal cash = 0, overdraft = 0, available = 0, cardDebt = 0;
        foreach (var a in accounts)
        {
            if (a.Balance is not { } b)
                continue;
            if (b.ParaBirimi != FinanceMath.BaseCurrency)
            {
                excluded.Add(b.ParaBirimi);
                continue;
            }
            cash += Math.Max(0, b.BkyTtr);
            overdraft += Math.Max(0, -b.BkyTtr);
            available += Math.Max(0, b.KulKrdTtr ?? 0);
        }
        foreach (var c in cards)
        {
            if (c.Statement is not { } s)
                continue;
            if (s.Currency != FinanceMath.BaseCurrency)
            {
                excluded.Add(s.Currency);
                continue;
            }
            cardDebt += FinanceMath.CardDebt(s);
            available += FinanceMath.AvailableCardLimit(s);
        }

        var asOf = accounts.Where(a => a.Balance is not null).Select(a => a.Balance!.BkyZmn).DefaultIfEmpty(clock.GetUtcNow()).Max();
        return new FinancialOverviewDto(asOf, FinanceMath.BaseCurrency, cash, cardDebt, overdraft, available,
            cash - cardDebt - overdraft, excluded.ToList());
    }
}
