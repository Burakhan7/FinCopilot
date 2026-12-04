import 'dart:typed_data';

import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:go_router/go_router.dart';

import 'package:fincopilot/core/api/api_client.dart';
import 'package:fincopilot/core/api/auth_interceptor.dart';
import 'package:fincopilot/core/constants/api_constants.dart';
import 'package:fincopilot/core/storage/secure_storage.dart';
import 'package:fincopilot/features/auth/data/auth_repository.dart';
import 'package:fincopilot/features/consent/data/consent_repository.dart';
import 'package:fincopilot/features/dashboard/data/overview_repository.dart';
import 'package:fincopilot/features/dashboard/presentation/screens/home_screen.dart';
import 'package:fincopilot/main.dart';

class MemoryStorage extends SecureStorageService {
  final values = <String, String?>{
    'access': 'a',
    'refresh': 'r',
    'phone': '5551234567',
    'consent': 'riza-1',
    'device': 'cihaz-1',
  };

  @override
  Future<String?> getAccessToken() async => values['access'];
  @override
  Future<String?> getRefreshToken() async => values['refresh'];
  @override
  Future<String?> getPhone() async => values['phone'];
  @override
  Future<String?> getPendingConsentId() async => values['consent'];
  @override
  Future<String> getOrCreateDeviceId() async => values['device']!;
  @override
  Future<void> clearAuth() async => values['access'] = values['refresh'] = null;
  @override
  Future<void> clearUser() async {
    await clearAuth();
    values['phone'] = values['consent'] = null;
  }
}

/// /auth/logout'a gelen istekleri sayar; [fail] ise bağlantı hatası verir.
class LogoutBackend implements HttpClientAdapter {
  LogoutBackend({this.fail = false});

  final bool fail;
  final paths = <String>[];

  @override
  Future<ResponseBody> fetch(
    RequestOptions options,
    Stream<Uint8List>? requestStream,
    Future<void>? cancelFuture,
  ) async {
    paths.add(options.path);
    if (fail) {
      throw DioException.connectionError(
        requestOptions: options,
        reason: 'ağ yok',
      );
    }
    return ResponseBody.fromString('', 204);
  }

  @override
  void close({bool force = false}) {}
}

AuthRepository repo(MemoryStorage storage, LogoutBackend backend, SessionEvents session) {
  final dio = Dio()..httpClientAdapter = backend;
  return AuthRepository(ApiClient(dio), storage, PendingSignIn()..phone = '5551234567', session);
}

class FakeAuth implements AuthRepository {
  int signOuts = 0;

  @override
  Future<void> signOut() async => signOuts++;

  @override
  dynamic noSuchMethod(Invocation invocation) => super.noSuchMethod(invocation);
}

void main() {
  setUpAll(initLocale);

  test('Çıkış oturumu sunucuda kapatır, cihazdan oturumu ve telefonu siler', () async {
    final storage = MemoryStorage();
    final backend = LogoutBackend();
    final session = SessionEvents()..unlocked();

    await repo(storage, backend, session).signOut();

    expect(backend.paths, [ApiConstants.logout]);
    expect(await storage.getRefreshToken(), isNull);
    expect(await storage.getPhone(), isNull);
    expect(await storage.getPendingConsentId(), isNull);
    expect(await storage.getOrCreateDeviceId(), 'cihaz-1');
    expect(session.isUnlocked, isFalse);
  });

  test('Sunucuya ulaşılamasa da cihazda çıkış yapılır', () async {
    final storage = MemoryStorage();
    final session = SessionEvents()..unlocked();

    await repo(storage, LogoutBackend(fail: true), session).signOut();

    expect(await storage.getRefreshToken(), isNull);
    expect(session.isUnlocked, isFalse);
  });

  testWidgets('Ana sayfadan onayla çıkılır ve girişe dönülür', (tester) async {
    final auth = FakeAuth();
    final router = GoRouter(
      initialLocation: '/home',
      routes: [
        GoRoute(path: '/home', builder: (_, _) => const HomeScreen()),
        GoRoute(
          path: '/login',
          name: 'login',
          builder: (_, _) => const Scaffold(body: Text('sayfa:giris')),
        ),
      ],
    );
    await tester.pumpWidget(
      ProviderScope(
        overrides: [
          authRepositoryProvider.overrideWithValue(auth),
          overviewProvider.overrideWith((ref) async => throw UnimplementedError()),
          bankRefreshProvider.overrideWith((ref) async => 0),
        ],
        child: MaterialApp.router(routerConfig: router),
      ),
    );
    await tester.pump();

    await tester.tap(find.byTooltip('Hesap'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Çıkış yap'));
    await tester.pumpAndSettle();

    // Vazgeç: hiçbir şey olmaz.
    await tester.tap(find.text('Vazgeç'));
    await tester.pumpAndSettle();
    expect(auth.signOuts, 0);

    await tester.tap(find.byTooltip('Hesap'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Çıkış yap'));
    await tester.pumpAndSettle();
    await tester.tap(find.widgetWithText(TextButton, 'Çıkış yap'));
    await tester.pumpAndSettle();

    expect(auth.signOuts, 1);
    expect(find.text('sayfa:giris'), findsOneWidget);
  });
}
