abstract final class AppConstants {
  static const String appName = 'FinCopilot';
  static const String appTagline = 'Akıllı Finans Koçun';

  // GKD dönüşü: fincopilot://gkd-donus (backend Hhs:RedirectUri ile aynı olmalı)
  static const String deepLinkScheme = 'fincopilot';
  static const String deepLinkHost = 'gkd-donus';

  // Onboarding
  static const int onboardingPageCount = 3;

  // OTP
  static const int otpLength = 6;
  /// Backend `Auth:OtpResendCooldown` (60 sn) — daha erken istek `otp_cooldown` alır.
  static const int otpResendSeconds = 60;

  // PIN
  static const int pinLength = 6;

  // Pagination
  static const int defaultPageSize = 20;

  // Sync
  static const int maxSyncPerDay = 4;
}
