namespace FinCopilot.Domain.Enrichment;

/// <summary>
/// <c>mcc_categories</c> seed'i (İP4-3d-7). Kod tanımları ISO 18245 / Visa Merchant Data Standards Manual / Mastercard
/// Quick Reference Booklet'ten; karşılaştırma kamuya açık birleşik listeyle (github.com/greggles/mcc-codes, kamu malı).
/// <list type="bullet">
/// <item><see cref="MccCategory.IsPrecise"/> = true: kodun anlamı tek kategoriye denk gelir, MCC aşaması karar önerir.</item>
/// <item>Geniş kodlar (5999, 5399, 7399…): <c>is_precise = false</c>, <c>category_id</c> olası kategori, yalnız ipucu.</item>
/// <item><see cref="MccCategory.IsPreauth"/>: ön provizyon kullanan iş kolları (D1 eki; doğrulanmalı, README).</item>
/// </list>
/// Türkiye'deki kategori eşlemesi (ör. 5462 fırın → yeme-içme, 5722 beyaz eşya → ev-yaşam) bizim yorumumuz; README.
/// </summary>
public static class MccCatalog
{
    public const string FuelMcc = "5542";
    private const string Source = "Visa MDSM / ISO 18245";

    /// <summary>Ön provizyon (pre-authorization) kullanan kodlar: kesin tutar provizyondan düşük gelebilir.</summary>
    public static readonly IReadOnlyList<MccCategory> Preauth =
    [
        P(FuelMcc, "akaryakit"),                                                          // otomatik yakıt pompası
        P("7011", "seyahat"),                                                             // konaklama
        .. Range(3501, 3999).Select(c => P(c, "seyahat")),                                // otel zincirleri
        P("7512", "seyahat"),                                                             // araç kiralama
        .. Range(3351, 3441).Select(c => P(c, "seyahat")),                                // araç kiralama şirketleri
    ];

    /// <summary>Anlamı kesin kodlar (ön provizyon kodları hariç).</summary>
    public static readonly IReadOnlyList<MccCategory> Precise =
    [
        .. Group("market", "5411", "5422", "5441", "5451", "5499"),
        .. Group("yeme-icme", "5462", "5811", "5812", "5814"),
        .. Group("akaryakit", "5541"),
        // Uçuş ulaşım (Mock etiketleri ve işyeri listesiyle aynı; karar 18.12.2026); seyahat: konaklama, acente, gemi turu.
        .. Group("ulasim", "4111", "4112", "4121", "4131", "4511", "4784", "7523"),
        .. Range(3000, 3299).Select(c => M(c, "ulasim", precise: true)),                // hava yolu şirketleri
        .. Group("seyahat", "4411", "4582", "4722"),
        .. Group("giyim", "5611", "5621", "5631", "5641", "5651", "5655", "5661", "5691", "5699"),
        .. Group("elektronik", "5045", "5732", "5946"),
        .. Group("saglik-kozmetik", "5912", "5977", "8011", "8021", "8042", "8043", "8062", "8071", "8099"),
        .. Group("eglence", "7832", "7922", "7933", "7941", "7991", "7996"),
        .. Group("ev-yasam", "5200", "5211", "5231", "5251", "5261", "5712", "5713", "5714", "5719", "5722"),
        .. Group("abonelik", "4899"),
        .. Group("telefon-internet", "4814"),
        .. Group("fatura", "4900"),                                                       // alt kategori kurumdan
        .. Group("egitim", "8211", "8220", "8241", "8244", "8249", "8299"),
        .. Group("vergi-sgk", "9222", "9311"),
        .. Group("nakit-cekim", "6010", "6011"),
    ];

    /// <summary>Geniş kodlar: karar vermez; <c>category_id</c> olası kategori (modele ipucu, İP4-3d-8).</summary>
    public static readonly IReadOnlyList<MccCategory> Broad =
    [
        M("5999", "diger"), M("5399", "diger"), M("5311", "diger"), M("5310", "market"),
        M("7399", "diger"), M("7299", "diger"), M("7999", "eglence"),
        M("5815", "abonelik"), M("5816", "eglence"), M("5817", "abonelik"), M("5818", "abonelik"),
        M("5734", "abonelik"), M("7997", "abonelik"),                                     // yazılım (SaaS), spor kulübü üyeliği
        M("5813", "yeme-icme"), M("4789", "ulasim"), M("4812", "elektronik"),
        M("5942", "egitim"), M("5943", "egitim"), M("9399", "vergi-sgk"),
        M("4829", "transfer-giden"), M("6012", "diger"), M("6051", "diger"),
    ];

    public static readonly IReadOnlyList<MccCategory> All = [.. Preauth, .. Precise, .. Broad];

    /// <summary>Ön provizyonda kesinleşme penceresi akaryakıtta kısa, konaklama ve araç kiralamada uzun.</summary>
    public static bool IsFuel(string? mcc) => mcc == FuelMcc;

    private static IEnumerable<string> Range(int from, int to) =>
        Enumerable.Range(from, to - from + 1).Select(c => c.ToString("D4"));

    private static IEnumerable<MccCategory> Group(string slug, params string[] codes) =>
        codes.Select(c => M(c, slug, precise: true));

    private static MccCategory M(string mcc, string slug, bool precise = false) => new()
    {
        Mcc = mcc, CategoryId = CategoryCatalog.IdOf(slug), IsPrecise = precise, IsPreauth = false, Source = Source,
    };

    private static MccCategory P(string mcc, string slug) => new()
    {
        Mcc = mcc, CategoryId = CategoryCatalog.IdOf(slug), IsPrecise = true, IsPreauth = true, Source = Source,
    };
}
