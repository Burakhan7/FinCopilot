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
}
