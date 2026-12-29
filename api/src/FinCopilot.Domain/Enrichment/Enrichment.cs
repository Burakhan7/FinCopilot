namespace FinCopilot.Domain.Enrichment;

public class Category
{
    public int Id { get; set; }
    public required string Slug { get; set; }
    public required string NameTr { get; set; }
    public int? ParentId { get; set; }
    public string? Icon { get; set; }
    public bool IsIncome { get; set; }

    /// <summary>
    /// Para kullanıcının kendi varlıkları arasında ya da başka bir kalemde zaten sayılan yere gidiyor
    /// (kendi hesapları arası, kart borcu ödemesi, kişilere giden/gelen transfer): harcama/gelir dağılımına girmez.
    /// </summary>
    public bool IsTransfer { get; set; }
    public int SortOrder { get; set; }
}

/// <summary>İşlem kategorisinin hangi aşamada belirlendiği (<c>category_source</c>).</summary>
public static class CategorySource
{
    /// <summary>Kesin kural (kendi hesapları arası vb.).</summary>
    public const string Rule = "rule";
    /// <summary>Kullanıcı düzeltmesi ya da kullanıcı kuralı; hiçbir aşama ezmez.</summary>
    public const string User = "user";
    public const string IslAmc = "islAmc";
    public const string IslTur = "islTur";
    /// <summary>İşyeri eşleştirme (<see cref="MerchantAlias"/>).</summary>
    public const string Alias = "alias";
    /// <summary>Anlamı kesin MCC (<c>mcc_categories.is_precise</c>).</summary>
    public const string Mcc = "mcc";
    /// <summary>Çözücünün birleştirdiği karar (liste, MCC, model; İP4-3d-8).</summary>
    public const string Fusion = "fusion";
    /// <summary>Eşleştirme: KK ödemesi, iade (orijinalin kategorisi), taksit (ilk taksitin kategorisi); İP4-3d-10.</summary>
    public const string Match = "match";
    public const string Ml = "ml";
}

public class Merchant
{
    public Guid Id { get; set; }
    public required string CanonicalName { get; set; }
    public required string DisplayName { get; set; }
    public string? LogoUrl { get; set; }
    public int? DefaultCategoryId { get; set; }

    public List<MerchantAlias> Aliases { get; set; } = [];
}

public class MerchantAlias
{
    public Guid Id { get; set; }
    public Guid MerchantId { get; set; }
    public required string Pattern { get; set; }
    /// <summary>exact / prefix / regex</summary>
    public required string PatternType { get; set; }
    /// <summary>seed / ml / llm / user</summary>
    public required string Source { get; set; }

    /// <summary>
    /// Bu kalıba özel kategori; boşsa işyerinin varsayılanı. Örn. BILETIX genelde eğlence, "BILETIX * ULASIM" ulaşım.
    /// LLM sonucu önbelleğe alınırken kategori de burada tutulur.
    /// </summary>
    public int? CategoryId { get; set; }
}

/// <summary>Kullanıcının "bu işyerinin hepsine uygula" dediği kural; kategorizasyonda kesin kurallardan sonra ilk sırada.</summary>
public class UserCategoryRule
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    /// <summary>İşyeri kimliği varsa "m:{merchantId}", yoksa normalize karşı taraf/açıklama anahtarı.</summary>
    public required string MatchKey { get; set; }
    public int CategoryId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>
