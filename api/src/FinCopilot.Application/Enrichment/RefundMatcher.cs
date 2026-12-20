using System.Text.RegularExpressions;
using FinCopilot.Application.Abstractions;
using FinCopilot.Domain.BankData;
using FinCopilot.Domain.Enrichment;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FinCopilot.Application.Enrichment;

/// <summary>Eşleştirmeye giren kart satırı özeti.</summary>
/// <param name="Total">Alışverişte toplam tutar (taksitliyse <c>toplamTaksitTutari</c>).</param>
/// <param name="Refunded">Alışverişe daha önce bağlanmış iadelerin toplamı.</param>
public sealed record RefundLeg(Guid Id, Guid CardId, string Merchant, decimal Total, string Currency, DateTimeOffset OccurredAt,
    decimal Refunded = 0);

/// <summary>
/// İade ↔ orijinal alışveriş (İP4-3d-10, karar 20.12.2026; pencere D4 90 gün). Saf fonksiyon.
/// <list type="bullet">
/// <item>Aynı kart, aynı normalize işyeri adı (iade sözcükleri atılır), aynı para birimi, alışveriş iadeden en çok
/// pencere kadar önce.</item>
/// <item>Tutar ≤ kalan (toplam − önceki iadeler): kısmi iadelerin toplamı orijinali aşamaz.</item>
/// <item>Birden çok aday: en yakın tarihli alışveriş; aynı anda iki aday → eşleşme yok (iade "iade" kalır).</item>
/// <item>İadeler tarih sırasıyla işlenir; her eşleşme kalanı düşürür.</item>
/// </list>
/// </summary>
public static class RefundPairing
{
    private static readonly Regex RefundWords = new(@"\b(?:IADE|IADESI|IPTAL|IPTALI)\b", RegexOptions.Compiled);

    /// <summary>Karşılaştırma anahtarı: normalize ad, iade sözcükleri atılmış.</summary>
    public static string Key(string? description) =>
        Regex.Replace(RefundWords.Replace(DescriptionNormalizer.Normalize(description), " "), @"\s+", " ").Trim();

    public static IReadOnlyList<(Guid RefundId, Guid PurchaseId)> Pair(
        IReadOnlyCollection<RefundLeg> refunds, IReadOnlyCollection<RefundLeg> purchases, int windowDays)
    {
        var remaining = purchases.ToDictionary(p => p.Id, p => p.Total - p.Refunded);
        var pairs = new List<(Guid, Guid)>();
        foreach (var r in refunds.OrderBy(r => r.OccurredAt))
        {
            var candidates = purchases
                .Where(p => p.CardId == r.CardId && p.Currency == r.Currency && p.Merchant.Length > 0 && p.Merchant == r.Merchant
                            && p.OccurredAt <= r.OccurredAt && p.OccurredAt >= r.OccurredAt.AddDays(-windowDays)
                            && remaining[p.Id] >= r.Total)
                .ToList();
            if (candidates.Count == 0) continue;
            var latest = candidates.Max(p => p.OccurredAt);
            var best = candidates.Where(p => p.OccurredAt == latest).ToList();
            if (best.Count > 1) continue;
            remaining[best[0].Id] -= r.Total;
            pairs.Add((r.Id, best[0].Id));
        }
        return pairs;
    }
}

/// <param name="Matched">Bu çalıştırmada orijinaline bağlanan iade.</param>
/// <param name="Unmatched">Bağlanamayan iade ("iade" kategorisi kalır, gelir toplamına girmez).</param>
/// <param name="CancelledInstallments">Tam iade edilen taksitli alışverişin iptal edilen gelecek taksitleri.</param>
public sealed record RefundMatchResult(int Matched, int Unmatched, int CancelledInstallments);

