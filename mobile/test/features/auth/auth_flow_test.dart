import 'dart:convert';
import 'dart:typed_data';

import 'package:dio/dio.dart';
import 'package:fincopilot/core/api/api_client.dart';
import 'package:fincopilot/core/api/api_exception.dart';
import 'package:fincopilot/core/constants/api_constants.dart';
import 'package:fincopilot/core/device/device_identity.dart';
import 'package:fincopilot/core/storage/secure_storage.dart';
import 'package:fincopilot/features/auth/application/auth_flow.dart';
import 'package:fincopilot/features/auth/data/auth_repository.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:flutter_test/flutter_test.dart';

/// Backend `/auth/*` davranışının küçük bir taklidi (Register.cs / Login.cs).
class FakeAuthBackend implements HttpClientAdapter {
  final registered = <String, String>{}; // telefon → PIN
  final knownDevices = <String>{}; // "telefon|deviceId"
  final challenges = <String, String>{}; // challengeId → telefon
  final consumed = <String>{};
  final calls = <String>[];

  /// Sadece `/auth/*` çağrıları (ana ekran açılınca `/consents` vb. de gider).
  List<String> get authCalls =>
      calls.where((c) => c.startsWith('/auth/')).toList();
  final bodies = <Map<String, dynamic>>[];
  int _seq = 0;

  @override
  Future<ResponseBody> fetch(
    RequestOptions o,
    Stream<Uint8List>? requestStream,
    Future<void>? cancelFuture,
  ) async {
    calls.add(o.path);
    final b = Map<String, dynamic>.from(o.data as Map? ?? {});
    bodies.add(b);
    final phone = b['phone'] as String?;

    switch (o.path) {
      case ApiConstants.otp:
        final id = 'ch-${++_seq}';
        challenges[id] = phone!;
        return _ok({'challengeId': id, 'expiresAt': '2026-12-02T12:03:00Z'});

      case ApiConstants.register:
        if (!_otpOk(b)) return _problem(400, 'otp_invalid');
        if (registered.containsKey(phone)) {
          return _problem(409, 'phone_already_registered');
        }
        consumed.add(b['challengeId'] as String);
        registered[phone!] = b['pin'] as String;
        knownDevices.add('$phone|${b['deviceId']}');
        return _tokens();

      case ApiConstants.login:
        if (registered[phone] != b['pin']) {
          return _problem(401, 'invalid_credentials');
        }
        final device = '$phone|${b['deviceId']}';
        if (!knownDevices.contains(device)) {
          if (b['code'] == null) {
            return _problem(403, 'device_verification_required');
          }
          if (!_otpOk(b)) return _problem(400, 'otp_invalid');
          consumed.add(b['challengeId'] as String);
          knownDevices.add(device);
        }
        return _tokens();
    }
    return _problem(404, 'not_found');
  }

  bool _otpOk(Map<String, dynamic> b) {
    final id = b['challengeId'] as String?;
    return id != null &&
        challenges[id] == b['phone'] &&
        !consumed.contains(id) &&
        b['code'] == '123456';
  }

  ResponseBody _tokens() => _ok({
        'accessToken': 'acc-${++_seq}',
        'accessTokenExpiresAt': '2026-12-02T12:15:00Z',
        'refreshToken': 'ref-$_seq',
        'refreshTokenExpiresAt': '2027-01-01T12:00:00Z',
      });

  static ResponseBody _ok(Object body) => _json(200, body);

  static ResponseBody _problem(int status, String code) =>
      _json(status, {'status': status, 'title': 'backend: $code', 'code': code});

  static ResponseBody _json(int status, Object body) => ResponseBody.fromString(
        jsonEncode(body),
        status,
        headers: {
          Headers.contentTypeHeader: [Headers.jsonContentType],
        },
      );

