using FinCopilot.Application.Abstractions;
using FinCopilot.Domain.BankData;
using FinCopilot.Domain.Enrichment;
using Microsoft.EntityFrameworkCore;

namespace FinCopilot.Application.Enrichment;

/// <summary>Taksit satırı özeti.</summary>
public sealed record InstallmentLine(Guid Id, Guid CardId, string Merchant, int Count, decimal Total, int Period, decimal Amount,
    DateTimeOffset OccurredAt);

/// <summary>Bir taksitli alışverişin satırları; <see cref="Parent"/> en küçük taksit dönemli satır (genelde 1.).</summary>
public sealed record InstallmentGroup(InstallmentLine Parent, IReadOnlyList<InstallmentLine> Lines);

/// <summary>Türetilen taksit (<c>installments</c>).</summary>
public sealed record DerivedInstallment(int No, decimal Amount, DateOnly DueMonth);

/// <summary>
/// Taksit satırlarını gruplar ve taksit planını türetir (İP4-3d-10). Saf fonksiyonlar.
/// <list type="bullet">
/// <item>Grup: aynı kart, taksit sayısı, toplam tutar ve normalize işyeri adı. Grupta aynı taksit dönemi iki kez
/// varsa (aynı işyerinden aynı tutarlı iki taksitli alışveriş) grup belirsizdir, bağlanmaz.</item>
/// <item>Plan: 1…n taksit. Görülen satırın tutarı ve ayı; görülmeyende tutar ilk satırınki (son taksit toplamın
/// kalanı), ay en son görülen satırdan ileri/geri sayılarak (TR takvim ayı).</item>
/// </list>
/// </summary>
public static class InstallmentGrouping
{
    public static IReadOnlyList<InstallmentGroup> Group(IEnumerable<InstallmentLine> lines) =>
        lines.GroupBy(l => (l.CardId, l.Count, l.Total, l.Merchant))
            .Where(g => g.Key.Merchant.Length > 0 && g.Select(l => l.Period).Distinct().Count() == g.Count())
            .Select(g => g.OrderBy(l => l.Period).ToList())
            .Select(ls => new InstallmentGroup(ls[0], ls))
            .ToList();

    public static IReadOnlyList<DerivedInstallment> Plan(InstallmentGroup group)
    {
        var n = group.Parent.Count;
        var byPeriod = group.Lines.ToDictionary(l => l.Period);
        var anchor = group.Lines[^1];
        var anchorMonth = MonthOf(anchor.OccurredAt);
        var per = group.Parent.Amount;
        var plan = new List<DerivedInstallment>(n);
        for (var k = 1; k <= n; k++)
        {
            var amount = byPeriod.TryGetValue(k, out var seen) ? seen.Amount
                : k == n ? Math.Max(0, group.Parent.Total - per * (n - 1)) : per;
            var month = seen is not null ? MonthOf(seen.OccurredAt) : anchorMonth.AddMonths(k - anchor.Period);
            plan.Add(new(k, amount, month));
        }
        return plan;
    }

    private static DateOnly MonthOf(DateTimeOffset t)
    {
        var d = DebitCardPairing.DayOf(t);
        return new DateOnly(d.Year, d.Month, 1);
    }
}

/// <param name="Linked">Bu çalıştırmada ilk satırına bağlanan taksit satırı.</param>
/// <param name="Plans">Planı türetilen (güncellenen) taksitli alışveriş.</param>
public sealed record InstallmentLinkResult(int Linked, int Plans);

/// <summary>
/// Taksitli alışverişler (İP4-3d-10, karar 20.12.2026): her dönemin satırı (<c>islemTutari</c> = o dönemin taksiti) o
/// ayın harcamasıdır; 2. taksit ve sonrası ilk satıra bağlanır (<c>installment_of_card_transaction_id</c>), kategori
/// ondan kopyalanır (<see cref="RuleCategorizer"/>). Plan <c>installments</c>'a yazılır (gelecek ödemeler); iade edilmiş
/// taksitlerin iptal bayrağı korunur (<see cref="RefundMatcher"/>).
/// </summary>
public sealed class InstallmentLinker(IAppDbContext db)
{
    public async Task<InstallmentLinkResult> LinkAsync(Guid userId, CancellationToken ct)
    {
        var cardIds = await db.Cards.Where(c => c.UserId == userId && c.KartTipi != "B").Select(c => c.Id).ToListAsync(ct);
        var counted = CardTransactionStatus.Counted;
        var rows = await db.CardTransactions
            .Where(m => cardIds.Contains(m.CardId) && m.Direction == "B" && m.InstallmentCount > 1
                        && m.TotalInstallmentAmount != null && counted.Contains(m.Status))
            .ToListAsync(ct);
        if (rows.Count == 0) return new(0, 0);

        var groups = InstallmentGrouping.Group(rows.Select(m => new InstallmentLine(m.Id, m.CardId,
            DescriptionNormalizer.Normalize(m.DescriptionRaw), m.InstallmentCount, m.TotalInstallmentAmount!.Value,
            m.InstallmentPeriod ?? 1, m.Amount, m.OccurredAt)));
        var byId = rows.ToDictionary(m => m.Id);
        var parentIds = groups.Select(g => g.Parent.Id).ToList();
        var existing = (await db.Installments.Where(i => parentIds.Contains(i.CardTransactionId)).ToListAsync(ct))
            .ToLookup(i => i.CardTransactionId);

        var linked = 0;
        foreach (var g in groups)
        {
            var parent = byId[g.Parent.Id];
            parent.InstallmentOfCardTransactionId = null;
            foreach (var line in g.Lines.Skip(1).Select(l => byId[l.Id]).Where(m => m.InstallmentOfCardTransactionId != parent.Id))
            {
                line.InstallmentOfCardTransactionId = parent.Id;
                if (line.CategorySource != CategorySource.User)
                    (line.CategoryId, line.CategorySource, line.CategoryConfidence, line.CategoryLowConfidence, line.CategoryReason, line.MerchantId) =
                        (null, null, null, false, null, null);
                linked++;
            }

            var current = existing[parent.Id].ToDictionary(i => i.InstallmentNo);
            foreach (var d in InstallmentGrouping.Plan(g))
            {
                if (!current.TryGetValue(d.No, out var row))
                {
                    db.Installments.Add(new Installment
                    {
                        CardTransactionId = parent.Id, CardId = parent.CardId, InstallmentNo = d.No,
                        TotalInstallments = g.Parent.Count, Amount = d.Amount, DueMonth = d.DueMonth,
                    });
                    continue;
                }
                (row.Amount, row.DueMonth, row.TotalInstallments) = (d.Amount, d.DueMonth, g.Parent.Count);
            }
        }
        await db.SaveChangesAsync(ct);
        return new(linked, groups.Count);
    }
}
