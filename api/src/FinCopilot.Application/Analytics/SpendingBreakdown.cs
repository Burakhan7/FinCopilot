using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Common;
using FinCopilot.Application.Enrichment;
using FinCopilot.Application.Transactions;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace FinCopilot.Application.Analytics;

public sealed record SpendingGroupDto(int? CategoryId, string? Slug, string Name, decimal Amount, decimal Percent, int Count);

public sealed record SpendingBreakdownDto(string Currency, DateOnly From, DateOnly To, decimal Total, IReadOnlyList<SpendingGroupDto> Groups);

/// <summary>
/// #3 <c>get_spending_breakdown</c> (group_by=category): ayın TL çıkışları. Hesap tarafında kendi
/// paranın yer değiştirmesi (KK_ODEMESI, yatırım/döviz aktarımı) sayılmaz; banka kartı harcaması hesap
/// hareketinden, kredi kartı harcaması kart hareketinden gelir. Taksitli alışveriş alındığı ay tam tutarla
/// (⚖ aylık taksit olarak mı gösterilsin).
/// </summary>
public sealed record GetSpendingBreakdownQuery(Guid UserId, string Period = "this_month") : IRequest<SpendingBreakdownDto>;

public sealed class GetSpendingBreakdownValidator : AbstractValidator<GetSpendingBreakdownQuery>
{
    public GetSpendingBreakdownValidator() =>
        RuleFor(x => x.Period).Must(p => p is "this_month" or "last_month").WithMessage("period 'this_month' veya 'last_month' olmalı.");
}

public sealed class GetSpendingBreakdownHandler(IAppDbContext db, TimeProvider clock)
    : IRequestHandler<GetSpendingBreakdownQuery, SpendingBreakdownDto>
{
    public async Task<SpendingBreakdownDto> Handle(GetSpendingBreakdownQuery r, CancellationToken ct)
    {
        var month = LocalCalendar.FirstOfMonth(LocalCalendar.Today(clock));
        if (r.Period == "last_month")
            month = month.AddMonths(-1);
        var last = LocalCalendar.LastOfMonth(month);
        var (start, end) = LocalCalendar.Range(month, last);

        var accountRows = TransactionRows.Accounts(db, r.UserId)
            .Where(t => t.IslTur == null || !InternalMovements.IslTur.Contains(t.IslTur));
        var groups = (await GroupAsync(accountRows, start, end, ct)).Concat(await GroupAsync(TransactionRows.Cards(db, r.UserId), start, end, ct))
            .GroupBy(g => g.CategoryId)
            .Select(g => (g.First().CategoryId, g.First().Slug, g.First().Name, Amount: g.Sum(x => x.Amount), Count: g.Sum(x => x.Count)))
            .ToList();

        var total = groups.Sum(g => g.Amount);
        var result = groups
            .Select(g => new SpendingGroupDto(g.CategoryId, g.Slug, g.Name ?? "Kategorisiz", g.Amount,
                total == 0 ? 0 : Math.Round(g.Amount / total * 100, 1), g.Count))
            .OrderByDescending(g => g.Amount)
            .ToList();
        return new SpendingBreakdownDto(FinanceMath.BaseCurrency, month, last, total, result);
    }

    private static async Task<List<(int? CategoryId, string? Slug, string? Name, decimal Amount, int Count)>> GroupAsync(
        IQueryable<TransactionRow> rows, DateTimeOffset start, DateTimeOffset end, CancellationToken ct) =>
        (await rows
            .Where(t => t.RawDirection == "B" && t.Currency == FinanceMath.BaseCurrency && t.OccurredAt >= start && t.OccurredAt < end)
            .GroupBy(t => new { t.CategoryId, t.CategorySlug, t.CategoryName })
            .Select(g => new { g.Key.CategoryId, g.Key.CategorySlug, g.Key.CategoryName, Amount = g.Sum(t => t.Amount), Count = g.Count() })
            .ToListAsync(ct))
        .Select(g => (g.CategoryId, g.CategorySlug, g.CategoryName, Math.Abs(g.Amount), g.Count))
        .ToList();
}
