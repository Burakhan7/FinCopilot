using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Common;
using FinCopilot.Domain.Enrichment;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace FinCopilot.Application.Enrichment;

public sealed record PriceIncreaseDto(decimal From, decimal To);

public sealed record SubscriptionDto(
    Guid Id, string Name, decimal Amount, int PeriodDays, DateOnly? NextChargeDate, string Status, PriceIncreaseDto? PriceIncrease);

public sealed record SubscriptionListDto(string Currency, decimal MonthlyTotal, IReadOnlyList<SubscriptionDto> Items);

/// <summary>
/// #4 <c>list_subscriptions</c>: tespit edilen (suggested) ve onaylanan abonelikler. Aylık toplam
/// sadece onaylananlar, periyoda göre aya çevrilmiş. Fiyat artışı: bağlı son iki çekim.
/// </summary>
public sealed record ListSubscriptionsQuery(Guid UserId) : IRequest<SubscriptionListDto>;

public sealed class ListSubscriptionsHandler(IAppDbContext db) : IRequestHandler<ListSubscriptionsQuery, SubscriptionListDto>
{
    public async Task<SubscriptionListDto> Handle(ListSubscriptionsQuery r, CancellationToken ct)
    {
        var items = await db.RecurringItems.AsNoTracking()
            .Where(x => x.UserId == r.UserId && x.Type == RecurringTypes.Subscription && x.Status != RecurringStatus.Rejected)
            .OrderBy(x => x.Status).ThenBy(x => x.NextExpectedDate)
            .ToListAsync(ct);
        var ids = items.Select(i => i.Id).ToList();

        var charges = (await db.CardTransactions.AsNoTracking()
                .Where(t => t.RecurringItemId != null && ids.Contains(t.RecurringItemId.Value))
                .Select(t => new { Item = t.RecurringItemId!.Value, t.OccurredAt, t.Amount }).ToListAsync(ct))
            .Concat(await db.Transactions.AsNoTracking()
                .Where(t => t.RecurringItemId != null && ids.Contains(t.RecurringItemId.Value))
                .Select(t => new { Item = t.RecurringItemId!.Value, t.OccurredAt, t.Amount }).ToListAsync(ct))
            .GroupBy(c => c.Item)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(c => c.OccurredAt).Select(c => Math.Abs(c.Amount)).Take(2).ToList());

        var dtos = items.Select(i => ToDto(i, charges.GetValueOrDefault(i.Id))).ToList();
        var monthly = items.Where(i => i.Status is RecurringStatus.Confirmed or RecurringStatus.Manual && i.PeriodDays > 0)
            .Sum(i => i.ExpectedAmount * 30m / i.PeriodDays);
        return new SubscriptionListDto("TRY", Math.Round(monthly, 2), dtos);
    }

    internal static SubscriptionDto ToDto(RecurringItem i, List<decimal>? lastTwo)
    {
        PriceIncreaseDto? increase = lastTwo is [var latest, var previous] && latest - previous > Math.Max(0.01m, previous * 0.05m)
            ? new PriceIncreaseDto(previous, latest)
            : null;
        var status = i.Status == RecurringStatus.Manual ? RecurringStatus.Confirmed : i.Status;
        return new SubscriptionDto(i.Id, i.Name, i.ExpectedAmount, i.PeriodDays, i.NextExpectedDate, status, increase);
    }
}

/// <summary>Kullanıcı tespit edilen aboneliği onaylar ya da reddeder (reddedilen tekrar önerilmez).</summary>
public sealed record SetSubscriptionStatusCommand(Guid UserId, Guid Id, string Status) : IRequest<SubscriptionDto>;

public sealed class SetSubscriptionStatusValidator : AbstractValidator<SetSubscriptionStatusCommand>
{
    public SetSubscriptionStatusValidator() =>
        RuleFor(x => x.Status).Must(s => s is RecurringStatus.Confirmed or RecurringStatus.Rejected)
            .WithMessage("status 'confirmed' veya 'rejected' olmalı.");
}

public sealed class SetSubscriptionStatusHandler(IAppDbContext db) : IRequestHandler<SetSubscriptionStatusCommand, SubscriptionDto>
{
    public async Task<SubscriptionDto> Handle(SetSubscriptionStatusCommand r, CancellationToken ct)
    {
        var item = await db.RecurringItems.FirstOrDefaultAsync(x => x.Id == r.Id && x.UserId == r.UserId && x.Type == RecurringTypes.Subscription, ct)
            ?? throw new AppProblemException(404, "subscription_not_found", "Abonelik bulunamadı.");
        item.Status = r.Status;
        await db.SaveChangesAsync(ct);
        return ListSubscriptionsHandler.ToDto(item, null);
    }
}
