namespace FinCopilot.Application.Enrichment;

/// <summary>Eşleştirme pencereleri (D4, 18.12.2026 onaylı; <c>Matching:*</c>).</summary>
public sealed class MatchingOptions
{
    public const string SectionName = "Matching";

    /// <summary>2b: hesaptaki banka kartı harcaması ↔ banka kartı 09 satırı, takvim günü farkı (±).</summary>
    public int DebitCardWindowDays { get; set; } = 1;

    /// <summary>İP4-3d-10: hesaptaki KK ödemesi ↔ kartın ödeme satırı (±).</summary>
    public int CardPaymentWindowDays { get; set; } = 2;

    /// <summary>İP4-3d-10: kart iadesi ↔ orijinal alışveriş, en çok bu kadar gün önce.</summary>
    public int RefundWindowDays { get; set; } = 90;
}
