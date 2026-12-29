using System.Globalization;
using System.Text.Json;
using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Cards;
using FinCopilot.Application.Common;
using FinCopilot.Application.Forecast;
using FinCopilot.Application.Kmh;
using FinCopilot.Application.Rules;
using FinCopilot.Domain.Enrichment;
using FinCopilot.Domain.Outputs;
using FinCopilot.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FinCopilot.Application.Alerts;

/// <summary>Uyarı kuralları (İP5-7, K13). Bölüm: <c>Alerts</c>.</summary>
public sealed class AlertsOptions
{
    public const string SectionName = "Alerts";

    /// <summary>Koşul bu kadar ardışık değerlendirmede görülmezse uyarı çözülür.</summary>
    public int ResolveAfterMisses { get; set; } = 2;

    /// <summary>Ya da koşul bu kadar saattir görülmüyorsa.</summary>
    public int ResolveAfterHours { get; set; } = 24;

    /// <summary>Son ödemeye bu kadar gün kala kart uyarısı.</summary>
    public int CardDueDays { get; set; } = 3;

    /// <summary>Eksiye düşme uyarısının ufku (gün).</summary>
    public int ForecastDays { get; set; } = 7;

    /// <summary>Bilinen olaylarla en düşük bakiye bundan daha eksiyse critical (TL).</summary>
    public decimal CriticalNegativeAmount { get; set; } = 5_000m;

    /// <summary>Kesintisiz eksi gün serisi (gün sonu bakiyesiyle) bundan uzunsa ya da birikmiş tahmini faiz <see cref="KmhEscalationInterest"/>'i aşınca bir kez yükselir.</summary>
    public int KmhEscalationDays { get; set; } = 7;

    public decimal KmhEscalationInterest { get; set; } = 100m;

    /// <summary>Maaş beklenen tarihten bu kadar gün sonra hâlâ gelmediyse warning.</summary>
    public int SalaryWarningDays { get; set; } = 5;

    /// <summary>Abonelik zammı uyarısı yalnız tutarı son bu kadar günde değişen kalem için (eski zamlar uyarı olmaz; açık olan normal yoldan kapanır).</summary>
    public int PriceIncreaseDays { get; set; } = 60;
}

/// <summary>Bir değerlendirmede koşulu sağlanan uyarı.</summary>
public sealed record AlertCandidate(
    string Type, string GroupKey, string? Subtype, string Severity, string Title, string Payload, Guid? KmhRecommendationId = null);

public sealed record AlertChanges(IReadOnlyList<Alert> Created, IReadOnlyList<Alert> Escalated, IReadOnlyList<Alert> Resolved);

/// <summary>
/// Olay bazlı yaşam döngüsü (İP5-7): koşul sürdükçe aynı kayıt güncellenir; şiddet yalnız yükselir (yükselmede
/// <c>escalated_at</c>, okunmuşsa yeniden okunmamış); koşul ardışık N değerlendirmede yok ya da X saattir yoksa çözülür;
/// çözülmüş olay yeniden oluşursa yeni kayıt (<c>dedupe_key</c> = anahtar#sıra).
/// </summary>
public static class AlertLifecycle
{
    public static AlertChanges Apply(Guid userId, IReadOnlyList<Alert> open, IReadOnlyList<AlertCandidate> candidates,
        Func<string, int> nextSeq, DateTimeOffset now, AlertsOptions o)
    {
        var created = new List<Alert>();
        var escalated = new List<Alert>();
        var resolved = new List<Alert>();
        var byKey = open.Where(a => a.GroupKey is not null).ToDictionary(a => a.GroupKey!);
        foreach (var c in candidates.GroupBy(c => c.GroupKey).Select(g => g.MaxBy(x => AlertSeverity.Rank(x.Severity))!))
        {
            if (byKey.Remove(c.GroupKey, out var a))
            {
                (a.Title, a.Payload, a.Subtype, a.UpdatedAt, a.LastSeenAt, a.MissedCount) = (c.Title, c.Payload, c.Subtype, now, now, 0);
                if (AlertSeverity.Rank(c.Severity) > AlertSeverity.Rank(a.Severity))
                {
                    (a.Severity, a.EscalatedAt, a.ReadAt) = (c.Severity, now, null);
                    escalated.Add(a);
                }
                continue;
            }
            created.Add(new Alert
            {
                Id = Guid.NewGuid(), UserId = userId, Type = c.Type, Severity = c.Severity, Title = c.Title, Payload = c.Payload,
                GroupKey = c.GroupKey, Subtype = c.Subtype, DedupeKey = $"{c.GroupKey}#{nextSeq(c.GroupKey)}", CreatedAt = now, LastSeenAt = now,
            });
        }
        foreach (var a in byKey.Values)
        {
            a.MissedCount++;
            if (a.MissedCount >= o.ResolveAfterMisses || now - (a.LastSeenAt ?? a.CreatedAt) >= TimeSpan.FromHours(o.ResolveAfterHours))
            {
                (a.ResolvedAt, a.UpdatedAt) = (now, now);
                resolved.Add(a);
            }
        }
        return new AlertChanges(created, escalated, resolved);
    }
}

