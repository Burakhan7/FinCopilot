import 'dart:async';
import 'dart:convert';
import 'dart:typed_data';

import 'package:dio/dio.dart';
import 'package:fincopilot/core/api/auth_interceptor.dart';
import 'package:fincopilot/core/constants/api_constants.dart';
import 'package:fincopilot/core/storage/secure_storage.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:flutter_test/flutter_test.dart';

/// Sahte backend: korunan uç sadece geçerli access token'la 200 döner,
/// `/auth/refresh` geçerli refresh token'ı döndürüp yenisini verir (rotation).
class FakeBackend implements HttpClientAdapter {
  String validAccess = 'access-2';
  String validRefresh = 'refresh-1';
  String? issuedAccess; // null → refresh geçerli access token verir
  int refreshCalls = 0;
  bool refreshNetworkDown = false;
  Duration refreshDelay = Duration.zero;
  final requests = <RequestOptions>[];

  @override
  Future<ResponseBody> fetch(
    RequestOptions options,
    Stream<Uint8List>? requestStream,
    Future<void>? cancelFuture,
  ) async {
    requests.add(options);

    if (options.path == ApiConstants.refresh) {
      refreshCalls++;
      await Future<void>.delayed(refreshDelay);
      if (refreshNetworkDown) throw Exception('ağ yok');
      final sent = (options.data as Map)['refreshToken'];
      if (sent != validRefresh) {
        return _json(401, {
          'status': 401,
          'title': 'Oturumun süresi doldu.',
          'code': 'invalid_refresh_token',
        });
      }
      validRefresh = 'refresh-${refreshCalls + 1}';
      return _json(200, {
        'accessToken': issuedAccess ?? validAccess,
        'accessTokenExpiresAt': '2026-12-02T12:15:00Z',
        'refreshToken': validRefresh,
        'refreshTokenExpiresAt': '2027-01-01T12:00:00Z',
      });
    }

    if (ApiConstants.publicPaths.contains(options.path)) {
      return _json(200, {'ok': true});
    }
    if (options.headers['Authorization'] == 'Bearer $validAccess') {
      return _json(200, {'path': options.path});
    }
    return _json(401, {'status': 401});
  }

  @override
  void close({bool force = false}) {}

  static ResponseBody _json(int status, Object body) => ResponseBody.fromString(
        jsonEncode(body),
        status,
        headers: {
          Headers.contentTypeHeader: [Headers.jsonContentType],
        },
      );

  int countPath(String path) => requests.where((r) => r.path == path).length;
}

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();

  late FakeBackend backend;
  late SecureStorageService storage;
  late Dio dio;
  late int expiredCalls;

  setUp(() {
    FlutterSecureStorage.setMockInitialValues({
      'access_token': 'access-1', // süresi dolmuş
      'refresh_token': 'refresh-1',
    });
    backend = FakeBackend();
    storage = SecureStorageService();
    expiredCalls = 0;
    dio = Dio(BaseOptions(baseUrl: 'http://test'))..httpClientAdapter = backend;
    dio.interceptors.add(
      AuthInterceptor(
        dio: dio,
        storage: storage,
        onSessionExpired: () => expiredCalls++,
      ),
    );
  });

  test('korunan isteğe Bearer token eklenir, public uca eklenmez', () async {
    backend.validAccess = 'access-1';

    await dio.get<dynamic>(ApiConstants.accounts);
    await dio.post<dynamic>(ApiConstants.otp, data: {'phone': '5550000000'});

    expect(backend.requests[0].headers['Authorization'], 'Bearer access-1');
    expect(backend.requests[1].headers.containsKey('Authorization'), isFalse);
  });

  test('401 → refresh → istek yeni token ile bir kez tekrarlanır', () async {
    final res = await dio.get<dynamic>(ApiConstants.accounts);

    expect(res.statusCode, 200);
    expect(backend.refreshCalls, 1);
    expect(backend.countPath(ApiConstants.accounts), 2);
    expect(backend.requests.last.headers['Authorization'], 'Bearer access-2');
    expect(await storage.getAccessToken(), 'access-2');
    expect(await storage.getRefreshToken(), 'refresh-2');
    expect(expiredCalls, 0);
  });

  test('aynı anda 401 alan istekler tek refresh paylaşır', () async {
    backend.refreshDelay = const Duration(milliseconds: 50);

    final results = await Future.wait([
      dio.get<dynamic>(ApiConstants.accounts),
      dio.get<dynamic>(ApiConstants.cards),
      dio.get<dynamic>(ApiConstants.me),
    ]);

    expect(results.map((r) => r.statusCode), everyElement(200));
    expect(backend.refreshCalls, 1);
    expect(expiredCalls, 0);
  });

  test('refresh 401 dönerse token\'lar silinir ve oturum biter', () async {
    backend.validRefresh = 'baska-cihazda-donduruldu';

    await expectLater(
      dio.get<dynamic>(ApiConstants.accounts),
      throwsA(isA<DioException>()
          .having((e) => e.response?.statusCode, 'status', 401)
          .having((e) => e.requestOptions.path, 'path', ApiConstants.accounts)),
    );
    expect(await storage.getAccessToken(), isNull);
    expect(await storage.getRefreshToken(), isNull);
    expect(expiredCalls, 1);
  });

  test('tekrarlanan istek yine 401 alırsa ikinci refresh yapılmaz', () async {
    // Refresh başarılı ama verdiği token'ı backend kabul etmiyor.
    backend.issuedAccess = 'gecersiz-token';

    await expectLater(
      dio.get<dynamic>(ApiConstants.accounts),
      throwsA(isA<DioException>()),
    );
    expect(backend.refreshCalls, 1);
    expect(backend.countPath(ApiConstants.accounts), 2);
  });

  test('refresh sırasında ağ hatası oturumu kapatmaz', () async {
    backend.refreshNetworkDown = true;

    await expectLater(
      dio.get<dynamic>(ApiConstants.accounts),
      throwsA(isA<DioException>()
          .having((e) => e.response?.statusCode, 'status', 401)),
    );
    expect(await storage.getRefreshToken(), 'refresh-1');
    expect(expiredCalls, 0);
  });

  test('refresh token yoksa refresh denenmez, oturum biter', () async {
    FlutterSecureStorage.setMockInitialValues({'access_token': 'access-1'});

    await expectLater(
      dio.get<dynamic>(ApiConstants.accounts),
      throwsA(isA<DioException>()),
    );
    expect(backend.refreshCalls, 0);
    expect(expiredCalls, 1);
  });
}
