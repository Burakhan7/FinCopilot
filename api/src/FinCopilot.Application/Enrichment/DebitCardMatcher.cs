using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Sync;
using FinCopilot.Domain.BankData;
using FinCopilot.Domain.Enrichment;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FinCopilot.Application.Enrichment;

/// <summary>Eşleştirmeye giren hareket özeti (hesap ya da banka kartı 09 satırı).</summary>
public sealed record DebitLeg(Guid Id, string HhsKod, decimal Amount, string Currency, DateTimeOffset OccurredAt);

/// <summary>
/// 2b eşleştirmesi (karar 16.12.2026, pencere D4): hesaptaki banka kartı hareketi (<c>UYE_ISYERI_ISLEMLERI</c>) ↔
/// banka kartının 09 satırı, aynı yönde (B harcama, A iade; yönler ayrı eşlenir). Aynı banka, aynı tutar ve para birimi, takvim günü farkı (TR) ≤ pencere.
/// <list type="number">
/// <item>Adaylar yakınlığa göre sıralanır: önce gün farkı, sonra saat farkı. En yakın çiftler önce bağlanır; her satır
/// en fazla bir kez.</item>
/// <item>Aynı yakınlıkta bir satırın birden çok boş adayı varsa (eşitlik sürüyor) o satırlar eşlenmez: hesap satırı
/// ayrıştırıcıya gider.</item>
/// </list>
/// KK ödemesi eşleştirmesi (İP4-3d-10) aynı kuralları bankalar arası (<paramref name="sameBank"/> = false) ve çifte
/// özgü ek koşulla (<paramref name="allowed"/>) kullanır.
/// </summary>
public static class DebitCardPairing
{
    private static readonly TimeSpan Tr = TimeSpan.FromHours(3);

    public static IReadOnlyList<(Guid AccountTxId, Guid CardTxId)> Pair(
        IReadOnlyCollection<DebitLeg> account, IReadOnlyCollection<DebitLeg> card, int windowDays,
        bool sameBank = true, Func<Guid, Guid, bool>? allowed = null)
    {
        var candidates = (
            from a in account
            from c in card
            where (!sameBank || a.HhsKod == c.HhsKod) && a.Amount == c.Amount && a.Currency == c.Currency
                  && (allowed is null || allowed(a.Id, c.Id))
            let days = Math.Abs(DayOf(a.OccurredAt).DayNumber - DayOf(c.OccurredAt).DayNumber)
            where days <= windowDays
            select (a.Id, CardId: c.Id, Days: days, Gap: (a.OccurredAt - c.OccurredAt).Duration())).ToList();

        var usedAccount = new HashSet<Guid>();
        var usedCard = new HashSet<Guid>();
        var blocked = new HashSet<Guid>();
        var pairs = new List<(Guid, Guid)>();
        foreach (var group in candidates.GroupBy(x => (x.Days, x.Gap)).OrderBy(g => g.Key.Days).ThenBy(g => g.Key.Gap))
        {
            var free = group.Where(x => !usedAccount.Contains(x.Id) && !usedCard.Contains(x.CardId)
                                        && !blocked.Contains(x.Id) && !blocked.Contains(x.CardId)).ToList();
            var accountCounts = free.CountBy(x => x.Id).ToDictionary();
            var cardCounts = free.CountBy(x => x.CardId).ToDictionary();
            foreach (var x in free)
            {
                if (accountCounts[x.Id] > 1 || cardCounts[x.CardId] > 1)
                {
                    blocked.Add(x.Id);
                    blocked.Add(x.CardId);
                    continue;
                }
                usedAccount.Add(x.Id);
                usedCard.Add(x.CardId);
                pairs.Add((x.Id, x.CardId));
            }
        }
        return pairs;
    }

    /// <summary>Türkiye saatine göre takvim günü.</summary>
    public static DateOnly DayOf(DateTimeOffset t) => DateOnly.FromDateTime(t.ToOffset(Tr).DateTime);
}

/// <param name="Matched">Bu çalıştırmada 09 satırıyla eşleşen hesap hareketi.</param>
/// <param name="Parsed">Eşleşmeyip banka metninden işyeri adı çıkarılan.</param>
/// <param name="Unresolved">İkisi de olmayan (açıklama olduğu gibi kategorizasyona gider).</param>
public sealed record DebitMatchResult(int Matched, int Parsed, int Unresolved);

