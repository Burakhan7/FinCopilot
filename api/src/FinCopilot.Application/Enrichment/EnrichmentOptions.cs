namespace FinCopilot.Application.Enrichment;

/// <summary>Kategorizasyon ayarları (<c>Enrichment:*</c>).</summary>
public sealed class EnrichmentOptions
{
    public const string SectionName = "Enrichment";

    /// <summary>
    /// Türkiye'deki ödeme kuruluşları (alt üye işyeri adına tahsilat yapan PF'ler). Açıklamada geçerse MCC'nin skoru
    /// düşer: kod alt işyerinin değil kuruluşun olabilir. Normalize (büyük harf, TR katlanmış) kelime olarak aranır.
    /// </summary>
    public static readonly string[] DefaultPaymentFacilitators =
        ["IYZICO", "IYZ", "PAYTR", "PARAM", "PAPARA", "SIPAY", "PAYU", "MOKA"];

    /// <summary>Config'te verilmezse <see cref="DefaultPaymentFacilitators"/>.</summary>
    public string[]? PaymentFacilitators { get; set; }

    /// <summary>D5: kanıt kaynaklarının başlangıç skorları (Şubat'ta kalibrasyon).</summary>
    public EvidenceScores Scores { get; set; } = new();

    /// <summary>
    /// Baraj (D13): birleşik skor bunun altındaysa satır Kategorisiz kalır (D12). Geçici değer 0,60 (K3 eşiği);
    /// İP4-3d-9b'de kalibrasyonla seçilen değer + 0,05 yazılır.
    /// </summary>
    public decimal FusionThreshold { get; set; } = 0.60m;

    /// <summary>Birleştirme sonrası en iyi iki aday arasındaki fark bundan küçükse satır Kategorisiz (belirsiz).</summary>
    public decimal AmbiguityMargin { get; set; } = 0.15m;

    public IReadOnlySet<string> EffectivePaymentFacilitators =>
        (PaymentFacilitators ?? DefaultPaymentFacilitators).Select(DescriptionNormalizer.Normalize).Where(n => n.Length > 0).ToHashSet();
}

/// <summary>D5 (18.12.2026, seçenek A): sabit başlangıç skorları, config'te (<c>Enrichment:Scores:*</c>).</summary>
public sealed class EvidenceScores
{
    /// <summary>Kullanıcı kuralı (K6).</summary>
    public decimal UserRule { get; set; } = 1.00m;
    /// <summary>islAmc, islTur, karşı kurum (<c>krsUnvan</c>), kendi hesapları arası, hareket tipi, eşleştirmeler.</summary>
    public decimal Precise { get; set; } = 0.95m;
    /// <summary>İşyeri listesi (ada dayanan grup).</summary>
    public decimal MerchantList { get; set; } = 0.85m;
    /// <summary>Kesin MCC (bağımsız kaynak).</summary>
    public decimal Mcc { get; set; } = 0.90m;
    /// <summary>Açıklamada ödeme kuruluşu adı varken kesin MCC.</summary>
    public decimal MccViaPaymentFacilitator { get; set; } = 0.50m;
    /// <summary>Bulanık MCC yayılımı (İP4-3d-9b; ada dayanan grup).</summary>
    public decimal FuzzySpread { get; set; } = 0.75m;
    /// <summary>Model skoru = olasılık × bu katsayı (yalnız en yüksek tahmin; ada dayanan grup).</summary>
    public decimal ModelFactor { get; set; } = 0.80m;
    /// <summary>K3: güven bunun altındaysa (ya da liste–MCC çelişkisinde) lowConfidence.</summary>
    public decimal LowConfidence { get; set; } = 0.60m;
}
