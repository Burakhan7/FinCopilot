import 'package:dio/dio.dart';
import 'package:flutter/widgets.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fincopilot/core/constants/api_constants.dart';
import 'package:fincopilot/core/constants/app_constants.dart';
import 'package:fincopilot/core/storage/secure_storage.dart';

/// Uygulama oturumunun bellekteki durumu; router bunu dinler.
/// - Kilitli: cihazda oturum (refresh token) olsa da PIN girilmeden korumalı ekranlar açılmaz.
/// - Açılış, arka planda uzun kalma ([AppConstants.lockAfterBackground]) ve oturum bitişi kilitler.
class SessionEvents extends ChangeNotifier {
  bool _unlocked = false;

  /// Bu çalıştırmada PIN ile giriş/kilit açma yapıldı mı.
  bool get isUnlocked => _unlocked;

  void unlocked() {
    _unlocked = true;
    notifyListeners();
  }

  /// Uygulamayı kilitler (PIN ekranına dönülür); oturum korunur.
  void lock() {
    if (!_unlocked) return;
    _unlocked = false;
    notifyListeners();
  }

  /// Oturum bitti (refresh token geçersiz): girişe dönülür.
  void expired() {
    _unlocked = false;
    notifyListeners();
  }
}

final sessionEventsProvider = Provider<SessionEvents>((ref) {
  final events = SessionEvents();
  // Uygulama uzun süre arka planda kaldıysa dönüşte PIN istenir.
  DateTime? hiddenAt;
  final lifecycle = AppLifecycleListener(
    onHide: () => hiddenAt = DateTime.now(),
    onShow: () {
      final since = hiddenAt;
      hiddenAt = null;
      if (since != null &&
          DateTime.now().difference(since) >=
              AppConstants.lockAfterBackground) {
        events.lock();
      }
    },
  );
  ref.onDispose(() {
    lifecycle.dispose();
    events.dispose();
  });
  return events;
});

class AuthInterceptor extends Interceptor {
  final Dio _dio;
  final SecureStorageService _storage;
  final SessionEvents _session;

  /// Devam eden yenileme: aynı anda 401 alan istekler tek yenilemeyi bekler
  /// (refresh token döndürüldüğü için ikinci kullanım oturumu iptal ettirir).
  Future<String?>? _refreshing;

  AuthInterceptor({
    required Dio dio,
    required SecureStorageService storage,
    required SessionEvents session,
  }) : _dio = dio,
       _storage = storage,
       _session = session;

  @override
  void onRequest(
    RequestOptions options,
    RequestInterceptorHandler handler,
  ) async {
    // Auth gerektirmeyen endpoint'ler
    if (_isAuthPath(options.path)) {
      return handler.next(options);
    }

    final token = await _storage.getAccessToken();
    if (token != null) {
      options.headers['Authorization'] = 'Bearer $token';
    }

    handler.next(options);
  }

  @override
  void onError(DioException err, ErrorInterceptorHandler handler) async {
    final opts = err.requestOptions;
    // Giriş uçlarındaki 401 (yanlış PIN vb.) oturum süresi dolması değildir.
    if (err.response?.statusCode != 401 ||
        _isAuthPath(opts.path) ||
        opts.extra[_retriedKey] == true) {
      return handler.next(err);
    }

    final newAccess = await (_refreshing ??= _refresh().whenComplete(
      () => _refreshing = null,
    ));
    if (newAccess == null) return handler.next(err);

    // Başarısız olan isteği yeni token ile bir kez tekrarla
    opts.extra[_retriedKey] = true;
    opts.headers['Authorization'] = 'Bearer $newAccess';
    try {
      handler.resolve(await _dio.fetch(opts));
    } on DioException catch (e) {
      handler.next(e);
    }
  }

  /// Yeni access token döndürür. Oturumu sadece backend refresh'i reddederse kapatır;
  /// ağ/sunucu hatasında token'lar korunur.
  Future<String?> _refresh() async {
    final refreshToken = await _storage.getRefreshToken();
    if (refreshToken == null) {
      await _expire();
      return null;
    }

    try {
      final response = await _dio.post(
        ApiConstants.refreshToken,
        data: {'refreshToken': refreshToken},
      );
      final newAccess = response.data['accessToken'] as String;
      await _storage.setAccessToken(newAccess);
      await _storage.setRefreshToken(response.data['refreshToken'] as String);
      return newAccess;
    } on DioException catch (e) {
      if (e.response?.statusCode == 401) await _expire();
      return null;
    }
  }

  Future<void> _expire() async {
    await _storage.clearAuth();
    _session.expired();
  }

  static const _retriedKey = 'auth_retried';

  /// Bearer gerektirmeyen uçlar; buradaki 401'ler (yanlış PIN vb.) oturum bitişi sayılmaz.
  static const _authPaths = {
    ApiConstants.otp,
    ApiConstants.otpVerify,
    ApiConstants.register,
    ApiConstants.login,
    ApiConstants.unlock,
    ApiConstants.pinReset,
    ApiConstants.refreshToken,
  };

  static bool _isAuthPath(String path) => _authPaths.contains(path);
}
