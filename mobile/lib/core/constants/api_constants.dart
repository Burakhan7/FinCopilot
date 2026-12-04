abstract final class ApiConstants {
  /// Core API adresi. Varsayılan: geliştirmede `http://localhost:8080` (web/masaüstü).
  /// Android emülatörü için: `flutter run --dart-define=API_BASE_URL=http://10.0.2.2:8080`
  static const String baseUrl = String.fromEnvironment(
    'API_BASE_URL',
    defaultValue: 'http://localhost:8080',
  );

  // Auth (api/README.md → Kimlik uçları)
  static const String otp = '/auth/otp';
  static const String otpVerify = '/auth/otp/verify';
  static const String register = '/auth/register';
  static const String login = '/auth/login';
  static const String unlock = '/auth/unlock';
  static const String pinReset = '/auth/pin/reset';
  static const String refreshToken = '/auth/refresh';
  static const String logout = '/auth/logout';
  static const String me = '/me';
  static const String tckn = '/me/tckn';

  // Banka bağlama
  static const String banks = '/banks';
  static const String consents = '/consents';
  static String consent(String id) => '/consents/$id';
  static String consentCallback(String id) => '/consents/$id/callback';

  /// Kullanıcı yenilemesi: bağlı bankalar son senkrondan bugüne güncellenir.
  static const String sync = '/sync';

  // Hesap ve kart verisi
  static const String accounts = '/accounts';
  static const String cards = '/cards';
  static const String overview = '/overview';

  // Aşağıdakiler backend'de henüz yok (Faz 4+).
  static String transactions(String accountId) =>
      '/accounts/$accountId/transactions';
  static String cardStatements(String cardId) => '/cards/$cardId/statements';
  static String cardTransactions(String cardId) =>
      '/cards/$cardId/transactions';
  static const String financialOverview = '/dashboard/overview';
  static const String spendingBreakdown = '/dashboard/spending';
  static const String safeToSpend = '/dashboard/safe-to-spend';
  static const String chat = '/chat';
  static const String subscriptions = '/subscriptions';
  static const String alerts = '/alerts';
}
