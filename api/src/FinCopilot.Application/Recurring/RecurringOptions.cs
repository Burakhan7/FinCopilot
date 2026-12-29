using FinCopilot.Domain.Enrichment;

namespace FinCopilot.Application.Recurring;

/// <summary>Düzenli kalem tespiti (İP4-5, K5) eşikleri. Bölüm: <c>Recurring</c>.</summary>
public sealed class RecurringOptions
{
    public const string SectionName = "Recurring";

    /// <summary>Aday için en az işlem (aynı anahtar).</summary>
    public int MinOccurrences { get; set; } = 3;

    /// <summary>Maaş, kira ve aidatta (islAmc 05/01/11) en az işlem.</summary>
    public int MinOccurrencesByPurpose { get; set; } = 2;

    /// <summary>Ardışık aralıkların en az bu payı periyodun bandında olmalı.</summary>
    public double BandShare { get; set; } = 0.75;

    /// <summary>Tipe göre tutar toleransı (kesir): seviye, katlı ödeme ve abonelik/diğerde tespit için.</summary>
    public Dictionary<string, decimal> Tolerances { get; set; } = new()
    {
        [RecurringTypes.Subscription] = 0.10m,
        [RecurringTypes.Rent] = 0.15m,
        [RecurringTypes.Dues] = 0.15m,
        [RecurringTypes.Salary] = 0.15m,
        [RecurringTypes.Bill] = 0.50m,
        [RecurringTypes.Loan] = 0.02m,
        [RecurringTypes.Tax] = 0.50m,
        [RecurringTypes.TransferIn] = 0.15m,
        [RecurringTypes.TransferOut] = 0.15m,
        [RecurringTypes.Other] = 0.15m,
    };

    /// <summary>Abonelikte fiyat artışı işareti: son tutar önceki seviyeden bu kadar yüksek.</summary>
    public decimal PriceIncrease { get; set; } = 0.05m;

    /// <summary>Değişken tutar: son <see cref="VariableWindow"/> işlemde bu oranı aşan ardışık değişim sayısı
    /// <see cref="VariableMinChanges"/>'e ulaşırsa (geri dönen tek aykırı değer bir değişim sayılır).</summary>
    public double VariableChange { get; set; } = 0.10;

    public int VariableMinChanges { get; set; } = 2;

    /// <summary>Elle kalem ↔ tespit birleşmesi: tutar farkı (kesir) ve gün farkı sınırı.</summary>
    public decimal ManualMatchAmount { get; set; } = 0.15m;

    public int ManualMatchDays { get; set; } = 5;

    public int VariableWindow { get; set; } = 6;

    /// <summary>Periyot (gün) → bant [min, max] gün. Ardışık aralıkların medyanı bantlardan birine düşmeli.</summary>
    public Dictionary<int, int[]> Bands { get; set; } = new()
    {
        [7] = [6, 8],
        [14] = [13, 16],
        [30] = [27, 33],
        [90] = [85, 95],
        [365] = [355, 375],
    };

    /// <summary>Periyot → gecikme toleransı (gün): beklenen + tolerans geçince overdue, + periyot geçince inactive.
    /// 14 günlük periyot kararda yok; 5 gün (haftalık 3 ile aylık 10 arası).</summary>
    public Dictionary<int, int> GraceDays { get; set; } = new() { [7] = 3, [14] = 5, [30] = 10, [90] = 20, [365] = 30 };

    /// <summary>Kişi transferinde (transfer_in/out) yalnız bu periyotlar (haftalık, aylık).</summary>
    public int[] PersonTransferPeriods { get; set; } = [7, 30];

    public decimal ToleranceOf(string type) =>
        Tolerances.TryGetValue(type, out var t) ? t : Tolerances.GetValueOrDefault(RecurringTypes.Other, 0.15m);

    public int GraceOf(int period) => GraceDays.TryGetValue(period, out var g) ? g : Math.Max(1, period / 3);
}
