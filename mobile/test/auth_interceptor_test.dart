import 'dart:convert';
import 'dart:typed_data';

import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';

import 'package:fincopilot/core/api/auth_interceptor.dart';
import 'package:fincopilot/core/constants/api_constants.dart';
import 'package:fincopilot/core/storage/secure_storage.dart';
import 'package:fincopilot/features/auth/presentation/screens/login_screen.dart';
import 'package:fincopilot/features/auth/presentation/screens/pin_screen.dart';
import 'package:fincopilot/features/chat/presentation/screens/chat_screen.dart';
import 'package:fincopilot/main.dart';
import 'package:fincopilot/router/app_router.dart';

class MemoryStorage extends SecureStorageService {
  MemoryStorage({this.access, this.refresh});

  String? access;
  String? refresh;

  @override
  Future<String?> getAccessToken() async => access;
  @override
  Future<void> setAccessToken(String token) async => access = token;
  @override
  Future<String?> getRefreshToken() async => refresh;
  @override
  Future<void> setRefreshToken(String token) async => refresh = token;
  @override
  Future<void> clearAuth() async => access = refresh = null;
  @override
  Future<bool> isOnboardingDone() async => true;
  @override
  Future<void> removeLegacyPin() async {}
}

/// Sahte backend: geçerli token "yeni", refresh davranışı testten gelir.
class FakeBackend implements HttpClientAdapter {
  FakeBackend(this.onRefresh);

  final Future<ResponseBody> Function() onRefresh;
  int refreshCalls = 0;

  static ResponseBody json(int status, Object body) => ResponseBody.fromString(
    jsonEncode(body),
    status,
    headers: {
      Headers.contentTypeHeader: [Headers.jsonContentType],
    },
  );

  @override
  Future<ResponseBody> fetch(
    RequestOptions options,
    Stream<Uint8List>? requestStream,
    Future<void>? cancelFuture,
  ) async {
    if (options.path == ApiConstants.refreshToken) {
      refreshCalls++;
      await Future<void>.delayed(const Duration(milliseconds: 5));
      return onRefresh();
    }
    return options.headers['Authorization'] == 'Bearer yeni'
        ? json(200, {'ok': true})
        : json(401, {'title': 'Unauthorized'});
  }

  @override
  void close({bool force = false}) {}
}

({Dio dio, SessionEvents session}) client(MemoryStorage s, FakeBackend b) {
  final dio = Dio(BaseOptions(baseUrl: 'http://api.test'))
    ..httpClientAdapter = b;
  final session = SessionEvents();
  dio.interceptors.add(AuthInterceptor(dio: dio, storage: s, session: session));
  return (dio: dio, session: session);
}

void main() {
  test('Aynı anda 401 alan istekler tek yenilemeyle devam eder', () async {
    final storage = MemoryStorage(access: 'eski', refresh: 'r1');
    final backend = FakeBackend(
      () async =>
          FakeBackend.json(200, {'accessToken': 'yeni', 'refreshToken': 'r2'}),
    );
    final c = client(storage, backend);

    final results = await Future.wait([
      c.dio.get<dynamic>('/accounts'),
      c.dio.get<dynamic>('/cards'),
    ]);

    expect(results.map((r) => r.statusCode), [200, 200]);
    expect(backend.refreshCalls, 1);
    expect(storage.refresh, 'r2');
  });

  test('Refresh reddedilirse oturum kapanır ve haber verilir', () async {
    final storage = MemoryStorage(access: 'eski', refresh: 'bitmis');
    final c = client(
      storage,
      FakeBackend(() async => FakeBackend.json(401, {'code': 'x'})),
    );
    var expired = 0;
    c.session.addListener(() => expired++);

    await expectLater(
      c.dio.get<dynamic>('/banks'),
      throwsA(isA<DioException>()),
    );

    expect(expired, 1);
    expect(storage.access, isNull);
    expect(storage.refresh, isNull);
  });

  test('Sunucu/ağ hatasında oturum silinmez', () async {
    final storage = MemoryStorage(access: 'eski', refresh: 'r1');
    final c = client(
      storage,
      FakeBackend(() async => FakeBackend.json(503, {'title': 'x'})),
    );
    var expired = 0;
    c.session.addListener(() => expired++);

    await expectLater(
      c.dio.get<dynamic>('/banks'),
      throwsA(isA<DioException>()),
    );

    expect(expired, 0);
    expect(storage.refresh, 'r1');
  });

  testWidgets('Oturumsuz korumalı ekran girişe yönlenir', (tester) async {
    final container = ProviderContainer(
      overrides: [secureStorageProvider.overrideWithValue(MemoryStorage())],
    );
    addTearDown(container.dispose);
    await tester.pumpWidget(
      UncontrolledProviderScope(
        container: container,
        child: const FinCopilotApp(),
      ),
    );

    container.read(routerProvider).go('/connect-bank');
    await tester.pump();
    await tester.pump(const Duration(milliseconds: 100));

    expect(find.byType(LoginScreen), findsOneWidget);
    await tester.pump(const Duration(seconds: 2)); // açılış zamanlayıcısı
  });

  testWidgets(
    'Cihazda oturum varken korumalı ekran önce kilit ekranını açar, kilitlenince geri döner',
    (tester) async {
      final container = ProviderContainer(
        overrides: [
          secureStorageProvider.overrideWithValue(
            MemoryStorage(access: 'eski', refresh: 'r1'),
          ),
        ],
      );
      addTearDown(container.dispose);
      await tester.pumpWidget(
        UncontrolledProviderScope(
          container: container,
          child: const FinCopilotApp(),
        ),
      );
      final router = container.read(routerProvider);

      // Kalıcı token var ama bu çalıştırmada PIN girilmedi.
      router.go('/chat');
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 600)); // sayfa geçişi
      expect(find.byType(PinScreen), findsOneWidget);
      final pin = tester.widget<PinScreen>(find.byType(PinScreen));
      expect((pin.mode, pin.from), (PinMode.unlock, '/chat'));

      // PIN ile açıldı.
      container.read(sessionEventsProvider).unlocked();
      router.go('/chat');
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 600)); // sayfa geçişi
      expect(find.byType(ChatScreen), findsOneWidget);

      // Uzun süre arka planda kaldı: kilitlenir.
      container.read(sessionEventsProvider).lock();
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 600)); // sayfa geçişi
      expect(find.byType(PinScreen), findsOneWidget);
      await tester.pump(const Duration(seconds: 2)); // açılış zamanlayıcısı
    },
  );
}
