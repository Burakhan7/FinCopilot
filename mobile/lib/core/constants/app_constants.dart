abstract final class AppConstants {
  static const String appName = 'FinCopilot';
  static const String appTagline = 'Akıllı Finans Koçun';

  // Deep link scheme — GKD dönüşü için
  static const String deepLinkScheme = 'fincopilot';
  static const String deepLinkHost =
      'gkd-donus'; // backend Hhs:RedirectUri: fincopilot://gkd-donus

  // Onboarding
  static const int onboardingPageCount = 3;

  // OTP
  static const int otpLength = 6;
  static const int otpTimeoutSeconds = 120;

  // PIN
  static const int pinLength = 6;

  /// Uygulama bu süreden uzun arka planda kalırsa dönüşte PIN istenir.
  static const Duration lockAfterBackground = Duration(minutes: 5);

  // Pagination
  static const int defaultPageSize = 20;

  // Sync
  static const int maxSyncPerDay = 4;
}
