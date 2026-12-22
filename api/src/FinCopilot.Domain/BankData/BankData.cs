namespace FinCopilot.Domain.BankData;

public class Account
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid ConsentId { get; set; }
    public required string HhsKod { get; set; }
    public required string HspRef { get; set; }
    public byte[]? HspNoEnc { get; set; }
    public string? HspNoMasked { get; set; }
    public string? HspShb { get; set; }
    public string? SubeAdi { get; set; }
    public string? KisaAd { get; set; }
    public string? UrunAdi { get; set; }
    public required string ParaBirimi { get; set; }
    public string? HspTur { get; set; }
    public string? HspTip { get; set; }
    public string? HspDrm { get; set; }
    public DateTimeOffset? AcilisTrh { get; set; }
    public bool IsActive { get; set; } = true;
}

public class BalanceSnapshot
{
    public Guid Id { get; set; }
    public Guid AccountId { get; set; }
    public decimal BkyTtr { get; set; }
    public decimal? BlkTtr { get; set; }
    public required string ParaBirimi { get; set; }
    public decimal? KulKrdTtr { get; set; }
    public string? KrdDhlGstr { get; set; }
    public DateTimeOffset BkyZmn { get; set; }
    /// <summary>sync / event</summary>
    public required string Source { get; set; }
}

public class Transaction
{
    public Guid Id { get; set; }
    public Guid AccountId { get; set; }
    public required string IslNo { get; set; }
    public string? RefNo { get; set; }
    public decimal Amount { get; set; }
    public required string Currency { get; set; }
    /// <summary>B: borç, A: alacak, N: nötr.</summary>
    public required string Direction { get; set; }
    public string? IslTur { get; set; }
    public string? IslAmc { get; set; }
    public string? Kanal { get; set; }
    public string? DescriptionRaw { get; set; }
    public string? OhkMsj { get; set; }
    public string? CounterpartyName { get; set; }
    public string? CounterpartyIbanMasked { get; set; }
    public DateTimeOffset OccurredAt { get; set; }

    /// <summary>Banka kartı harcamasında eşleşen 09 satırından (2b); yoksa null.</summary>
    public string? Mcc { get; set; }
    /// <summary>İşyeri adı: 09 satırından ya da banka metni ayrıştırıcısından (İP4-3d-9).</summary>
    public string? MerchantNameClean { get; set; }
    /// <summary>İşyeri bilgisinin kaynağı: <see cref="TransactionMatchSource"/>; yoksa null.</summary>
    public string? MatchSource { get; set; }
    /// <summary>2b ile eşleşen satır işyeri sözlüğüne öğretildi (İP4-3d-9b; kullanıcının katkısı bir kez sayılsın).</summary>
    public bool DictionaryLearned { get; set; }
    /// <summary>Banka kartı iadesinin (A) orijinal banka kartı harcaması (İP4-3d-10).</summary>
    public Guid? RefundOfTransactionId { get; set; }
    /// <summary>Harcama dağılımında sayıldığı an (iadede orijinalin tarihi); null = <see cref="OccurredAt"/>.</summary>
    public DateTimeOffset? SpendingAt { get; set; }
    /// <summary>Kararda model kanıtı kullanıldıysa modelin sürümü (K6: düzeltme kaydı o anki tahmini taşır; İP4-4).</summary>
    public string? CategoryModelVersion { get; set; }

    public Guid? MerchantId { get; set; }
    public int? CategoryId { get; set; }
    public string? CategorySource { get; set; }
    public decimal? CategoryConfidence { get; set; }
    /// <summary>Kategorinin neden seçildiği (kaynak, kanıtlar), kullanıcıya ve değerlendirmeye gösterilir.</summary>
    public string? CategoryReason { get; set; }
    /// <summary>K3: kullanıcıdan onay istenir (güven &lt; 0,60 ya da liste–MCC çelişkisi; İP4-3d-8).</summary>
    public bool CategoryLowConfidence { get; set; }
    public Guid? RecurringItemId { get; set; }
    /// <summary>Kategoriyi koyan kullanıcı kuralı (İP4-6): kural silinince bu satırlar yeniden kategorize edilir. Kaynak
    /// <c>user</c> iken null ise kullanıcı bu satırı tek tek düzeltmiştir.</summary>
    public Guid? CategoryRuleId { get; set; }
}