/// Kullanıcının kategori düzeltmesi. Federe öğrenmenin (İP7) eğitim verisidir: her satır modelin girdilerini ve
/// düzeltme anındaki tahmini taşır, kullanıcı bazında bölümlenir (her kullanıcı bir istemci). Veri minimizasyonu:
/// ham açıklama değil normalize hâli saklanır, kişi adları maskelenir; IBAN/TCKN yok.
/// </summary>
public class CategoryCorrection
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    /// <summary>account / card</summary>
    public required string TransactionKind { get; set; }
    public Guid TransactionId { get; set; }

    // Düzeltme anındaki tahmin
    public int? OldCategoryId { get; set; }
    public string? OldSource { get; set; }
    public decimal? OldConfidence { get; set; }
    public string? ModelVersion { get; set; }

    public int NewCategoryId { get; set; }
    /// <summary>Kullanıcı "bu işyerinin hepsine uygula" dedi mi.</summary>
    public bool AppliedToMerchant { get; set; }

    // Modelin girdileri (ai-service /categorize ile aynı özellikler)
    public required string DescriptionNormalized { get; set; }
    public string? CounterpartyKey { get; set; }
    public string? IslTur { get; set; }
    public string? IslAmc { get; set; }
    /// <summary>B / A</summary>
    public required string Direction { get; set; }
    public string? Kanal { get; set; }
    public decimal Amount { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

public class RecurringItem
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    /// <summary><see cref="RecurringTypes"/>: subscription / rent / dues / salary / bill / loan / transfer_in / transfer_out / other</summary>
    public required string Type { get; set; }
    public required string Name { get; set; }
    /// <summary>Gruplama anahtarı (kullanıcı içinde tekil): işyeri, maskeli IBAN, karşı taraf ya da açıklama + yön.</summary>
    public string? CounterpartyKey { get; set; }
    public Guid? MerchantId { get; set; }
    /// <summary>B: gider, A: gelir (tahminde yönü belirler).</summary>
    public string Direction { get; set; } = "B";
    /// <summary>Beklenen tutar: bugünkü seviyenin son 3 işleminin medyanı (değişken tutarda son 3'ün medyanı).</summary>
    public decimal ExpectedAmount { get; set; }
    /// <summary>Tahminde kullanılan tutar: sabitte beklenen; değişkende gelir son 3'ün en düşüğü, gider en yükseği.</summary>
    public decimal ForecastAmount { get; set; }
    /// <summary>Kesir (0,15 = %15).</summary>
    public decimal AmountTolerance { get; set; }
    /// <summary>Son 6 işlemin değişim katsayısı eşiği aştı: seviye değişimi ve fiyat artışı çalışmaz.</summary>
    public bool AmountVariable { get; set; }
    /// <summary>Son seviye değişiminden önceki seviye; <see cref="AmountChangedAt"/> yeni seviyenin ilk işlemi.</summary>
    public decimal? PreviousAmount { get; set; }
    public DateTimeOffset? AmountChangedAt { get; set; }
    /// <summary>Abonelikte son tutar önceki seviyeden %5'ten fazla yüksek (İP5 uyarısı).</summary>
    public bool PriceIncrease { get; set; }
    public int PeriodDays { get; set; }
    public int? DayOfMonth { get; set; }
    public int Occurrences { get; set; }
    public DateTimeOffset? LastSeenAt { get; set; }
    public DateOnly? NextExpectedDate { get; set; }
    /// <summary>suggested / confirmed / rejected / manual (kullanıcının kararı; tespit değiştirmez)</summary>
    public required string Status { get; set; }
    /// <summary><see cref="RecurringActivity"/>: active / overdue / inactive (gözleme göre; tespit her çalışmada günceller)</summary>
    public string Activity { get; set; } = RecurringActivity.Active;
    /// <summary>islAmc / pattern / manual</summary>
    public required string Source { get; set; }

    // Kullanıcının düzelttiği alanlar (İP4-6): tespit ezmez; tutar düzeltilmişse seviye değişimi çalışmaz.
    public bool AmountUserSet { get; set; }
    public bool NameUserSet { get; set; }
    public bool TypeUserSet { get; set; }
}

public static class RecurringTypes
{
    public const string Subscription = "subscription", Rent = "rent", Dues = "dues", Salary = "salary", Bill = "bill",
        Loan = "loan", TransferIn = "transfer_in", TransferOut = "transfer_out";

    /// <summary>
    /// D19 (29.12.2026): düzenli giden "kendi hesapları arası" aktarım. Yalnız karşı bacağı bağlı bir hesapta görünmüyorsa nakit akışına
    /// gider olarak girer (para gördüğümüz hesaplardan çıkıyor); iki bacak da bizdeyse toplam değişmez, sayılmaz. Kategori ve harcama
    /// dağılımı değişmez. Kalemin adı <see cref="RecurringNames.OwnTransfer"/>.
    /// </summary>
    public const string OwnTransfer = "own_transfer";

