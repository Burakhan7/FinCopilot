using static FinCopilot.Domain.Rules.FinancialParameterKeys;

namespace FinCopilot.Domain.Rules;

/// <summary>
/// Bir tarihte (ve varsa kullanıcı ayarlarıyla) geçerli parametrelerin anlık görüntüsü. Tüm oranlar aylık kesirdir.
/// </summary>
public sealed record FinancialParameters
{
    public required DateOnly AsOf { get; init; }

    /// <summary>
    /// O tarihte yürürlükte değer bulunmayan anahtar için en eski değer kullanıldıysa <c>true</c>
    /// (örn. seed'den önceki bir tarih soruldu). Açıklamalarda "yaklaşık" denir.
    /// </summary>
    public bool IsApproximate { get; init; }

    public required decimal CardInterestTier1 { get; init; }
    public required decimal CardInterestTier2 { get; init; }
    public required decimal CardInterestTier3 { get; init; }
    public required decimal CardInterestTier1Limit { get; init; }
    public required decimal CardInterestTier2Limit { get; init; }
    public required decimal CardLateTier1 { get; init; }
    public required decimal CardLateTier2 { get; init; }
    public required decimal CardLateTier3 { get; init; }
    public required decimal KmhRate { get; init; }
    public required decimal KmhLateRate { get; init; }
    public required decimal MinPaymentRateLow { get; init; }
    public required decimal MinPaymentRateHigh { get; init; }
    public required decimal MinPaymentLimitThreshold { get; init; }
    public required decimal KmhBsmv { get; init; }
    public required decimal KmhKkdf { get; init; }
    public required decimal CardBsmv { get; init; }
    public required decimal CardKkdf { get; init; }

    /// <summary>Akdi faiz: dönem borcu &lt; 1. eşik → 1. kademe; 2. eşiğe kadar (dahil) → 2.; üstü → 3.</summary>
    public decimal CardInterestRate(decimal statementDebt) =>
        Tier(statementDebt, CardInterestTier1, CardInterestTier2, CardInterestTier3);

    public decimal CardLateRate(decimal statementDebt) =>
        Tier(statementDebt, CardLateTier1, CardLateTier2, CardLateTier3);

    /// <summary>Kart limiti eşiğe kadar (dahil) düşük oran, üstü yüksek oran.</summary>
    public decimal MinPaymentRate(decimal cardLimit) =>
        cardLimit <= MinPaymentLimitThreshold ? MinPaymentRateLow : MinPaymentRateHigh;

    /// <summary>Faiz tutarının çarpanı: 1 + BSMV + KKDF (K10; vergi anaparaya değil faize).</summary>
    public decimal KmhTaxFactor => 1 + KmhBsmv + KmhKkdf;

    public decimal CardTaxFactor => 1 + CardBsmv + CardKkdf;

    private decimal Tier(decimal debt, decimal t1, decimal t2, decimal t3) =>
        debt < CardInterestTier1Limit ? t1 : debt <= CardInterestTier2Limit ? t2 : t3;

    /// <summary>
    /// Anahtar → değer sözlüğünden kurar; eksik anahtar programlama/seed hatasıdır.
    /// </summary>
    public static FinancialParameters From(IReadOnlyDictionary<string, decimal> values, DateOnly asOf, bool isApproximate)
    {
        var missing = All.Where(k => !values.ContainsKey(k)).ToList();
        if (missing.Count > 0)
            throw new InvalidOperationException($"Finansal parametre eksik: {string.Join(", ", missing)}");

        return new FinancialParameters
        {
            AsOf = asOf,
            IsApproximate = isApproximate,
            CardInterestTier1 = values[FinancialParameterKeys.CardInterestTier1],
            CardInterestTier2 = values[FinancialParameterKeys.CardInterestTier2],
            CardInterestTier3 = values[FinancialParameterKeys.CardInterestTier3],
            CardInterestTier1Limit = values[FinancialParameterKeys.CardInterestTier1Limit],
            CardInterestTier2Limit = values[FinancialParameterKeys.CardInterestTier2Limit],
            CardLateTier1 = values[FinancialParameterKeys.CardLateTier1],
            CardLateTier2 = values[FinancialParameterKeys.CardLateTier2],
            CardLateTier3 = values[FinancialParameterKeys.CardLateTier3],
            KmhRate = values[FinancialParameterKeys.KmhRate],
            KmhLateRate = values[FinancialParameterKeys.KmhLateRate],
            MinPaymentRateLow = values[FinancialParameterKeys.MinPaymentRateLow],
            MinPaymentRateHigh = values[FinancialParameterKeys.MinPaymentRateHigh],
            MinPaymentLimitThreshold = values[FinancialParameterKeys.MinPaymentLimitThreshold],
            KmhBsmv = values[FinancialParameterKeys.KmhBsmv],
            KmhKkdf = values[FinancialParameterKeys.KmhKkdf],
            CardBsmv = values[FinancialParameterKeys.CardBsmv],
            CardKkdf = values[FinancialParameterKeys.CardKkdf],
        };
    }

    /// <summary>
    /// Kullanıcının kendi oranları önceliklidir (K8): KMH oranı → <see cref="KmhRate"/>; kart akdi oranı → üç kademe
    /// (kullanıcının kartına uygulanan tek oran); gecikme oranı → kart gecikme kademeleri.
    /// </summary>
    public FinancialParameters WithUserRates(decimal? kmhRate, decimal? cardInterestRate, decimal? lateInterestRate) => this with
    {
        KmhRate = kmhRate ?? KmhRate,
        CardInterestTier1 = cardInterestRate ?? CardInterestTier1,
        CardInterestTier2 = cardInterestRate ?? CardInterestTier2,
        CardInterestTier3 = cardInterestRate ?? CardInterestTier3,
        CardLateTier1 = lateInterestRate ?? CardLateTier1,
        CardLateTier2 = lateInterestRate ?? CardLateTier2,
        CardLateTier3 = lateInterestRate ?? CardLateTier3,
    };
}