  @override
  void close({bool force = false}) {}
}

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();

  const phone = '+905321234567';
  late FakeAuthBackend backend;
  late SecureStorageService storage;
  late ProviderContainer container;

  AuthFlow flow() => container.read(authFlowProvider.notifier);
  AuthFlowState state() => container.read(authFlowProvider);

  setUp(() {
    FlutterSecureStorage.setMockInitialValues({});
    backend = FakeAuthBackend();
    storage = SecureStorageService();
    final dio = Dio(BaseOptions(baseUrl: 'http://test'))
      ..httpClientAdapter = backend;
    container = ProviderContainer(overrides: [
      secureStorageProvider.overrideWithValue(storage),
      apiClientProvider.overrideWithValue(ApiClient(dio)),
    ]);
  });

  tearDown(() => container.dispose());

  Future<void> registerUser() async {
    await flow().startRegister(phone);
    flow().setCode('123456');
    flow().setFullName('  Ayşe Yılmaz ');
    await flow().register('482915');
  }

  test('kayıt: otp → kod → ad → PIN → register; token ve telefon saklanır', () async {
    await registerUser();

    expect(backend.calls, [ApiConstants.otp, ApiConstants.register]);
    final body = backend.bodies.last;
    expect(body['fullName'], 'Ayşe Yılmaz');
    expect(body['platform'], anyOf('android', 'ios'));
    expect(body['deviceId'], matches(RegExp(r'^[0-9a-f-]{36}$')));
    expect(await storage.getRefreshToken(), isNotNull);
    expect(await storage.getPhone(), phone);
    expect(state().phone, isNull, reason: 'başarıdan sonra akış sıfırlanır');
  });

  test('kayıtlı cihazda giriş SMS istemez', () async {
    await registerUser();
    await storage.clearAuth();
    backend.calls.clear();

    flow().startLogin(phone);
    final result = await flow().login('482915');

    expect(result, LoginResult.success);
    expect(backend.calls, [ApiConstants.login]);
    expect(await storage.getAccessToken(), isNotNull);
  });

  test('yeni cihaz: login → device_verification_required → otp → kodlu login',
      () async {
    backend.registered[phone] = '482915'; // başka cihazda kayıt olmuş

    flow().startLogin(phone);
    final result = await flow().login('482915');

    expect(result, LoginResult.needsSmsCode);
    expect(state().mode, AuthFlowMode.verifyDevice);
    expect(await storage.getAccessToken(), isNull);

    await flow().verifyDevice('123456');

    expect(backend.calls,
        [ApiConstants.login, ApiConstants.otp, ApiConstants.login]);
    expect(backend.bodies.last['code'], '123456');
    expect(backend.bodies.last['pin'], '482915');
    expect(await storage.getAccessToken(), isNotNull);
  });

  test('yanlış PIN → invalid_credentials, Türkçe mesaj', () async {
    backend.registered[phone] = '482915';
    flow().startLogin(phone);

    await expectLater(
      flow().login('000001'),
      throwsA(isA<ApiException>()
          .having((e) => e.code, 'code', 'invalid_credentials')
          .having((e) => e.message, 'message', 'Telefon numarası veya PIN hatalı.')),
    );
  });

  test('kayıtta numara zaten kayıtlıysa aynı kodla girişe geçilir', () async {
    backend.registered[phone] = '482915';

    await flow().startRegister(phone);
    flow().setCode('123456');
    flow().setFullName('Ayşe');
    await expectLater(
      flow().register('482915'),
      throwsA(isA<ApiException>()
          .having((e) => e.code, 'code', 'phone_already_registered')),
    );
    expect(state().mode, AuthFlowMode.login);

    final result = await flow().login('482915');

    expect(result, LoginResult.success, reason: 'kod tekrar istenmez');
    expect(backend.calls.where((c) => c == ApiConstants.otp), hasLength(1));
  });

  test('deviceId bir kez üretilir ve saklanır', () async {
    final device = container.read(deviceIdentityProvider);
    final first = await device.deviceId();

    expect(await storage.getDeviceId(), first);
    expect(await DeviceIdentity(storage).deviceId(), first);
  });

  test('logout sunucuya ulaşamasa da token\'ları siler', () async {
    await registerUser();
    await container.read(authRepositoryProvider).logout(); // fake 404 döner

    expect(await storage.getRefreshToken(), isNull);
    expect(await storage.getDeviceId(), isNotNull, reason: 'cihaz kimliği kalır');
    expect(await storage.getPhone(), phone);
  });
}