/// <summary>
/// Kredi kartı iadelerini orijinal alışverişe bağlar (<see cref="RefundPairing"/>).
/// <list type="bullet">
/// <item>İade satırına <c>refund_of_card_transaction_id</c> ve <c>spending_at</c> = orijinalin tarihi: harcama
/// dağılımında orijinalin döneminin neti düşer, ay eksiye inmez; nakit akışı iadeyi kendi tarihinde sayar.</item>
/// <item>Kategori orijinalinkidir: kullanıcınınki değilse silinir, <see cref="RuleCategorizer"/> orijinalden kopyalar.</item>
/// <item>Taksitli alışverişte iadeler yansımış taksitlerin toplamına ulaştıysa (tam iade) gelecek taksitler
/// (<c>installments</c>) iptal edilir; tahmine girmez. Önce <see cref="InstallmentLinker"/> çalışır.</item>
/// <item>Banka kartı iadesi hesap hareketidir (<c>UYE_ISYERI_ISLEMLERI</c>, A): aynı hesaptaki banka kartı harcamasına
/// aynı kurallarla bağlanır (<c>transactions.refund_of_transaction_id</c>); işyeri adı 2b'den ya da ayrıştırıcıdan
/// (önce <see cref="DebitCardMatcher"/>). 09'daki iade satırı ayrıca sayılmaz.</item>
/// </list>
/// </summary>
public sealed class RefundMatcher(IAppDbContext db, IOptions<MatchingOptions> options)
{
    public async Task<RefundMatchResult> MatchAsync(Guid userId, CancellationToken ct)
    {
        var card = await MatchCardsAsync(userId, ct);
        var (matched, unmatched) = await MatchDebitAsync(userId, ct);
        await db.SaveChangesAsync(ct);
        return new(card.Matched + matched, card.Unmatched + unmatched, card.CancelledInstallments);
    }

    private async Task<(int Matched, int Unmatched)> MatchDebitAsync(Guid userId, CancellationToken ct)
    {
        var accountIds = await db.Accounts.Where(a => a.UserId == userId).Select(a => a.Id).ToListAsync(ct);
        var refunds = await db.Transactions
            .Where(t => accountIds.Contains(t.AccountId) && t.IslTur == DebitCardMatcher.DebitPurchase && t.Direction == "A"
                        && t.RefundOfTransactionId == null)
            .ToListAsync(ct);
        if (refunds.Count == 0) return (0, 0);

        var window = options.Value.RefundWindowDays;
        var from = refunds.Min(t => t.OccurredAt).AddDays(-window - 1);
        var to = refunds.Max(t => t.OccurredAt);
        var purchases = await db.Transactions
            .Where(t => accountIds.Contains(t.AccountId) && t.IslTur == DebitCardMatcher.DebitPurchase && t.Direction == "B"
                        && t.OccurredAt >= from && t.OccurredAt <= to)
            .ToListAsync(ct);
        var purchaseIds = purchases.Select(p => p.Id).ToList();
        var refunded = await db.Transactions
            .Where(t => t.RefundOfTransactionId != null && purchaseIds.Contains(t.RefundOfTransactionId.Value))
            .GroupBy(t => t.RefundOfTransactionId!.Value)
            .Select(g => new { Id = g.Key, Sum = g.Sum(t => t.Amount) })
            .ToDictionaryAsync(x => x.Id, x => x.Sum, ct);

        // Hesap = kart (banka kartı bağlı olduğu hesaptan harcar): CardId yerine AccountId.
        var pairs = RefundPairing.Pair(
            refunds.Select(t => new RefundLeg(t.Id, t.AccountId, RefundPairing.Key(t.MerchantNameClean ?? t.DescriptionRaw), t.Amount, t.Currency, t.OccurredAt)).ToList(),
            purchases.Select(p => new RefundLeg(p.Id, p.AccountId, RefundPairing.Key(p.MerchantNameClean ?? p.DescriptionRaw), p.Amount,
                p.Currency, p.OccurredAt, refunded.GetValueOrDefault(p.Id))).ToList(),
            window);
        var refundById = refunds.ToDictionary(t => t.Id);
        var purchaseById = purchases.ToDictionary(p => p.Id);
        foreach (var (refundId, purchaseId) in pairs)
        {
            var r = refundById[refundId];
            var p = purchaseById[purchaseId];
            r.RefundOfTransactionId = p.Id;
            r.SpendingAt = p.SpendingAt ?? p.OccurredAt;
            if (r.CategorySource != CategorySource.User)
                (r.CategoryId, r.CategorySource, r.CategoryConfidence, r.CategoryLowConfidence, r.CategoryReason, r.MerchantId) =
                    (null, null, null, false, null, null);
        }
        return (pairs.Count, refunds.Count - pairs.Count);
    }

