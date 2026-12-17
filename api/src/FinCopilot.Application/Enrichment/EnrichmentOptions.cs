namespace FinCopilot.Application.Enrichment;

/// <summary>Kategorizasyon ayarları (<c>Enrichment:*</c>).</summary>
public sealed class EnrichmentOptions
{
    public const string SectionName = "Enrichment";

    /// <summary>
    /// Türkiye'deki ödeme kuruluşları (alt üye işyeri adına tahsilat yapan PF'ler). Açıklamada geçerse MCC'nin güveni
    /// düşer: kod alt işyerinin değil kuruluşun olabilir. Normalize (büyük harf, TR katlanmış) kelime olarak aranır.
    /// </summary>
    public static readonly string[] DefaultPaymentFacilitators =
        ["IYZICO", "IYZ", "PAYTR", "PARAM", "PAPARA", "SIPAY", "PAYU", "MOKA"];

    /// <summary>Config'te verilmezse <see cref="DefaultPaymentFacilitators"/>.</summary>
    public string[]? PaymentFacilitators { get; set; }

    public IReadOnlySet<string> EffectivePaymentFacilitators =>
        (PaymentFacilitators ?? DefaultPaymentFacilitators).Select(DescriptionNormalizer.Normalize).Where(n => n.Length > 0).ToHashSet();
}
