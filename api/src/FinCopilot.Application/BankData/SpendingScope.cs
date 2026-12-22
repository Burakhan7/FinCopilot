using FinCopilot.Application.Abstractions;
using FinCopilot.Domain.BankData;
using FinCopilot.Domain.Enrichment;

namespace FinCopilot.Application.BankData;

/// <summary>
/// Toplamlara, harcama dağılımına ve son işlemlere giren hareketlerin tek tanımı (çift sayım olmasın diye).
/// <list type="bullet">
/// <item>Hesap hareketlerinin hepsi: banka kartı harcamasının kaydı hesaptaki <c>UYE_ISYERI_ISLEMLERI</c> satırıdır (2b).</item>
/// <item>Kart hareketlerinden yalnız kredi/ön ödemeli kartınkiler; banka kartı 09 satırı yalnız bilgi kaynağıdır.
/// Kesinleşmiş provizyon (yerine kesin satır geldi) ve iptal edilen provizyon girmez (D1).</item>
/// </list>
/// Harcama, gelir ve düzenli kalem adayları bu iki kümenin üstüne tanımlıdır (<see cref="Expenses"/>, <see cref="Income"/>,
/// <see cref="RecurringCandidateCardRows"/>); nakit akışı ve bakiye hareketlerin kendi tarihini kullanır.
/// </summary>
public static class SpendingScope
{
    public static IQueryable<Transaction> AccountRows(IAppDbContext db, Guid userId) =>
        from t in db.Transactions
        join a in db.Accounts on t.AccountId equals a.Id
        where a.UserId == userId && a.IsActive
        select t;

    public static IQueryable<CardTransaction> CardRows(IAppDbContext db, Guid userId) =>
        from m in db.CardTransactions
        join c in db.Cards on m.CardId equals c.Id
        where c.UserId == userId && c.IsActive && c.KartTipi != "B"
              && m.Status != CardTransactionStatus.Settled && m.Status != CardTransactionStatus.Cancelled
        select m;

    /// <summary>Transfer niteliğindeki kategoriler (kendi hesapları arası, KK ödemesi, kişiye/kişiden transfer…).</summary>
    private static readonly List<int> TransferCategoryIds = CategoryCatalog.All.Where(c => c.IsTransfer).Select(c => c.Id).ToList();

    private static readonly int RefundCategoryId = CategoryCatalog.IdOf("iade");

    /// <summary>
    /// Harcama dağılımının satırları (İP4-3d-10, karar 20.12.2026): giden (B) hesap ve kart hareketleri, transfer
    /// kategorileri hariç (KK ödemesi, kendi hesapları arası…; kategorisiz satırlar dahil, D12). Taksitte her dönemin
    /// taksiti kendi ayında. Orijinaline bağlanan iade eksi tutarla, orijinal alışverişin kategorisinde ve tarihinde
    /// (<c>spending_at</c>): o dönemin neti düşer. Eşleşmeyen iade burada yok.
    /// </summary>
    public static IQueryable<SpendingEntry> Expenses(IAppDbContext db, Guid userId) =>
        (from t in AccountRows(db, userId)
         where (t.Direction == "B" || t.RefundOfTransactionId != null)
               && (t.CategoryId == null || !TransferCategoryIds.Contains(t.CategoryId.Value))
         select new SpendingEntry
         {
             Id = t.Id, Source = "account", CategoryId = t.CategoryId, Amount = t.Direction == "B" ? t.Amount : -t.Amount,
             Currency = t.Currency, At = t.SpendingAt ?? t.OccurredAt, IsRefund = t.Direction == "A",
             MerchantId = t.MerchantId, MerchantName = t.MerchantNameClean ?? t.CounterpartyName ?? t.DescriptionRaw,
             HhsKod = db.Accounts.Where(a => a.Id == t.AccountId).Select(a => a.HhsKod).First(),
             IsPending = false, LowConfidence = t.CategoryLowConfidence,
         })
        .Concat(
            from m in CardRows(db, userId)
            where (m.Direction == "B" || m.RefundOfCardTransactionId != null)
                  && (m.CategoryId == null || !TransferCategoryIds.Contains(m.CategoryId.Value))
            select new SpendingEntry
            {
                Id = m.Id, Source = "card", CategoryId = m.CategoryId, Amount = m.Direction == "B" ? m.Amount : -m.Amount,
                Currency = m.Currency, At = m.SpendingAt ?? m.OccurredAt, IsRefund = m.Direction == "A",
                MerchantId = m.MerchantId, MerchantName = m.DescriptionRaw,
                HhsKod = db.Cards.Where(c => c.Id == m.CardId).Select(c => c.HhsKod).First(),
                IsPending = m.Status == CardTransactionStatus.Pending, LowConfidence = m.CategoryLowConfidence,
            });

