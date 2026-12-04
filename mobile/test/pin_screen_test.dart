import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:go_router/go_router.dart';

import 'package:fincopilot/core/api/api_exception.dart';
import 'package:fincopilot/features/auth/data/auth_repository.dart';
import 'package:fincopilot/features/auth/presentation/screens/pin_screen.dart';

/// Backend yerine: çağrıları kaydeder, sırayla verilen hataları fırlatır.
class FakeAuth implements AuthRepository {
  final calls = <String>[];
  final errors = <ApiException>[];

  Future<void> _call(String name) async {
    calls.add(name);
    if (errors.isNotEmpty) throw errors.removeAt(0);
  }

  @override
  Future<void> register(String pin) => _call('register:$pin');
  @override
  Future<void> login(String pin) => _call('login:$pin');
  @override
  Future<void> unlock(String pin) => _call('unlock:$pin');
  @override
  Future<void> resetPin(String newPin) => _call('reset:$newPin');
  @override
  Future<String?> savedPhone() async => '5301234567';
  @override
  Future<void> requestOtp(
    String phone, {
    OtpPurpose purpose = OtpPurpose.signIn,
  }) => _call('otp:$phone:${purpose.name}');
  @override
  Future<void> signOutLocally() => _call('signout');

  @override
  dynamic noSuchMethod(Invocation invocation) => super.noSuchMethod(invocation);
}

Future<FakeAuth> pumpPin(WidgetTester tester, String location) async {
  final auth = FakeAuth();
  Widget page(String name) => Scaffold(body: Text('sayfa:$name'));
  final router = GoRouter(
    initialLocation: location,
    routes: [
      GoRoute(
        path: '/pin',
        name: 'pin',
        builder: (_, s) => PinScreen(
          mode: PinMode.parse(s.uri.queryParameters['mode']),
          from: s.uri.queryParameters['from'],
        ),
      ),
      GoRoute(path: '/home', name: 'home', builder: (_, _) => page('home')),
      GoRoute(path: '/login', name: 'login', builder: (_, _) => page('login')),
      GoRoute(path: '/otp', name: 'otp', builder: (_, _) => page('otp')),
      GoRoute(path: '/chat', builder: (_, _) => page('chat')),
    ],
  );
  await tester.pumpWidget(
    ProviderScope(
      overrides: [authRepositoryProvider.overrideWithValue(auth)],
      child: MaterialApp.router(routerConfig: router),
    ),
  );
  await settle(tester);
  return auth;
}

/// PIN alanında sürekli imleç animasyonu var; pumpAndSettle bitmez.
Future<void> settle(WidgetTester tester) async {
  for (var i = 0; i < 5; i++) {
    await tester.pump(const Duration(milliseconds: 100));
  }
}

Future<void> enterPin(WidgetTester tester, String pin) async {
  await tester.enterText(find.byType(TextFormField), pin);
  await settle(tester);
}

const _wrongPin = ApiException(
  message: 'PIN hatalı. 4 deneme hakkın kaldı.',
  statusCode: 401,
  code: 'invalid_pin',
);

void main() {
  testWidgets('Yeni PIN iki kez girilir, kolay PIN yerelde reddedilir', (
    tester,
  ) async {
    final auth = await pumpPin(tester, '/pin?mode=create');

    await enterPin(tester, '111111');
    expect(find.textContaining('kolay tahmin'), findsOneWidget);
    expect(find.text('PIN Oluştur'), findsOneWidget);

    await enterPin(tester, '482915');
    expect(find.text('PIN Onayla'), findsOneWidget);
    await enterPin(tester, '482915');

    expect(auth.calls, ['register:482915']);
    expect(find.text('sayfa:home'), findsOneWidget);
  });

  testWidgets('Onay eşleşmezse baştan istenir, backend çağrılmaz', (
    tester,
  ) async {
    final auth = await pumpPin(tester, '/pin?mode=reset');

    expect(find.text('Yeni PIN Belirle'), findsOneWidget);
    await enterPin(tester, '482915');
    await enterPin(tester, '482916');

    expect(find.text('PIN eşleşmedi. Tekrar dene.'), findsOneWidget);
    expect(find.text('Yeni PIN Belirle'), findsOneWidget);
    expect(auth.calls, isEmpty);
  });

  testWidgets('Kilit: yanlış PIN backend mesajını gösterir, doğru PIN geldiği ekrana döner', (
    tester,
  ) async {
    final auth = await pumpPin(tester, '/pin?mode=unlock&from=/chat');
    auth.errors.add(_wrongPin);

    await enterPin(tester, '999999');
    expect(find.text('PIN hatalı. 4 deneme hakkın kaldı.'), findsOneWidget);

    await enterPin(tester, '482915');
    expect(auth.calls, ['unlock:999999', 'unlock:482915']);
    expect(find.text('sayfa:chat'), findsOneWidget);
  });

  testWidgets('Oturum backend\'de kapanmışsa girişe gider', (tester) async {
    final auth = await pumpPin(tester, '/pin?mode=unlock');
    auth.errors.add(
      const ApiException(
        message: 'x',
        statusCode: 401,
        code: 'invalid_refresh_token',
      ),
    );

    await enterPin(tester, '482915');

    expect(find.text('sayfa:login'), findsOneWidget);
  });

  testWidgets('PIN\'imi unuttum SMS kodunu sıfırlama amacıyla ister', (
    tester,
  ) async {
    final auth = await pumpPin(tester, '/pin?mode=unlock');

    await tester.tap(find.text('PIN\'imi unuttum'));
    await settle(tester);

    expect(auth.calls, ['otp:5301234567:resetPin']);
    expect(find.text('sayfa:otp'), findsOneWidget);
  });

  testWidgets('Yeni PIN ekranında "unuttum" yok', (tester) async {
    await pumpPin(tester, '/pin?mode=create');

    expect(find.text('PIN\'imi unuttum'), findsNothing);
    expect(find.text('Başka numarayla giriş yap'), findsNothing);
  });

  test('Kolay PIN kuralı backend ile aynı', () {
    for (final weak in ['000000', '111111', '123456', '654321', '456789']) {
      expect(isWeakPin(weak), isTrue, reason: weak);
    }
    for (final ok in ['482915', '112233', '135790']) {
      expect(isWeakPin(ok), isFalse, reason: ok);
    }
  });
}
