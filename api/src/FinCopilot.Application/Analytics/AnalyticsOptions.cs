namespace FinCopilot.Application.Analytics;

/// <summary>
/// appsettings "Analytics" bölümü. Faiz oranlarının varsayılanı BOŞ: TCMB azami oranları
/// burada uydurulmaz (README "Doğrulanması gerekenler"). Kullanıcının kendi oranı
/// (<c>user_settings</c>) her zaman önceliklidir; ikisi de yoksa faiz tahmini verilmez.
/// </summary>
public sealed class AnalyticsOptions
{
    public const string SectionName = "Analytics";

    /// <summary>Kredi kartı akdi faizi, YILLIK oran (ör. 0.5 = %50). Boş = bilinmiyor.</summary>
    public decimal? CardInterestAnnualRate { get; set; }

    /// <summary>KMH faizi, YILLIK oran. Boş = bilinmiyor.</summary>
    public decimal? KmhInterestAnnualRate { get; set; }

    /// <summary>Gelecek ödemeler varsayılan ufku (gün).</summary>
    public int ObligationHorizonDays { get; set; } = 30;

    /// <summary>Kalan günlük limit, limitin bu oranının altındaysa durum "tight". ⚖ eşik.</summary>
    public decimal SafeToSpendTightRatio { get; set; } = 0.2m;

    /// <summary>Maaş günü bilinmiyorsa ve ay sonu çok yakınsa en az bu kadar gün ileri bakılır.</summary>
    public int SafeToSpendMinDays { get; set; } = 1;
}