/// <summary>
/// Banka kartı harcamalarını zenginleştirir (İP4-3d-9). Kayıt hesap hareketidir; 09 satırı yalnız bilgi verir ve
/// harcama toplamlarına girmez (<see cref="BankData.SpendingScope"/>).
/// <list type="bullet">
/// <item>Eşleşen hesap hareketine 09'un MCC'si ve işyeri adı, <c>match_source=card09</c>; 09 satırına
/// <c>matched_transaction_id</c>.</item>
/// <item>Eşleşmeyen (eski aylar, 09'u gelmeyen, belirsiz) hesap hareketinde <see cref="BankDescriptionParser"/>;
/// kalıp tutarsa işyeri adı, <c>match_source=parser</c>. Ayrıştırılmış satır sonradan 09 gelirse yükseltilir.</item>
/// <item>İşyeri bilgisi değişen satırın kategorisi (kullanıcınınki değilse) silinir, kategorizasyon yeniden karar verir.</item>
/// </list>
/// </summary>
public sealed class DebitCardMatcher(IAppDbContext db, IOptions<MatchingOptions> options)
{
    public const string DebitPurchase = "UYE_ISYERI_ISLEMLERI";

    public async Task<DebitMatchResult> MatchAsync(Guid userId, CancellationToken ct)
    {
        var accounts = await db.Accounts.Where(a => a.UserId == userId).ToDictionaryAsync(a => a.Id, a => a.HhsKod, ct);
        var accountIds = accounts.Keys.ToList();
        var pending = await db.Transactions
            .Where(t => accountIds.Contains(t.AccountId) && t.IslTur == DebitPurchase && (t.Direction == "B" || t.Direction == "A")
                        && t.MatchSource != TransactionMatchSource.Card09)
            .ToListAsync(ct);
        if (pending.Count == 0) return new(0, 0, 0);

        var cards = await db.Cards.Where(c => c.UserId == userId && c.KartTipi == "B").ToDictionaryAsync(c => c.Id, c => c.HhsKod, ct);
        var cardIds = cards.Keys.ToList();
        var window = options.Value.DebitCardWindowDays;
        var from = pending.Min(t => t.OccurredAt).AddDays(-window - 1);
        var to = pending.Max(t => t.OccurredAt).AddDays(window + 1);
        var cardRows = cardIds.Count == 0 ? [] : await db.CardTransactions
            .Where(m => cardIds.Contains(m.CardId) && m.MatchedTransactionId == null && (m.Direction == "B" || m.Direction == "A")
                        && m.Status == CardTransactionStatus.Posted && m.OccurredAt >= from && m.OccurredAt <= to)
            .ToListAsync(ct);

        // İade (A) yalnız iadeyle, harcama (B) yalnız harcamayla eşleşir.
        var pairs = new[] { "B", "A" }.SelectMany(dir => DebitCardPairing.Pair(
            pending.Where(t => t.Direction == dir).Select(t => new DebitLeg(t.Id, accounts[t.AccountId], t.Amount, t.Currency, t.OccurredAt)).ToList(),
            cardRows.Where(m => m.Direction == dir).Select(m => new DebitLeg(m.Id, cards[m.CardId], m.Amount, m.Currency, m.OccurredAt)).ToList(),
            window)).ToList();

        var byId = pending.ToDictionary(t => t.Id);
        var cardById = cardRows.ToDictionary(m => m.Id);
        var matched = new HashSet<Guid>();
        foreach (var (accountTxId, cardTxId) in pairs)
        {
            var t = byId[accountTxId];
            var m = cardById[cardTxId];
            Enrich(t, m.Mcc, m.DescriptionRaw?.Trim(), TransactionMatchSource.Card09);
            m.MatchedTransactionId = t.Id;
            matched.Add(t.Id);
        }

        var parsed = 0;
        var unresolved = 0;
        foreach (var t in pending.Where(t => !matched.Contains(t.Id)))
        {
            if (t.MatchSource == TransactionMatchSource.Parser) { parsed++; continue; }
            if (BankDescriptionParser.Parse(t.DescriptionRaw, accounts[t.AccountId]) is { } p)
            {
                Enrich(t, t.Mcc, p.Merchant, TransactionMatchSource.Parser);
                parsed++;
            }
            else unresolved++;
        }

        await db.SaveChangesAsync(ct);
        return new(matched.Count, parsed, unresolved);
    }

    private static void Enrich(Transaction t, string? mcc, string? merchant, string source)
    {
        t.Mcc = mcc;
        t.MerchantNameClean = string.IsNullOrEmpty(merchant) ? t.MerchantNameClean : Masking.Truncate(merchant, 200);
        t.MatchSource = source;
        t.RefundOfTransactionId = null; // işyeri bilgisi değişti: iade bağı yeniden kurulur (RefundMatcher)
        t.SpendingAt = null;
        if (t.CategorySource == CategorySource.User) return; // kullanıcının seçimi korunur (K6)
        (t.CategoryId, t.CategorySource, t.CategoryConfidence, t.CategoryLowConfidence, t.CategoryReason, t.MerchantId) =
            (null, null, null, false, null, null);
    }
}
