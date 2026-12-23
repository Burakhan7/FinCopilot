namespace FinCopilot.Domain.Outputs;

public static class AlertType
{
    /// <summary>Banka bağlantısının (rızanın) süresi yakında doluyor.</summary>
    public const string ConsentExpiring = "consent_expiring";

    // İP5-7 (K13): olay bazlı, koşul kalkınca çözülen uyarılar.
    public const string CardDueInsufficient = "card_due_insufficient", NegativeForecast = "negative_forecast", KmhInUse = "kmh_in_use",
        SubscriptionPriceIncrease = "subscription_price_increase", SalaryMissing = "salary_missing";

    public static readonly string[] Evaluated = [CardDueInsufficient, NegativeForecast, KmhInUse, SubscriptionPriceIncrease, SalaryMissing];
}

public static class AlertSeverity
{
    public const string Info = "info", Warning = "warning", Critical = "critical";
    private static readonly string[] Order = [Info, Warning, Critical];

    public static int Rank(string s) => Math.Max(0, Array.IndexOf(Order, s));
    public static string Of(int rank) => Order[Math.Clamp(rank, 0, Order.Length - 1)];
    public static string Raise(string s, int by = 1) => Of(Rank(s) + by);
}

public class Alert
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public required string Type { get; set; }
    public required string Severity { get; set; }
    public required string Title { get; set; }
    public required string Payload { get; set; }
    /// <summary>Aynı uyarının iki kez gitmemesi için (user_id, dedupe_key) tekil.</summary>
    public required string DedupeKey { get; set; }
    /// <summary>Olay anahtarı (İP5-7): açık uyarılar arasında tekil; çözülüp yeniden oluşursa yeni kayıt (<see cref="DedupeKey"/> = anahtar#sıra).</summary>
    public string? GroupKey { get; set; }
    /// <summary>Alt tip (ör. negative_forecast: total, kmh_risk, payment_failure, trend).</summary>
    public string? Subtype { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    /// <summary>Koşulun en son görüldüğü değerlendirme.</summary>
    public DateTimeOffset? LastSeenAt { get; set; }
    /// <summary>Koşulun ardışık görülmediği değerlendirme sayısı (gidip gelme koruması).</summary>
    public int MissedCount { get; set; }
    /// <summary>Aynı uyarı içinde şiddet yükseldi (İP8 push yalnız yeni uyarıda ve yükselmede).</summary>
    public DateTimeOffset? EscalatedAt { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public DateTimeOffset? SentAt { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
}

public class SavingsEvent
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    /// <summary>kmh / late_fee / interest / subscription / card_float / fee</summary>
    public required string Type { get; set; }
    public decimal AmountSaved { get; set; }
    public Guid? AlertId { get; set; }
    public string? Evidence { get; set; }
    public DateTimeOffset DetectedAt { get; set; }
}

/// <summary>
/// Gösterilen KMH kurtarma önerisi (İP5-4): kazanç yalnız öneriye uyan kapanışta yazılır (öneriden sonraki 3 gün içinde KMH'deki
/// hesaba kullanıcının kendi hesabından gelen ve borcu azaltan aktarım). Öneri başına bir kez.
/// </summary>
public class KmhRecommendation
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid AccountId { get; set; }
    public DateTimeOffset ShownAt { get; set; }
    public decimal KmhDebt { get; set; }
    public decimal TransferAmount { get; set; }
    public DateOnly HorizonDate { get; set; }
    public int Days { get; set; }
    public decimal ExpectedGain { get; set; }
    /// <summary>Gösterimdeki kaynak hesapların toplam bakiyesi; borç ya da bu %10'dan fazla değişince tutarlar güncellenir.</summary>
    public decimal SourceBalance { get; set; }
    /// <summary>Tutarların son güncellenmesi (pencere <see cref="ShownAt"/>'tan sayılır, değişmez).</summary>
    public DateTimeOffset? UpdatedAt { get; set; }
    /// <summary><see cref="KmhRecommendationStatus"/></summary>
    public string Status { get; set; } = KmhRecommendationStatus.Open;
    public Guid? SavingsEventId { get; set; }
    /// <summary>İP5-7 uyarısıyla gösterildiyse.</summary>
    public Guid? AlertId { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
}

public static class KmhRecommendationStatus
{
    public const string Open = "open", Realized = "realized", Expired = "expired";
}

public class Goal
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public required string Name { get; set; }
    public decimal TargetAmount { get; set; }
    public DateOnly TargetDate { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
