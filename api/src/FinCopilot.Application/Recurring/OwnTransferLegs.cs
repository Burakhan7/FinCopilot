using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Enrichment;
using FinCopilot.Domain.Enrichment;
using Microsoft.EntityFrameworkCore;

namespace FinCopilot.Application.Recurring;

/// <summary>
/// D19: kendi hesabına aktarım kaleminin (own_transfer) karşı bacağı bağlı bir hesapta görünüyor mu. Okumada denetlenir (kayıtta değil):
/// öbür banka sonradan bağlanınca kalem kendiliğinden düşer, bağlantı kaldırılınca (hesaplar pasif) yeniden sayılır. Karar kalemin son
/// <see cref="Recent"/> hareketinin çoğunluğuna göre (tek eski eşleşmeye göre değil): karşı bacak = başka aktif hesapta aynı tutar,
/// gelen yön, ±<see cref="OwnTransferDetector.Window"/>.
/// </summary>
public static class OwnTransferLegs
{
    public const int Recent = 3;

    /// <summary>Nakit akışına girmeyecek (iki bacağı da görünen) own_transfer kalemleri.</summary>
    public static async Task<HashSet<Guid>> BothLegsVisibleAsync(IAppDbContext db, Guid userId, IEnumerable<RecurringItem> items,
        CancellationToken ct)
    {
        var ids = items.Where(r => r.Type == RecurringTypes.OwnTransfer).Select(r => r.Id).ToList();
        var hidden = new HashSet<Guid>();
        if (ids.Count == 0) return hidden;

        var active = await db.Accounts.AsNoTracking().Where(a => a.UserId == userId && a.IsActive).Select(a => a.Id).ToListAsync(ct);
        var legs = (await db.Transactions.AsNoTracking()
                .Where(t => t.RecurringItemId != null && ids.Contains(t.RecurringItemId.Value) && t.Direction == "B")
                .Select(t => new { Item = t.RecurringItemId!.Value, t.AccountId, t.Amount, t.OccurredAt })
                .ToListAsync(ct))
            .GroupBy(t => t.Item);
        var w = OwnTransferDetector.Window;
        foreach (var g in legs)
        {
            var recent = g.OrderByDescending(t => t.OccurredAt).Take(Recent).ToList();
            var matched = 0;
            foreach (var t in recent)
            {
                var from = t.OccurredAt - w;
                var to = t.OccurredAt + w;
                if (await db.Transactions.AsNoTracking().AnyAsync(x => active.Contains(x.AccountId) && x.AccountId != t.AccountId
                        && x.Direction == "A" && x.Amount == t.Amount && x.OccurredAt >= from && x.OccurredAt <= to, ct))
                    matched++;
            }
            if (matched * 2 > recent.Count) hidden.Add(g.Key);
        }
        return hidden;
    }
}
