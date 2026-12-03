using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Common;
using FinCopilot.Application.Transactions;
using FinCopilot.Domain.BankData;
using Microsoft.EntityFrameworkCore;

namespace FinCopilot.Application.Enrichment;

/// <summary>
/// <c>extract_installments</c>: taksitli kart harcamalarını aylık taksit satırlarına böler.
/// Taksit, harcamadan sonraki ilk hesap kesimine düşer: harcama günü kartın kesim gününden
/// önce/eşitse aynı ay, sonra ise sonraki ay. Kesim günü bilinmiyorsa sonraki ay (varsayım).
/// Bölünmeyen kuruş son taksite eklenir. Zaten çıkarılmış harcamaya tekrar dokunulmaz.
/// </summary>
public sealed class InstallmentExtractor(IAppDbContext db)
{
    public async Task<int> ExtractAsync(Guid userId, CancellationToken ct)
    {
        var pending = await (
            from t in db.CardTransactions
            join k in db.Cards on t.CardId equals k.Id
            where k.UserId == userId && k.KartTipi == CardTypes.Credit && t.InstallmentCount > 1 && t.Direction == "B"
                  && !db.Installments.Any(i => i.CardTransactionId == t.Id)
            select t).AsNoTracking().ToListAsync(ct);
        if (pending.Count == 0)
            return 0;

        var cardIds = pending.Select(t => t.CardId).Distinct().ToList();
        var cutDays = await db.CardStatements.Where(s => cardIds.Contains(s.CardId))
            .GroupBy(s => s.CardId)
            .Select(g => new { CardId = g.Key, Day = g.OrderByDescending(s => s.StatementDate).First().StatementDate.Day })
            .ToDictionaryAsync(x => x.CardId, x => x.Day, ct);

        foreach (var t in pending)
            db.Installments.AddRange(Split(t, cutDays.TryGetValue(t.CardId, out var d) ? d : null));
        await db.SaveChangesAsync(ct);
        return pending.Count;
    }

    public static IEnumerable<Installment> Split(CardTransaction t, int? statementDay)
    {
        var n = t.InstallmentCount;
        var purchase = LocalCalendar.DateOf(t.OccurredAt);
        var firstMonth = LocalCalendar.FirstOfMonth(purchase);
        if (statementDay is not { } cut || purchase.Day > cut)
            firstMonth = firstMonth.AddMonths(1);

        var each = Math.Floor(Math.Abs(t.Amount) / n * 100m) / 100m;
        for (var i = 1; i <= n; i++)
        {
            yield return new Installment
            {
                Id = Guid.NewGuid(),
                CardTransactionId = t.Id,
                CardId = t.CardId,
                InstallmentNo = i,
                TotalInstallments = n,
                Amount = i < n ? each : Math.Abs(t.Amount) - each * (n - 1),
                DueMonth = firstMonth.AddMonths(i - 1),
            };
        }
    }
}

/// <summary>Senkron başarıyla bitince: taksit çıkarma → tekrarlayan ödeme tespiti → uyarı kuralları.</summary>
public sealed class EnrichmentRunner(InstallmentExtractor installments, RecurringDetector recurring, Alerts.AlertRules alerts)
{
    public async Task RunAsync(Guid userId, CancellationToken ct)
    {
        await installments.ExtractAsync(userId, ct);
        await recurring.DetectAsync(userId, ct);
        await alerts.EvaluateAsync(userId, ct);
    }
}