    /// <summary>
    /// D22 (30.12.2026): vergi ve SGK (Bağ-Kur primi, geçici vergi). Yalnız <c>islTur</c> VERGI_ODEMESI / SGK_ODEMESI'den;
    /// tutar değişse de tarihler düzenliyse kalem olur (tutar tutarlılığı tespit ölçütü değil), beklenen değişken tutar kuralıyla.
    /// </summary>
    public const string Tax = "tax";

    public const string Other = "other";

    public static readonly IReadOnlyList<string> All =
        [Subscription, Rent, Dues, Salary, Bill, Loan, TransferIn, TransferOut, OwnTransfer, Tax, Other];
}

/// <summary>Tespitin koyduğu sabit kalem adları.</summary>
public static class RecurringNames
{
    /// <summary>Kendi hesabına aktarım (D19; karşı taraf kullanıcının kendisi).</summary>
    public const string OwnTransfer = "Kendi hesabına aktarım";
}

public static class RecurringStatus
{
    public const string Suggested = "suggested", Confirmed = "confirmed", Rejected = "rejected", Manual = "manual";
}

public static class RecurringActivity
{
    public const string Active = "active", Overdue = "overdue", Inactive = "inactive";
}

/// <summary>
/// Global işyeri sözlüğü (İP4-3d-9b, D11): banka metnindeki işyeri adının anahtarı → 09'un temiz adı ve MCC'si. 2b ile
/// eşleşen çiftlerden öğrenilir, başka kullanıcıların eski aylarına da uygulanır. Kişisel veri yok: kullanıcı kimliği
/// tutulmaz, <see cref="DistinctUsers"/> yalnız sayı.
/// </summary>
public class MerchantMccEntry
{
    public Guid Id { get; set; }
    /// <summary>Ayrıştırılan işyeri adının normalize hali (DescriptionNormalizer).</summary>
    public required string MerchantKey { get; set; }
    public required string CleanName { get; set; }
    public required string Mcc { get; set; }
    public int SeenCount { get; set; }
    public int DistinctUsers { get; set; }
    public DateTimeOffset FirstSeenAt { get; set; }
    public DateTimeOffset LastSeenAt { get; set; }
    /// <summary>Anahtar farklı MCC'lerle görüldü: yayılımda kullanılmaz.</summary>
    public bool Conflict { get; set; }
}

/// <summary>MCC (ISO 18245) → kategori. Yalnız <see cref="IsPrecise"/> kodlar kesin kanıt; geniş kodlar ipucu (İP4-3d-7).</summary>
public class MccCategory
{
    /// <summary>4 hane.</summary>
    public required string Mcc { get; set; }
    public int CategoryId { get; set; }
    public bool IsPrecise { get; set; }
    /// <summary>Ön provizyon kullanan iş kolu (akaryakıt, otel, araç kiralama): kesin tutar provizyondan düşük gelebilir (D1).</summary>
    public bool IsPreauth { get; set; }
    /// <summary>Hangi kamuya açık listeden alındığı.</summary>
    public required string Source { get; set; }
}

/// <summary>
/// Kullanıcı başına kategorizasyon işinin birleştirme durumu (İP4-4). Satır yoksa iş yok; <c>queued</c>: kuyrukta bir iş
/// var, yenisi eklenmez; <c>running</c>: çalışıyor, yeni istek <see cref="RerunRequested"/> koyar, iş bitince bir kez
/// daha çalışır. İş bitince satır silinir.
/// </summary>
public class EnrichmentRun
{
    public const string Queued = "queued";
    public const string Running = "running";

    public Guid UserId { get; set; }
    public string State { get; set; } = Queued;
    public bool RerunRequested { get; set; }
    public DateTimeOffset RequestedAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    /// <summary>Son durum değişikliği; çok eskiyse (iş öldü) yeni istek satırı devralır.</summary>
    public DateTimeOffset UpdatedAt { get; set; }
}
