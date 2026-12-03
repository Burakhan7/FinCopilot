using System.Globalization;
using System.Text.Json;
using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Analytics;
using FinCopilot.Application.Common;
using FinCopilot.Application.Enrichment;
using FinCopilot.Domain.Outputs;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FinCopilot.Application.Alerts;

public static class AlertTypes
{
    public const string CardDue = "card_due";
    public const string KmhUsage = "kmh_usage";
    public const string NegativeForecast = "negative_forecast";
    public const string SubscriptionSuggested = "subscription_suggested";
    public const string SubscriptionPriceIncrease = "subscription_price_increase";
}

public static class AlertSeverity
{
    public const string Info = "info";
    public const string Warning = "warning";
    public const string Critical = "critical";
}

/// <summary>
/// <c>evaluate_alert_rules</c> (senkron sonrası): son ödeme yaklaşıyor, KMH kullanımı, eksiye düşme
/// tahmini, yeni abonelik ve abonelik fiyat artışı. Aynı uyarı <c>dedupe_key</c> ile bir kez yazılır.
/// Push (FCM) gönderimi Firebase kararına bağlı (⚖ #5); şimdilik sadece listede görünür.
/// </summary>
public sealed class AlertRules(IAppDbContext db, CashflowPlanner planner, TimeProvider clock, IOptions<AnalyticsOptions> options)
{
    public const int CardDueWarningDays = 3;
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public async Task<int> EvaluateAsync(Guid userId, CancellationToken ct)
    {
        var c = await planner.LoadAsync(userId, ct);
        var candidates = new List<Alert>();

        foreach (var card in c.Cards)
        {
            if (card.Statement is not { PeriodDebt: > 0 } s)
                continue;
            var days = FinanceMath.DaysBetween(c.Today, s.DueDate);
            if (days is < 0 or > CardDueWarningDays)
                continue;
            candidates.Add(New(userId, AlertTypes.CardDue, AlertSeverity.Warning,
                $"{card.DisplayName} son ödeme {(days == 0 ? "bugün" : $"{days} gün sonra")}",
                $"Dönem borcu {Money(s.PeriodDebt)}, asgari {Money(s.MinPayment)}.",
                $"{AlertTypes.CardDue}:{card.Card.Id}:{s.DueDate:yyyy-MM-dd}", new { cardId = card.Card.Id, dueDate = s.DueDate }));
        }

        foreach (var a in c.Accounts.Where(a => a.Balance is { BkyTtr: < 0 } b && b.ParaBirimi == FinanceMath.BaseCurrency))
        {
            candidates.Add(New(userId, AlertTypes.KmhUsage, AlertSeverity.Warning,
                $"{a.DisplayName} eksi bakiyede (KMH)",
                $"Kullanılan KMH {Money(-a.Balance!.BkyTtr)}. KMH faizi günlük işler; başka hesaptan kapatmayı düşün.",
                $"{AlertTypes.KmhUsage}:{a.Account.Id}:{c.Today:yyyy-MM-dd}", new { accountId = a.Account.Id }));
        }

        var safe = SafeToSpend.Compute(c, [], options.Value);
        if (safe.Status == SafeToSpend.Negative && safe.ProjectedNegativeDate is { } negative)
        {
            candidates.Add(New(userId, AlertTypes.NegativeForecast, AlertSeverity.Critical,
                $"Bu gidişle {negative.ToString("d MMMM", Tr)} tarihinde eksiye düşebilirsin",
                $"{(safe.UntilReason == "payday" ? "Maaş gününe" : "Ay sonuna")} kadar bilinen ödemeler bakiyeni aşıyor.",
                $"{AlertTypes.NegativeForecast}:{negative:yyyy-MM-dd}", new { projectedNegativeDate = negative }));
        }

        var subs = await new ListSubscriptionsHandler(db).Handle(new ListSubscriptionsQuery(userId), ct);
        foreach (var s in subs.Items)
        {
            if (s.Status == RecurringStatus.Suggested)
                candidates.Add(New(userId, AlertTypes.SubscriptionSuggested, AlertSeverity.Info,
                    $"Yeni abonelik tespit edildi: {s.Name}",
                    $"{Money(s.Amount)}, {s.PeriodDays} günde bir. Abonelikler ekranından onaylayabilirsin.",
                    $"{AlertTypes.SubscriptionSuggested}:{s.Id}", new { subscriptionId = s.Id }));
            else if (s.PriceIncrease is { } p)
                candidates.Add(New(userId, AlertTypes.SubscriptionPriceIncrease, AlertSeverity.Info,
                    $"{s.Name} fiyatı arttı",
                    $"{Money(p.From)} → {Money(p.To)}.",
                    $"{AlertTypes.SubscriptionPriceIncrease}:{s.Id}:{p.To.ToString(CultureInfo.InvariantCulture)}", new { subscriptionId = s.Id }));
        }

        var keys = candidates.Select(a => a.DedupeKey).ToList();
        var existing = (await db.Alerts.Where(a => a.UserId == userId && keys.Contains(a.DedupeKey)).Select(a => a.DedupeKey).ToListAsync(ct)).ToHashSet();
        var fresh = candidates.Where(a => existing.Add(a.DedupeKey)).ToList();
        db.Alerts.AddRange(fresh);
        await db.SaveChangesAsync(ct);
        return fresh.Count;

        Alert New(Guid user, string type, string severity, string title, string body, string key, object data) => new()
        {
            UserId = user,
            Type = type,
            Severity = severity,
            Title = title.Length <= 200 ? title : title[..200],
            Payload = JsonSerializer.Serialize(new { body, data }),
            DedupeKey = key,
            CreatedAt = clock.GetUtcNow(),
        };
    }

