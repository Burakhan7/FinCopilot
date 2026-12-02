import 'dart:async';

import 'package:dio/dio.dart';
import 'package:fincopilot/core/api/auth_tokens.dart';
import 'package:fincopilot/core/constants/api_constants.dart';
import 'package:fincopilot/core/storage/secure_storage.dart';

/// Korunan isteklere access token ekler; 401 gelirse `/auth/refresh` ile
/// token'ı yeniler ve isteği bir kez tekrarlar.
///
/// - Aynı anda birden çok istek 401 alırsa tek bir refresh yapılır, diğerleri
///   onu bekler. Backend refresh token'ı döndürür (rotation) ve eskisinin
///   tekrar kullanımını saldırı sayıp oturumu kapatır; bu yüzden paralel
///   refresh YAPILMAMALI.
/// - Refresh 4xx dönerse (ör. `invalid_refresh_token`) token'lar silinir ve
///   [onSessionExpired] çağrılır. Ağ hatası/5xx'te oturum kapatılmaz, sadece
///   orijinal hata iletilir.
class AuthInterceptor extends Interceptor {
  AuthInterceptor({
    required Dio dio,
    required SecureStorageService storage,
    Dio? refreshDio,
    this.onSessionExpired,
  })  : _dio = dio,
        _storage = storage,
        _refreshDio = refreshDio ?? _createRefreshDio(dio);

  /// Tekrarlanan isteğe konan işaret; ikinci 401'de döngüye girmeyi engeller.
  static const retriedKey = 'authRetried';

  final Dio _dio;
  final Dio _refreshDio;
  final SecureStorageService _storage;
  final FutureOr<void> Function()? onSessionExpired;

  Future<String?>? _refreshing;

  /// Interceptor'sız ayrı istemci: refresh isteği bu interceptor'dan geçmez.
  static Dio _createRefreshDio(Dio dio) =>
      Dio(dio.options.copyWith())..httpClientAdapter = dio.httpClientAdapter;

  @override
  Future<void> onRequest(
    RequestOptions options,
    RequestInterceptorHandler handler,
  ) async {
    if (!ApiConstants.publicPaths.contains(options.path)) {
      final token = await _storage.getAccessToken();
      if (token != null) {
        options.headers['Authorization'] = 'Bearer $token';
      }
    }
    handler.next(options);
  }

  @override
  Future<void> onError(
    DioException err,
    ErrorInterceptorHandler handler,
  ) async {
    final options = err.requestOptions;
    if (err.response?.statusCode != 401 ||
        ApiConstants.publicPaths.contains(options.path) ||
        options.extra[retriedKey] == true) {
      return handler.next(err);
    }

    final String? token;
    try {
      token = await _accessTokenAfter(options.headers['Authorization']);
    } catch (_) {
      // Ağ hatası veya beklenmeyen yanıt: oturumu kapatma, orijinal hatayı ilet.
      return handler.next(err);
    }
    if (token == null) return handler.next(err);

    try {
      final response = await _dio.fetch<dynamic>(
        options.copyWith(
          headers: {...options.headers, 'Authorization': 'Bearer $token'},
          extra: {...options.extra, retriedKey: true},
        ),
      );
      handler.resolve(response);
    } on DioException catch (e) {
      handler.next(e);
    }
  }

  /// 401 alan isteğin kullandığı token'dan sonra geçerli olan access token.
  /// Başka bir istek zaten yenilediyse onu döndürür, yoksa (tek) refresh yapar.
  /// `null` = oturum bitti.
  Future<String?> _accessTokenAfter(Object? failedAuthHeader) async {
    final current = await _storage.getAccessToken();
    if (current != null && failedAuthHeader != 'Bearer $current') {
      return current;
    }
    return _refreshing ??= _refresh().whenComplete(() => _refreshing = null);
  }

  Future<String?> _refresh() async {
    final refreshToken = await _storage.getRefreshToken();
    if (refreshToken == null) {
      await _expireSession();
      return null;
    }

    try {
      final response = await _refreshDio.post<Map<String, dynamic>>(
        ApiConstants.refresh,
        data: {'refreshToken': refreshToken},
      );
      final tokens = AuthTokens.fromJson(response.data!);
      await _storage.saveTokens(tokens);
      return tokens.accessToken;
    } on DioException catch (e) {
      final status = e.response?.statusCode;
      if (status != null && status >= 400 && status < 500) {
        await _expireSession();
        return null;
      }
      rethrow;
    }
  }

  Future<void> _expireSession() async {
    await _storage.clearAuth();
    await onSessionExpired?.call();
  }
}
