namespace FinCopilot.Domain.Enrichment;

/// <summary>
/// <c>mcc_categories</c> seed'i. Şimdilik yalnız ön provizyon (pre-authorization) kullanan kodlar; tablonun geri kalanı
/// İP4-3d-7'de. Kod aralıkları Visa Merchant Data Standards Manual / ISO 18245 (otel 3501–3999, araç kiralama 3351–3441).
/// ⚠ Bu kodların Türkiye'de ön provizyonla (kesin tutar provizyondan farklı) çalıştığı doğrulanmalı (README).
/// </summary>
public static class MccCatalog
{
    public const string FuelMcc = "5542";
    private const string Source = "Visa MDSM / ISO 18245";

    public static readonly IReadOnlyList<MccCategory> Preauth =
    [
        P(FuelMcc, "akaryakit"),                                        // otomatik yakıt pompası
        P("7011", "seyahat"),                                           // konaklama
        .. Enumerable.Range(3501, 3999 - 3501 + 1).Select(c => P(c.ToString(), "seyahat")), // otel zincirleri
        P("7512", "seyahat"),                                           // araç kiralama
        .. Enumerable.Range(3351, 3441 - 3351 + 1).Select(c => P(c.ToString(), "seyahat")), // araç kiralama şirketleri
    ];

    /// <summary>Ön provizyonda kesinleşme penceresi akaryakıtta kısa, konaklama ve araç kiralamada uzun.</summary>
    public static bool IsFuel(string? mcc) => mcc == FuelMcc;

    private static MccCategory P(string mcc, string slug) => new()
    {
        Mcc = mcc, CategoryId = CategoryCatalog.IdOf(slug), IsPrecise = true, IsPreauth = true, Source = Source,
    };
}
