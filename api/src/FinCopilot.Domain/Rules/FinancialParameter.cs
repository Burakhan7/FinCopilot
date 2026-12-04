namespace FinCopilot.Domain.Rules;

/// <summary>
/// Yürürlük tarihli düzenleyici parametre (K8). Bir anahtarın bir tarihteki değeri, yürürlük tarihi o güne eşit ya da
/// önce olan en yeni satırdır; mevzuat değişince eski satır silinmez, yeni tarihli satır eklenir.
/// Oranlar <b>aylık</b> ve kesir olarak tutulur (K9): %4,25 → 0,0425.
/// </summary>
public class FinancialParameter
{
    public int Id { get; set; }
    public required string Key { get; set; }
    public decimal Value { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public required string Source { get; set; }
}

/// <summary><c>financial_parameters.key</c> değerleri.</summary>
public static class FinancialParameterKeys
{
    // Kredi kartı akdi faiz (TL, aylık), dönem borcu kademesine göre
    public const string CardInterestTier1 = "card_interest_rate_tier1";
    public const string CardInterestTier2 = "card_interest_rate_tier2";
    public const string CardInterestTier3 = "card_interest_rate_tier3";
    /// <summary>Bu tutarın altındaki dönem borcu 1. kademe.</summary>
    public const string CardInterestTier1Limit = "card_interest_tier1_limit";
    /// <summary>Bu tutara kadar (dahil) 2. kademe, üstü 3. kademe.</summary>
    public const string CardInterestTier2Limit = "card_interest_tier2_limit";

    // Kredi kartı gecikme faizi (aynı kademeler)
    public const string CardLateTier1 = "card_late_rate_tier1";
    public const string CardLateTier2 = "card_late_rate_tier2";
    public const string CardLateTier3 = "card_late_rate_tier3";

    // KMH (ve nakit avans) azami faiz
    public const string KmhRate = "kmh_rate";
    public const string KmhLateRate = "kmh_late_rate";

    // Asgari ödeme
    public const string MinPaymentRateLow = "min_payment_rate_low";
    public const string MinPaymentRateHigh = "min_payment_rate_high";
    /// <summary>Kart limiti bu tutara kadar (dahil) düşük oran.</summary>
    public const string MinPaymentLimitThreshold = "min_payment_limit_threshold";

    // Faiz tutarı üzerinden vergiler (K10)
    public const string KmhBsmv = "kmh_bsmv";
    public const string KmhKkdf = "kmh_kkdf";
    public const string CardBsmv = "card_bsmv";
    public const string CardKkdf = "card_kkdf";

    public static readonly IReadOnlyList<string> All =
    [
        CardInterestTier1, CardInterestTier2, CardInterestTier3, CardInterestTier1Limit, CardInterestTier2Limit,
        CardLateTier1, CardLateTier2, CardLateTier3,
        KmhRate, KmhLateRate,
        MinPaymentRateLow, MinPaymentRateHigh, MinPaymentLimitThreshold,
        KmhBsmv, KmhKkdf, CardBsmv, CardKkdf,
    ];
}
