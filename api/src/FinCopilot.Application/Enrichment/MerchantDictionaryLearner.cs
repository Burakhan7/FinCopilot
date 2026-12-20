using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Sync;
using FinCopilot.Domain.BankData;
using FinCopilot.Domain.Enrichment;
using Microsoft.EntityFrameworkCore;

namespace FinCopilot.Application.Enrichment;

/// <param name="Learned">Bu çalıştırmada sözlüğe öğretilen hesap hareketi.</param>
/// <param name="NewKeys">Sözlüğe yeni eklenen anahtar.</param>
/// <param name="Conflicts">Bu çalıştırmada çakışmaya düşen anahtar (farklı MCC).</param>
public sealed record DictionaryLearnResult(int Learned, int NewKeys, int Conflicts);

/// <summary>
/// İşyeri sözlüğünü öğrenir (İP4-3d-9b 4.1): 2b ile eşleşmiş banka kartı harcamalarında banka metni ile 09'un temiz adı
/// ve MCC'si yan yana. Anahtar banka metninden ayrıştırılan ad (eski aylarda yalnız o var), yoksa 09 adı. Her satır bir
/// kez öğretilir (<c>dictionary_learned</c>); kullanıcının o anahtara ilk katkısı <c>distinct_users</c>'ı bir artırır.
/// Sözlükte kullanıcıya dair hiçbir şey tutulmaz (D11). <see cref="DebitCardMatcher"/>'dan sonra çalışır.
/// </summary>
public sealed class MerchantDictionaryLearner(IAppDbContext db, TimeProvider clock)
{
    public async Task<DictionaryLearnResult> LearnAsync(Guid userId, CancellationToken ct)
    {
        var accounts = await db.Accounts.Where(a => a.UserId == userId).ToDictionaryAsync(a => a.Id, a => a.HhsKod, ct);
        var accountIds = accounts.Keys.ToList();
        var matched = await db.Transactions
            .Where(t => accountIds.Contains(t.AccountId) && t.MatchSource == TransactionMatchSource.Card09
                        && t.Direction == "B" && t.Mcc != null)
            .ToListAsync(ct);
        var pending = matched.Where(t => !t.DictionaryLearned).ToList();
        if (pending.Count == 0) return new(0, 0, 0);

        string KeyOf(Transaction t) =>
            MerchantKey.Of(BankDescriptionParser.Parse(t.DescriptionRaw, accounts[t.AccountId])?.Merchant ?? t.MerchantNameClean);
        var known = matched.Where(t => t.DictionaryLearned).Select(KeyOf).ToHashSet();
        var groups = pending.Select(t => (Tx: t, Key: KeyOf(t))).Where(x => x.Key.Length > 0 && x.Key.Length <= 200)
            .GroupBy(x => x.Key).ToList();
        var keys = groups.Select(g => g.Key).ToList();
        var entries = await db.MerchantMccDictionary.Where(e => keys.Contains(e.MerchantKey)).ToDictionaryAsync(e => e.MerchantKey, ct);

        var now = clock.GetUtcNow();
        var (added, conflicts) = (0, 0);
        foreach (var g in groups)
        {
            var byMcc = g.GroupBy(x => x.Tx.Mcc!).OrderByDescending(m => m.Count()).ToList();
            if (!entries.TryGetValue(g.Key, out var entry))
            {
                var first = byMcc[0].First().Tx;
                entry = new MerchantMccEntry
                {
                    MerchantKey = g.Key, CleanName = Masking.Truncate(first.MerchantNameClean ?? g.Key, 200) ?? g.Key, Mcc = byMcc[0].Key,
                    FirstSeenAt = now, LastSeenAt = now,
                };
                db.MerchantMccDictionary.Add(entry);
                entries[g.Key] = entry;
                added++;
            }
            var wasConflict = entry.Conflict;
            var newUser = !known.Contains(g.Key);
            for (var i = 0; i < byMcc.Count; i++)
                MerchantDictionaryRules.Observe(entry, byMcc[i].Key, byMcc[i].Count(), newUser && i == 0, now);
            if (entry.Conflict && !wasConflict) conflicts++;
        }
        foreach (var t in pending) t.DictionaryLearned = true;
        await db.SaveChangesAsync(ct);
        return new(pending.Count, added, conflicts);
    }
}
