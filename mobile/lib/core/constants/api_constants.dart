/// Backend uçları — `docs/durum-ve-plan.md` §6 ile birebir.
/// Sadece backend'de VAR olan uçlar burada; yeni uç yazıldıkça eklenir.
abstract final class ApiConstants {
  /// Api adresi. Varsayılan: emülatörde `adb reverse tcp:8080 tcp:8080` ile
  /// bilgisayardaki Api. Başka adres için:
  /// `flutter run --dart-define=API_BASE_URL=http://192.168.1.20:8080`
  static const String baseUrl = String.fromEnvironment(
    'API_BASE_URL',
    defaultValue: 'http://localhost:8080',
  );

  // Kimlik
  static const String otp = '/auth/otp';
  static const String register = '/auth/register';
  static const String login = '/auth/login';
  static const String refresh = '/auth/refresh';
  static const String logout = '/auth/logout';
  static const String me = '/me';
  static const String meTckn = '/me/tckn';

  /// JWT gerektirmeyen uçlar — AuthInterceptor bunlara token eklemez,
  /// 401 aldıklarında da token yenilemeye çalışmaz.
  static const Set<String> publicPaths = {otp, register, login, refresh};

  // Banka bağlama
  static const String banks = '/banks';
  static const String consents = '/consents';
  static String consent(String id) => '/consents/$id';
  static String consentCallback(String id) => '/consents/$id/callback';

  // Veri
  static const String accounts = '/accounts';
  static const String cards = '/cards';

  // TASLAK (durum-ve-plan.md §12, backend'de henüz yok → 404 "yakında")
  static const String transactions = '/transactions';
  static String transactionCategory(String id) => '/transactions/$id/category';
  static const String categories = '/categories';
  static const String dashboardOverview = '/dashboard/overview';
  static const String dashboardSafeToSpend = '/dashboard/safe-to-spend';
  static const String dashboardObligations = '/dashboard/obligations';
  static const String dashboardSpending = '/dashboard/spending';
  static const String cardCycles = '/cards/cycles';
  static const String cardRecommendation = '/cards/recommendation';
  static const String subscriptions = '/subscriptions';
  static String subscription(String id) => '/subscriptions/$id';
  static const String expenseSimulation = '/simulations/expense';
  static const String alerts = '/alerts';
  static String alertRead(String id) => '/alerts/$id/read';
}