/// <summary>Uyarıların şiddet kuralları (İP5-7); saf, birim testli.</summary>
public static class AlertRules
{
    /// <summary>Plan durumu: tam ödeme maaşla → info, kısmi → warning, yetersiz → critical; son ödemeye ≤ 1 gün bir kademe yükseltir.</summary>
    public static string? CardDue(string status, int daysLeft)
    {
        var s = status switch
        {
            PaymentPlanStatus.FullAfterIncome => AlertSeverity.Info,
            PaymentPlanStatus.Partial => AlertSeverity.Warning,
            PaymentPlanStatus.Shortfall => AlertSeverity.Critical,
            _ => null,
        };
        return s is null ? null : daysLeft <= 1 ? AlertSeverity.Raise(s) : s;
    }

    /// <summary>
    /// Bilinen olaylarla eksi → warning (en düşük çok eksiyse critical); KMH'si olmayan hesapta bilinen ödeme bakiyeyi aşıyorsa
    /// (<c>payment_failure</c>) tutardan bağımsız critical; yalnız tam tahminde → info (trend).
    /// </summary>
    public static string Negative(bool known, decimal lowest, AlertsOptions o, string? subtype = null) =>
        !known ? AlertSeverity.Info
        : subtype == "payment_failure" || lowest < -o.CriticalNegativeAmount ? AlertSeverity.Critical
        : AlertSeverity.Warning;

    /// <summary>Aktarım önerisi varsa warning, yoksa (küçük KMH, kaynak yok) info; uzun ya da pahalı KMH bir kademe yükseltir.</summary>
    public static string Kmh(bool actionable, int negativeDays, decimal interest, AlertsOptions o)
    {
        var s = actionable ? AlertSeverity.Warning : AlertSeverity.Info;
        return negativeDays > o.KmhEscalationDays || interest > o.KmhEscalationInterest ? AlertSeverity.Raise(s) : s;
    }

    public static string Salary(DateOnly today, DateOnly expected, AlertsOptions o) =>
        today >= expected.AddDays(o.SalaryWarningDays) ? AlertSeverity.Warning : AlertSeverity.Info;

    /// <summary>Fiyat artışının yıllık etkisi (periyoda göre).</summary>
    public static decimal YearlyImpact(decimal oldAmount, decimal newAmount, int periodDays) =>
        Math.Round((newAmount - oldAmount) * (periodDays switch { 30 => 12m, 90 => 4m, 365 => 1m, 7 => 52m, _ => 365m / Math.Max(1, periodDays) }),
            2, MidpointRounding.AwayFromZero);
}