    /// <summary>
    /// <see cref="Expenses"/>'in satır bazındaki karşılığı (işlem listesinde "harcamaya giren tutar"): giden ya da
    /// orijinaline bağlı iade, transfer kategorisi değil. İki tanım aynı kalmalı (test: liste toplamı = dağılım toplamı).
    /// </summary>
    public static decimal? SpendingAmountOf(string direction, bool linkedRefund, int? categoryId, decimal amount) =>
        (direction == "B" || linkedRefund) && (categoryId is null || !TransferCategoryIds.Contains(categoryId.Value))
            ? (direction == "B" ? amount : -amount)
            : null;

    public static bool IsTransferCategory(int? categoryId) => categoryId is { } c && TransferCategoryIds.Contains(c);

    /// <summary>
    /// Gelir özetinin satırları: gelen (A) hesap hareketleri, transfer kategorileri ve "iade" hariç. Kart alacakları
    /// gelir değildir (ödeme transfer, iade harcamadan düşer); banka kartı iadesi de (hesapta A). Eşleşmeyen iade ayrı
    /// (<see cref="UnmatchedRefunds"/>, <see cref="UnmatchedDebitRefunds"/>).
    /// </summary>
    public static IQueryable<Transaction> Income(IAppDbContext db, Guid userId) =>
        from t in AccountRows(db, userId)
        where t.Direction == "A" && t.IslTur != DebitRefundIslTur && (t.CategoryId == null
              || (!TransferCategoryIds.Contains(t.CategoryId.Value) && t.CategoryId != RefundCategoryId))
        select t;

    /// <summary>Hesaptaki banka kartı iadesinin <c>islTur</c>'u (harcamayla aynı; doğrulanmalı).</summary>
    private const string DebitRefundIslTur = "UYE_ISYERI_ISLEMLERI";

    /// <summary>Orijinaline bağlanamayan banka kartı iadeleri (hesap hareketi): gelir değil, ayrı gösterilir.</summary>
    public static IQueryable<Transaction> UnmatchedDebitRefunds(IAppDbContext db, Guid userId) =>
        from t in AccountRows(db, userId)
        where t.Direction == "A" && t.IslTur == DebitRefundIslTur && t.RefundOfTransactionId == null
        select t;

    /// <summary>Orijinaline bağlanamayan kart iadeleri ("iade"): gelir toplamına girmez, ayrı satırda gösterilir.</summary>
    public static IQueryable<CardTransaction> UnmatchedRefunds(IAppDbContext db, Guid userId) =>
        from m in CardRows(db, userId)
        where m.Direction == "A" && m.RefundOfCardTransactionId == null && m.CategoryId == RefundCategoryId
        select m;

    /// <summary>
    /// Düzenli kalem tespitine (İP4-5) giren kart hareketleri: kesin (provizyon değil, D1) alışverişler; iade,
    /// ödeme ve taksit satırları girmez (taksit zaten planda).
    /// </summary>
    public static IQueryable<CardTransaction> RecurringCandidateCardRows(IAppDbContext db, Guid userId) =>
        from m in CardRows(db, userId)
        where m.Direction == "B" && m.Status == CardTransactionStatus.Posted && m.InstallmentCount <= 1
        select m;
}

/// <summary>Harcama dağılımının bir satırı (EF birleşimi için özellik atamalı).</summary>
public sealed record SpendingEntry
{
    public Guid Id { get; init; }
    /// <summary>"account" ya da "card".</summary>
    public string Source { get; init; } = "";
    public int? CategoryId { get; init; }
    /// <summary>Harcama artı; orijinaline bağlı iade eksi.</summary>
    public decimal Amount { get; init; }
    public string Currency { get; init; } = "";
    /// <summary>Dağılımda sayıldığı an (iadede orijinalin tarihi).</summary>
    public DateTimeOffset At { get; init; }
    public bool IsRefund { get; init; }
    public Guid? MerchantId { get; init; }
    /// <summary>İşyeri listesinde yoksa gruplama adı: temiz işyeri adı, karşı taraf ya da banka metni.</summary>
    public string? MerchantName { get; init; }
    public string HhsKod { get; init; } = "";
    /// <summary>Kesinleşmemiş provizyon (D1).</summary>
    public bool IsPending { get; init; }
    public bool LowConfidence { get; init; }
}