public static class TransactionMatchSource
{
    /// <summary>Banka kartının 09 hareketiyle eşleşti.</summary>
    public const string Card09 = "card09";
    /// <summary>Kredi kartının ödeme (A) satırıyla eşleşen hesap hareketi (İP4-3d-10).</summary>
    public const string CardPayment = "cardPayment";
    /// <summary>Banka metninden ayrıştırıldı.</summary>
    public const string Parser = "parser";
}

public class Card
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid ConsentId { get; set; }
    public required string HhsKod { get; set; }
    public required string KartRef { get; set; }
    public string? SonNo { get; set; }
    public required string KartTipi { get; set; }
    public string? AltKartTipi { get; set; }
    public string? KartFormu { get; set; }
    public string? KartTuru { get; set; }
    public string? KartStatu { get; set; }
    public string? KartSema { get; set; }
    public string? UrunAdi { get; set; }
    public bool IsActive { get; set; } = true;
    /// <summary>
    /// D6: -1 dönemi (kapanmış son ekstre / banka kartında önceki ay) en son hangi kesim tarihiyle çekildi. Zamanlı senkron
    /// -1'i yalnız bundan yeni bir kesim olunca, bir kez çeker.
    /// </summary>
    public DateOnly? LastClosedPeriodEnd { get; set; }

    // Son kart detayının (08) güncel değerleri (İP5-3; ekstresi olmayan yeni kartta da): kart önerisi bunları kullanır.
    public decimal? CreditLimit { get; set; }
    /// <summary>08 <c>kullanilabilirLimit</c>: bankanın provizyonları düşmüş olması beklenir (doğrulanmalı).</summary>
    public decimal? AvailableLimit { get; set; }
    /// <summary>08 <c>donemIciHareketToplami</c>, ham işaretiyle (borç eksi).</summary>
    public decimal? PeriodMovementTotal { get; set; }
    public DateOnly? NextStatementDate { get; set; }
    public DateOnly? NextDueDate { get; set; }
    public DateTimeOffset? DetailFetchedAt { get; set; }
}

public class CardStatement
{
    public Guid Id { get; set; }
    public Guid CardId { get; set; }
    public DateOnly StatementDate { get; set; }
    public DateOnly DueDate { get; set; }
    public decimal PeriodDebt { get; set; }
    public decimal MinPayment { get; set; }
    /// <summary>Ekstreden ödenmeden kalan (08 `kalanEkstreBorcu`); kısmi ödemede &lt; <see cref="PeriodDebt"/>.</summary>
    public decimal? RemainingDebt { get; set; }
    public decimal? RemainingMinPayment { get; set; }
    /// <summary>08 `sonrakiHesapKesimTarihi` / `sonrakiSonOdemeTarihi`: bankanın verdiği sonraki döngü.</summary>
    public DateOnly? NextStatementDate { get; set; }
    public DateOnly? NextDueDate { get; set; }
    /// <summary>08 `kalanToplamTaksitTutari`: dönem içi + ileriki dönem taksitleri.</summary>
    public decimal? RemainingInstallments { get; set; }
    public decimal? CreditLimit { get; set; }
    public decimal? UsedLimit { get; set; }
    public decimal? CashLimit { get; set; }
    public decimal? UsedCashLimit { get; set; }
    public required string Currency { get; set; }
    /// <summary>Kaynak: <see cref="CardStatementSource"/> (08 kart detayı ya da 09 dönem zarfı).</summary>
    public string Source { get; set; } = CardStatementSource.Detail;
    public DateTimeOffset FetchedAt { get; set; }
}

public static class CardStatementSource
{
    public const string Detail = "08";
    public const string Movements = "09";
}

/// <summary>08 `donemTaksitTutarBilgisi` (D7): ileriki <see cref="DonemDegeri"/> dönemine yansıyacak taksit toplamı.</summary>
public class CardInstallmentSchedule
{
    public Guid Id { get; set; }
    public Guid CardId { get; set; }
    /// <summary>1…18: kaç ekstre sonra.</summary>
    public int DonemDegeri { get; set; }
    public decimal Amount { get; set; }
    public required string Currency { get; set; }
    public DateTimeOffset FetchedAt { get; set; }
}

