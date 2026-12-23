namespace FinCopilot.Domain.Identity;

public class User
{
    public Guid Id { get; set; }
    public required string Phone { get; set; }
    public byte[]? TcknEnc { get; set; }
    /// <summary>Arama için TCKN'nin anahtarlı özeti (şifreli değer aranamaz).</summary>
    public string? TcknHash { get; set; }
    public string? FullName { get; set; }
    public string? PinHash { get; set; }
    public int FailedPinAttempts { get; set; }
    public DateTimeOffset? LockedUntil { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public UserSettings? Settings { get; set; }
    public List<UserDevice> Devices { get; set; } = [];
}

public class UserDevice
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public required string DeviceId { get; set; }
    /// <summary>android / ios</summary>
    public required string Platform { get; set; }
    public string? FcmToken { get; set; }
    public DateTimeOffset LastSeenAt { get; set; }
}

/// <summary>SMS ile gönderilen tek kullanımlık kod. Kodun kendisi saklanmaz, özeti saklanır.</summary>
public class OtpChallenge
{
    public Guid Id { get; set; }
    /// <summary>E.164, örn. +905321234567</summary>
    public required string Phone { get; set; }
    public required string CodeHash { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? ConsumedAt { get; set; }

    /// <summary>
    /// Kod doğrulanınca verilen doğrulama biletinin özeti (POST /auth/otp/verify). Bilet telefona bağlı,
    /// kısa ömürlü ve tek kullanımlıktır; kayıt, yeni cihaz girişi ve PIN sıfırlama bununla yapılır.
    /// </summary>
    public string? TicketHash { get; set; }
    public DateTimeOffset? TicketExpiresAt { get; set; }
    public DateTimeOffset? TicketUsedAt { get; set; }
}

/// <summary>Cihaz başına oturum; refresh token her kullanımda döndürülür.</summary>
public class UserSession
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid UserDeviceId { get; set; }
    public required string RefreshTokenHash { get; set; }
    /// <summary>Bir önceki token tekrar gelirse token çalınmış sayılır ve oturum iptal edilir.</summary>
    public string? PreviousRefreshTokenHash { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? LastUsedAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public string? RevokeReason { get; set; }
}

public class UserSettings
{
    public Guid UserId { get; set; }
    public int? PaydayDay { get; set; }
    /// <summary>
    /// Kullanıcının bankasının oranları: <b>aylık</b>, kesir (0,0425). Boşsa <c>financial_parameters</c>'taki
    /// azami oran kullanılır (K8, K9). Kart oranı üç kademenin yerine geçer; gecikme oranı kart gecikme faizidir.
    /// </summary>
    public decimal? KmhRate { get; set; }
    public decimal? CardInterestRate { get; set; }
    public decimal? LateInterestRate { get; set; }
    /// <summary>Güvenli harcama hesabında elde kalması gereken tutar (K14).</summary>
    public decimal SafetyBuffer { get; set; } = DefaultSafetyBuffer;
    /// <summary>Kullanıcının kapattığı uyarı tipleri, virgülle (İP5-7 altyapı; ekran İP8). Boş: hepsi açık.</summary>
    public string? DisabledAlertTypes { get; set; }
    public const decimal DefaultSafetyBuffer = 1000m;
    public string Timezone { get; set; } = "Europe/Istanbul";
    public bool NotifyDailyBrief { get; set; } = true;
    public bool NotifyAlerts { get; set; } = true;
}