/// <summary>
/// Kullanıcının uyarılarını değerlendirir (kategorizasyon işinin sonunda ve her gün 08:00 TR). Yalnız DB'deki veriyle çalışır,
/// HHS sorgusu atmaz. Push İP8'de: yeni ya da yükselen warning/critical uyarıda <c>sent_at</c> dolar ve loglanır.
/// </summary>
public sealed class AlertEvaluator(
    IAppDbContext db, ISender sender, IFinancialParameterProvider parameters, TimeProvider clock, IOptions<AlertsOptions> options,
    IOptions<CardsOptions> cards, IOptions<ForecastOptions> forecast, ILogger<AlertEvaluator> logger)
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<AlertChanges> RunAsync(Guid userId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var today = KmhCalculator.DayOf(now);
        var o = options.Value;
        var disabled = ((await db.UserSettings.AsNoTracking().Where(x => x.UserId == userId).Select(x => x.DisabledAlertTypes).FirstOrDefaultAsync(ct)) ?? "")
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        var open = await db.Alerts.Where(a => a.UserId == userId && AlertType.Evaluated.Contains(a.Type) && a.ResolvedAt == null).ToListAsync(ct);

        var p = await parameters.GetForUserAsync(userId, today, ct);
        var candidates = new List<AlertCandidate>();
        if (!disabled.Contains(AlertType.CardDueInsufficient)) candidates.AddRange(await CardDueAsync(userId, today, p, o, ct));
        if (!disabled.Contains(AlertType.NegativeForecast)) candidates.AddRange(await NegativeForecastAsync(userId, today, p, o, ct));
        if (!disabled.Contains(AlertType.KmhInUse)) candidates.AddRange(await KmhAsync(userId, o, ct));
        if (!disabled.Contains(AlertType.SubscriptionPriceIncrease) || !disabled.Contains(AlertType.SalaryMissing))
            candidates.AddRange((await RecurringAsync(userId, today, o, ct)).Where(c => !disabled.Contains(c.Type)));

        var groups = candidates.Select(c => c.GroupKey).Distinct().ToList();
        var counts = await db.Alerts.Where(a => a.UserId == userId && a.GroupKey != null && groups.Contains(a.GroupKey))
            .GroupBy(a => a.GroupKey!).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N, ct);
        var changes = AlertLifecycle.Apply(userId, open, candidates, g => counts.GetValueOrDefault(g) + 1, now, o);

        foreach (var a in changes.Created.Concat(changes.Escalated).Where(a => AlertSeverity.Rank(a.Severity) >= AlertSeverity.Rank(AlertSeverity.Warning)))
        {
            a.SentAt = now;
            logger.LogInformation("Uyarı push (İP8'de gönderilecek): {UserId} {Type} {Severity} {Title}", userId, a.Type, a.Severity, a.Title);
        }
        db.Alerts.AddRange(changes.Created);
        await db.SaveChangesAsync(ct);

        // KMH önerisi uyarıya bağlanır (kazanç kaydı uyarıyla ilişkilenir).
        var all = open.Concat(changes.Created).Where(a => a.ResolvedAt is null).ToDictionary(a => a.GroupKey!);
        foreach (var c in candidates.Where(c => c.KmhRecommendationId is not null))
            if (all.TryGetValue(c.GroupKey, out var alert))
                await db.KmhRecommendations.Where(r => r.Id == c.KmhRecommendationId && r.AlertId == null)
                    .ExecuteUpdateAsync(u => u.SetProperty(r => r.AlertId, alert.Id), ct);
        return changes;
    }

    private static string Payload(object o) => JsonSerializer.Serialize(o, Json);

    private async Task<List<AlertCandidate>> CardDueAsync(Guid userId, DateOnly today, FinancialParameters p, AlertsOptions o, CancellationToken ct)
    {
        var result = new List<AlertCandidate>();
        var states = await CardStates.LoadAsync(db, userId, today, p, ct);
        foreach (var s in states.Where(s => s.Statement is { } st && s.RemainingDebt > 0 && st.DueDate >= today
                                            && st.DueDate.DayNumber - today.DayNumber <= o.CardDueDays))
        {
            var plan = await sender.Send(new GetCardPaymentPlanQuery(userId, s.Card.Id), ct);
            if (plan is null) continue;
            var days = s.Statement!.DueDate.DayNumber - today.DayNumber;
            if (AlertRules.CardDue(plan.Status, days) is not { } severity) continue;
            var title = plan.Status == PaymentPlanStatus.FullAfterIncome
                ? string.Format(Tr, "{0} son ödemesi {1:dd.MM.yyyy}: maaş gelince yeterli", s.Name, s.Statement.DueDate)
                : string.Format(Tr, "{0} son ödemesi {1:dd.MM.yyyy}: bakiye yetmiyor ({2:N2} TL eksik)", s.Name, s.Statement.DueDate, plan.Shortfall);
            result.Add(new AlertCandidate(AlertType.CardDueInsufficient, $"{AlertType.CardDueInsufficient}:{s.Card.Id}:{s.Statement.DueDate:yyyy-MM-dd}",
                plan.Status, severity, title, Payload(new
                {
                    cardId = s.Card.Id, dueDate = s.Statement.DueDate, daysLeft = days, remainingDebt = plan.RemainingDebt, status = plan.Status,
                    payAmount = plan.PayAmount, shortfall = plan.Shortfall, steps = plan.Steps.Select(x => x.Text), explanation = plan.Explanation,
                })));
        }
        return result;
    }

    private async Task<List<AlertCandidate>> NegativeForecastAsync(Guid userId, DateOnly today, FinancialParameters p, AlertsOptions o, CancellationToken ct)
    {
        var c = await CashflowData.LoadAsync(db, userId, today, p, cards.Value, forecast.Value, ct);
        if (c.Accounts.Count == 0) return [];
        var until = today.AddDays(o.ForecastDays);
        var known = c.ProjectKnown(until);
        var full = c.Project(until);
        var result = new List<AlertCandidate>();

        AlertCandidate Make(string key, Guid? accountId, string subtype, bool isKnown, DateOnly first, decimal lowest, DateOnly lowestDate, string name,
            IEnumerable<PreventiveTransfer> transfers, string? text)
        {
            var title = isKnown
                ? string.Format(Tr, "{0} {1:dd.MM.yyyy} tarihinde eksiye düşüyor", name, first)
                : string.Format(Tr, "Bu hızla harcarsan {0} {1:dd.MM.yyyy} tarihinde eksiye düşebilir", name, first);
            return new AlertCandidate(AlertType.NegativeForecast, key, subtype, AlertRules.Negative(isKnown, lowest, o, subtype), title, Payload(new
            {
                subtype, accountId, firstNegative = first, lowest, lowestDate, basis = isKnown ? "known" : "trend", text,
                transfers = transfers.Select(t => new { t.AccountId, t.Before, t.Amount, t.Shortfall, steps = t.Steps.Select(s => s.Text), t.Text }),
            }));
        }

        // Toplam
        if (known.FirstNegative is { } kf)
            result.Add(Make($"{AlertType.NegativeForecast}:total", null, "total", true, kf, known.Lowest, known.LowestDate, "Toplam bakiyen", [], null));
        else if (full.FirstNegative is { } ff)
            result.Add(Make($"{AlertType.NegativeForecast}:total", null, "trend", false, ff, full.Lowest, full.LowestDate, "Toplam bakiyen", [], null));

        // Hesap başına (bugün zaten eksideki hesap kmh_in_use'ta)
        foreach (var a in c.Accounts.Where(a => a.Balance >= 0))
        {
            var key = $"{AlertType.NegativeForecast}:{a.Id}";
            if (known.Risks.FirstOrDefault(r => r.AccountId == a.Id) is { } kr)
                result.Add(Make(key, a.Id, kr.Kind, true, kr.FirstNegative, kr.Lowest, kr.LowestDate, a.Name,
                    known.Transfers.Where(t => t.AccountId == a.Id), kr.Text));
            else if (full.Risks.FirstOrDefault(r => r.AccountId == a.Id) is { } fr)
                result.Add(Make(key, a.Id, "trend", false, fr.FirstNegative, fr.Lowest, fr.LowestDate, a.Name,
                    [], fr.Text));
        }
        return result;
    }

    private async Task<List<AlertCandidate>> KmhAsync(Guid userId, AlertsOptions o, CancellationToken ct)
    {
        var kmh = await sender.Send(new GetKmhQuery(userId), ct);
        var result = new List<AlertCandidate>();
        foreach (var a in kmh.InKmh.Where(a => a.Balance < 0))
        {
            var actionable = a.Rescue is { Kind: KmhRescueKind.Transfer };
            var severity = AlertRules.Kmh(actionable, a.NegativeStreakDays, a.Current.Total, o);
            var title = string.Format(Tr, "{0} {1} hesabı KMH'de: {2:N2} TL", a.BankName, a.AccountName, -a.Balance)
                        + (actionable ? string.Format(Tr, " — aktarımla {0:N2} TL faizden kurtulabilirsin", a.Rescue!.Gain) : "");
            result.Add(new AlertCandidate(AlertType.KmhInUse, $"{AlertType.KmhInUse}:{a.AccountId}", actionable ? "actionable" : null, severity, title,
                Payload(new
                {
                    accountId = a.AccountId, debt = -a.Balance, negativeDays = a.NegativeStreakDays, interest = a.Current.Total,
                    rescue = a.Rescue is { } r ? new { r.Kind, r.RecommendationId, r.Transfer, r.Gain, r.Horizon, steps = r.Steps.Select(s => s.Text), r.Explanation } : null,
                    explanation = a.Explanation,
                }), actionable ? a.Rescue!.RecommendationId : null));
        }
        return result;
    }

    private async Task<List<AlertCandidate>> RecurringAsync(Guid userId, DateOnly today, AlertsOptions o, CancellationToken ct)
    {
        var priceSince = KmhCalculator.StartOf(today.AddDays(-o.PriceIncreaseDays));
        var items = await db.RecurringItems.AsNoTracking().Where(r => r.UserId == userId && r.Status != RecurringStatus.Rejected
            && ((r.Type == RecurringTypes.Subscription && r.PriceIncrease && !r.AmountVariable && !r.AmountUserSet
                 && r.Activity == RecurringActivity.Active && r.PreviousAmount != null && r.AmountChangedAt >= priceSince)
                || (r.Type == RecurringTypes.Salary && r.Activity == RecurringActivity.Overdue && r.NextExpectedDate != null)))
            .ToListAsync(ct);
        var result = new List<AlertCandidate>();
        foreach (var r in items)
            if (r.Type == RecurringTypes.Subscription)
            {
                var yearly = AlertRules.YearlyImpact(r.PreviousAmount!.Value, r.ExpectedAmount, r.PeriodDays);
                result.Add(new AlertCandidate(AlertType.SubscriptionPriceIncrease,
                    $"{AlertType.SubscriptionPriceIncrease}:{r.Id}:{r.ExpectedAmount.ToString("0.00", CultureInfo.InvariantCulture)}", null, AlertSeverity.Info,
                    string.Format(Tr, "{0} fiyatı {1:N2} TL'den {2:N2} TL'ye çıktı (yılda +{3:N2} TL)", r.Name, r.PreviousAmount, r.ExpectedAmount, yearly),
                    Payload(new { itemId = r.Id, oldAmount = r.PreviousAmount, newAmount = r.ExpectedAmount, yearlyImpact = yearly, changedAt = r.AmountChangedAt })));
            }
            else
            {
                var expected = r.NextExpectedDate!.Value;
                result.Add(new AlertCandidate(AlertType.SalaryMissing, $"{AlertType.SalaryMissing}:{r.Id}", null,
                    AlertRules.Salary(today, expected, o), string.Format(Tr, "{0:dd.MM.yyyy} tarihinde beklenen maaş henüz gelmedi", expected),
                    Payload(new { itemId = r.Id, expectedDate = expected, expectedAmount = r.ExpectedAmount, daysLate = today.DayNumber - expected.DayNumber })));
            }
        return result;
    }
}