    public static string Money(decimal v) => $"{v.ToString("N2", Tr)} ₺";
}

// ---------- uçlar ----------

public sealed record AlertDto(Guid Id, string Type, string Severity, string Title, string? Body, DateTimeOffset CreatedAt, DateTimeOffset? ReadAt);

public sealed record AlertInboxDto(int UnreadCount, IReadOnlyList<AlertDto> Items);

public sealed record ListAlertsQuery(Guid UserId) : IRequest<AlertInboxDto>;

public sealed class ListAlertsHandler(IAppDbContext db) : IRequestHandler<ListAlertsQuery, AlertInboxDto>
{
    public const int Max = 50;

    public async Task<AlertInboxDto> Handle(ListAlertsQuery r, CancellationToken ct)
    {
        var unread = await db.Alerts.CountAsync(a => a.UserId == r.UserId && a.ReadAt == null, ct);
        var items = await db.Alerts.AsNoTracking()
            .Where(a => a.UserId == r.UserId)
            .OrderByDescending(a => a.CreatedAt)
            .Take(Max)
            .ToListAsync(ct);
        return new AlertInboxDto(unread, items.Select(a => new AlertDto(a.Id, a.Type, a.Severity, a.Title, BodyOf(a.Payload), a.CreatedAt, a.ReadAt)).ToList());
    }

    /// <summary>Payload'daki "body" (yoksa null; eski uyarılarda olmayabilir).</summary>
    public static string? BodyOf(string payload)
    {
        try
        {
            using var doc = JsonDocument.Parse(payload);
            return doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("body", out var b) && b.ValueKind == JsonValueKind.String
                ? b.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

public sealed record MarkAlertReadCommand(Guid UserId, Guid AlertId) : IRequest;

public sealed class MarkAlertReadHandler(IAppDbContext db, TimeProvider clock) : IRequestHandler<MarkAlertReadCommand>
{
    public async Task Handle(MarkAlertReadCommand r, CancellationToken ct)
    {
        var alert = await db.Alerts.FirstOrDefaultAsync(a => a.Id == r.AlertId && a.UserId == r.UserId, ct)
            ?? throw new AppProblemException(404, "alert_not_found", "Bildirim bulunamadı.");
        alert.ReadAt ??= clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
    }
}