public class CardTransaction
{
    public Guid Id { get; set; }
    public Guid CardId { get; set; }
    public required string IslemNo { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public decimal Amount { get; set; }
    public required string Currency { get; set; }
    /// <summary>B: harcama, A: iade / ödeme, N: nötr.</summary>
    public required string Direction { get; set; }
    /// <summary>Toplam taksit sayısı (taksitsizde 1). Taksitlide <see cref="Amount"/> o dönemin taksiti.</summary>
    public int InstallmentCount { get; set; } = 1;
    public int? InstallmentPeriod { get; set; }
    public decimal? TotalInstallmentAmount { get; set; }
    /// <summary>Alışverişte yalnız işyeri adı, diğerlerinde bankanın açıklaması (Tablo 25).</summary>
    public string? DescriptionRaw { get; set; }
    public string? Mcc { get; set; }
    public decimal? OrigAmount { get; set; }
    public string? OrigCurrency { get; set; }
    /// <summary>Hangi dönem sorgusundan geldiği (son görüldüğü); 99 provizyon.</summary>
    public int? DonemDegeri { get; set; }

    public bool IsProvisional { get; set; }
    /// <summary><see cref="CardTransactionStatus"/>; toplamlara posted + pending girer.</summary>
    public string Status { get; set; } = CardTransactionStatus.Posted;
    /// <summary>Provizyonun 99 sorgusunda en son görüldüğü an; iptal kararı buna göre (D1).</summary>
    public DateTimeOffset? LastSeenInProvisionAt { get; set; }
    /// <summary>Numarası değişerek kesinleşen provizyonda kesin satır (D1).</summary>
    public Guid? SettledByCardTransactionId { get; set; }
    /// <summary>Eşleştiği hesap hareketi: banka kartı 09 satırında harcama (2b), kredi kartı ödeme satırında (A)
    /// hesaptaki ödeme (İP4-3d-10).</summary>
    public Guid? MatchedTransactionId { get; set; }
    /// <summary>İadenin orijinal alışverişi (taksitliyse ilk taksit satırı; İP4-3d-10).</summary>
    public Guid? RefundOfCardTransactionId { get; set; }
    /// <summary>Taksit satırının (2. taksit ve sonrası) bağlı olduğu ilk taksit satırı; kategori ondan gelir.</summary>
    public Guid? InstallmentOfCardTransactionId { get; set; }
    /// <summary>Harcama dağılımında sayıldığı an: eşleşen iadede orijinal alışverişin tarihi (o dönemin neti düşer).
    /// Null = <see cref="OccurredAt"/>. Nakit akışı ve bakiye her zaman <see cref="OccurredAt"/>'i kullanır.</summary>
    public DateTimeOffset? SpendingAt { get; set; }
    /// <summary>Kararda model kanıtı kullanıldıysa modelin sürümü (K6; İP4-4).</summary>
    public string? CategoryModelVersion { get; set; }

    public Guid? MerchantId { get; set; }
    public int? CategoryId { get; set; }
    public string? CategorySource { get; set; }
    public decimal? CategoryConfidence { get; set; }
    public string? CategoryReason { get; set; }
    /// <summary>K3: kullanıcıdan onay istenir (güven &lt; 0,60 ya da liste–MCC çelişkisi; İP4-3d-8).</summary>
    public bool CategoryLowConfidence { get; set; }
    public Guid? RecurringItemId { get; set; }
    /// <summary>Kategoriyi koyan kullanıcı kuralı (İP4-6): kural silinince bu satırlar yeniden kategorize edilir. Kaynak
    /// <c>user</c> iken null ise kullanıcı bu satırı tek tek düzeltmiştir.</summary>
    public Guid? CategoryRuleId { get; set; }
}

/// <summary>Kart hareketi durumu (D1). Normal hareket posted; provizyon pending → settled (başka satırla) / cancelled.</summary>
public static class CardTransactionStatus
{
    public const string Posted = "posted";
    public const string Pending = "pending";
    public const string Settled = "settled";
    public const string Cancelled = "cancelled";

    /// <summary>Toplamlara, limite ve tahmine girenler.</summary>
    public static readonly string[] Counted = [Posted, Pending];
}

public class Installment
{
    public Guid Id { get; set; }
    public Guid CardTransactionId { get; set; }
    public Guid CardId { get; set; }
    public int InstallmentNo { get; set; }
    public int TotalInstallments { get; set; }
    public decimal Amount { get; set; }
    /// <summary>Taksitin düştüğü ay (ayın 1'i).</summary>
    public DateOnly DueMonth { get; set; }
    /// <summary>Alışveriş iade edildiği için yansımayacak taksit (İP4-3d-10); tahmine girmez.</summary>
    public bool IsCancelled { get; set; }
}