// ---------------------------------------------------------------- uçlar

public sealed record AlertDto(
    Guid Id, [property: ValuesFrom(typeof(AlertType))] string Type, string? Subtype, [property: ValuesFrom(typeof(AlertSeverity))] string Severity, string Title, JsonElement Payload, DateTimeOffset CreatedAt, DateTimeOffset? UpdatedAt,
    DateTimeOffset? EscalatedAt, DateTimeOffset? ResolvedAt, DateTimeOffset? ReadAt);

/// <param name="IncludeResolved">Çözülmüşler de (varsayılan yalnız açık uyarılar).</param>
public sealed record ListAlertsQuery(Guid UserId, bool? Unread, bool IncludeResolved) : IRequest<IReadOnlyList<AlertDto>>;

public sealed class ListAlertsHandler(IAppDbContext db) : IRequestHandler<ListAlertsQuery, IReadOnlyList<AlertDto>>
{
    public async Task<IReadOnlyList<AlertDto>> Handle(ListAlertsQuery r, CancellationToken ct)
    {
        var q = db.Alerts.AsNoTracking().Where(a => a.UserId == r.UserId);
        if (!r.IncludeResolved) q = q.Where(a => a.ResolvedAt == null);
        if (r.Unread is { } unread) q = unread ? q.Where(a => a.ReadAt == null) : q.Where(a => a.ReadAt != null);
        var rows = await q.OrderByDescending(a => a.EscalatedAt ?? a.CreatedAt).Take(200).ToListAsync(ct);
        return rows.Select(a => new AlertDto(a.Id, a.Type, a.Subtype, a.Severity, a.Title, JsonDocument.Parse(a.Payload).RootElement.Clone(),
            a.CreatedAt, a.UpdatedAt, a.EscalatedAt, a.ResolvedAt, a.ReadAt)).ToList();
    }
}

/// <summary>Uyarıyı okundu işaretler; kullanıcının değilse false (404).</summary>
public sealed record MarkAlertReadCommand(Guid UserId, Guid AlertId) : IRequest<bool>;

public sealed class MarkAlertReadHandler(IAppDbContext db, TimeProvider clock) : IRequestHandler<MarkAlertReadCommand, bool>
{
    public async Task<bool> Handle(MarkAlertReadCommand r, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        return await db.Alerts.Where(a => a.Id == r.AlertId && a.UserId == r.UserId)
            .ExecuteUpdateAsync(u => u.SetProperty(a => a.ReadAt, a => a.ReadAt ?? now), ct) > 0;
    }
}