    private async Task<RefundMatchResult> MatchCardsAsync(Guid userId, CancellationToken ct)
    {
        var cardIds = await db.Cards.Where(c => c.UserId == userId && c.KartTipi != "B").Select(c => c.Id).ToListAsync(ct);
        var refunds = (await db.CardTransactions
                .Where(m => cardIds.Contains(m.CardId) && m.Direction == "A" && m.RefundOfCardTransactionId == null
                            && m.MatchedTransactionId == null && m.Status == CardTransactionStatus.Posted)
                .ToListAsync(ct))
            .Where(m => !MovementTypeClassifier.HasPaymentWord(DescriptionNormalizer.Normalize(m.DescriptionRaw))).ToList();
        if (refunds.Count == 0) return new(0, 0, 0);

        var window = options.Value.RefundWindowDays;
        var from = refunds.Min(m => m.OccurredAt).AddDays(-window - 1);
        var to = refunds.Max(m => m.OccurredAt);
        var counted = CardTransactionStatus.Counted;
        var purchases = await db.CardTransactions
            .Where(m => cardIds.Contains(m.CardId) && m.Direction == "B" && counted.Contains(m.Status)
                        && m.InstallmentOfCardTransactionId == null && (m.InstallmentPeriod == null || m.InstallmentPeriod == 1)
                        && m.OccurredAt >= from && m.OccurredAt <= to)
            .ToListAsync(ct);
        var purchaseIds = purchases.Select(p => p.Id).ToList();
        var refunded = await db.CardTransactions
            .Where(m => m.RefundOfCardTransactionId != null && purchaseIds.Contains(m.RefundOfCardTransactionId.Value))
            .GroupBy(m => m.RefundOfCardTransactionId!.Value)
            .Select(g => new { Id = g.Key, Sum = g.Sum(m => m.Amount) })
            .ToDictionaryAsync(x => x.Id, x => x.Sum, ct);

        var pairs = RefundPairing.Pair(
            refunds.Select(m => new RefundLeg(m.Id, m.CardId, RefundPairing.Key(m.DescriptionRaw), m.Amount, m.Currency, m.OccurredAt)).ToList(),
            purchases.Select(p => new RefundLeg(p.Id, p.CardId, RefundPairing.Key(p.DescriptionRaw), p.TotalInstallmentAmount ?? p.Amount,
                p.Currency, p.OccurredAt, refunded.GetValueOrDefault(p.Id))).ToList(),
            window);

        var refundById = refunds.ToDictionary(m => m.Id);
        var purchaseById = purchases.ToDictionary(p => p.Id);
        foreach (var (refundId, purchaseId) in pairs)
        {
            var r = refundById[refundId];
            var p = purchaseById[purchaseId];
            r.RefundOfCardTransactionId = p.Id;
            r.SpendingAt = p.SpendingAt ?? p.OccurredAt;
            if (r.CategorySource != CategorySource.User)
                (r.CategoryId, r.CategorySource, r.CategoryConfidence, r.CategoryLowConfidence, r.CategoryReason, r.MerchantId) =
                    (null, null, null, false, null, null);
            refunded[p.Id] = refunded.GetValueOrDefault(p.Id) + r.Amount;
        }

        var cancelled = 0;
        foreach (var p in pairs.Select(x => purchaseById[x.PurchaseId]).Where(p => p.InstallmentCount > 1).DistinctBy(p => p.Id))
            cancelled += await CancelRemainingInstallmentsAsync(p, refunded[p.Id], ct);
        return new(pairs.Count, refunds.Count - pairs.Count, cancelled);
    }

    /// <summary>İadeler yansımış taksitlerin toplamına ulaştıysa (tam iade) sonraki taksitler iptal.</summary>
    private async Task<int> CancelRemainingInstallmentsAsync(CardTransaction purchase, decimal refunded, CancellationToken ct)
    {
        var lines = await db.CardTransactions
            .Where(m => m.InstallmentOfCardTransactionId == purchase.Id && m.Direction == "B")
            .Select(m => new { m.Amount, m.InstallmentPeriod }).ToListAsync(ct);
        var posted = purchase.Amount + lines.Sum(l => l.Amount);
        if (refunded < posted) return 0; // kısmi iade: banka taksitleri yeniden hesaplar, 08 gösterir
        var lastPosted = lines.Select(l => l.InstallmentPeriod ?? 1).Append(purchase.InstallmentPeriod ?? 1).Max();
        var future = await db.Installments
            .Where(i => i.CardTransactionId == purchase.Id && i.InstallmentNo > lastPosted && !i.IsCancelled)
            .ToListAsync(ct);
        foreach (var i in future) i.IsCancelled = true;
        return future.Count;
    }
}
