namespace FinCopilot.Application.Sync;

/// <summary>Provizyon (99) kesinleşme eşleştirmesi ve iptal (D1). Bölüm: <c>Provision</c>.</summary>
public sealed class ProvisionOptions
{
    public const string SectionName = "Provision";

    /// <summary>Numara değişince kesin satır provizyondan en fazla bu kadar gün uzakta aranır.</summary>
    public int MatchWindowDays { get; set; } = 3;

    /// <summary>Dövizli işlemde orijinal tutar aynıysa TL tutarında izin verilen oran farkı (kur değişimi).</summary>
    public decimal FxTolerance { get; set; } = 0.03m;

    /// <summary>Ön provizyon (akaryakıt, <c>mcc_categories.is_preauth</c>): kesin satır bu kadar gün içinde, tutarı ≤ provizyon.</summary>
    public int PreauthFuelWindowDays { get; set; } = 3;

    /// <summary>Ön provizyon (otel, araç kiralama): kesinleşme günler sürebilir.</summary>
    public int PreauthLodgingWindowDays { get; set; } = 7;

    /// <summary>99'da artık görünmeyen provizyon bu kadar gün eşleşmezse iptal sayılır.</summary>
    public int CancelAfterDays { get; set; } = 10;
}
