import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:go_router/go_router.dart';

import 'package:fincopilot/core/api/api_exception.dart';
import 'package:fincopilot/core/utils/tckn.dart';
import 'package:fincopilot/features/auth/data/auth_repository.dart';
import 'package:fincopilot/features/consent/data/consent_repository.dart';
import 'package:fincopilot/features/consent/presentation/screens/tckn_edit_screen.dart';

class FakeAuth implements AuthRepository {
  final calls = <String>[];

  @override
  Future<String?> savedPhone() async => '5301234567';
  @override
  Future<void> requestOtp(
    String phone, {
    OtpPurpose purpose = OtpPurpose.signIn,
  }) async => calls.add('otp:${purpose.name}');
  @override
  Future<String> verifyOtpForTicket(String code) async {
    calls.add('verify:$code');
    return 'bilet';
  }

  @override
  dynamic noSuchMethod(Invocation invocation) => super.noSuchMethod(invocation);
}

class FakeConsents implements ConsentRepository {
  final calls = <String>[];
  final errors = <ApiException>[];

  @override
  Future<Me> me() async => const Me(hasTckn: true, tcknMasked: '100******14');
  @override
  Future<void> changeTckn(
    String tckn, {
    required String pin,
    required String verificationToken,
  }) async {
    calls.add('change:$tckn:$pin:$verificationToken');
    if (errors.isNotEmpty) throw errors.removeAt(0);
  }

  @override
  dynamic noSuchMethod(Invocation invocation) => super.noSuchMethod(invocation);
}

/// Algoritmaya uygun bir numara (test kullanıcısı Mehmet).
const _validTckn = '10000000214';

Future<(FakeAuth, FakeConsents)> pumpEdit(WidgetTester tester) async {
  final auth = FakeAuth();
  final consents = FakeConsents();
  final router = GoRouter(
    initialLocation: '/tckn',
    routes: [
      GoRoute(path: '/tckn', builder: (_, _) => const TcknEditScreen()),
      GoRoute(
        path: '/connect-bank',
        name: 'connectBank',
        builder: (_, _) => const Scaffold(body: Text('sayfa:banka')),
      ),
    ],
  );
  await tester.pumpWidget(
    ProviderScope(
      overrides: [
        authRepositoryProvider.overrideWithValue(auth),
        consentRepositoryProvider.overrideWithValue(consents),
      ],
      child: MaterialApp.router(routerConfig: router),
    ),
  );
  await tester.pumpAndSettle();
  return (auth, consents);
}

Finder field(String label) => find.widgetWithText(TextFormField, label);

void main() {
  test('TCKN algoritması', () {
    expect(isValidTckn(_validTckn), isTrue);
    expect(isValidTckn('12345678901'), isFalse); // kontrol haneleri tutmuyor
    expect(isValidTckn('01234567890'), isFalse); // 0 ile başlayamaz
    expect(isValidTckn('1000000021'), isFalse); // 10 hane
  });

  testWidgets('Geçersiz numarayla SMS istenmez', (tester) async {
    final (auth, _) = await pumpEdit(tester);

    expect(find.text('Kayıtlı numara: 100******14'), findsOneWidget);
    await tester.enterText(field('Yeni T.C. kimlik numarası'), '12345678901');
    await tester.tap(find.text('SMS kodu gönder'));
    await tester.pumpAndSettle();

    expect(find.text('Geçerli bir T.C. kimlik numarası gir.'), findsOneWidget);
    expect(auth.calls, isEmpty);
  });

  testWidgets('SMS + PIN ile değişir; yanlış PIN\'de bilet yeniden kullanılır', (
    tester,
  ) async {
    final (auth, consents) = await pumpEdit(tester);
    consents.errors.add(
      const ApiException(
        message: 'PIN hatalı. 4 deneme hakkın kaldı.',
        statusCode: 403,
        code: 'invalid_pin',
      ),
    );

    await tester.enterText(field('Yeni T.C. kimlik numarası'), _validTckn);
    await tester.tap(find.text('SMS kodu gönder'));
    await tester.pumpAndSettle();
    expect(auth.calls, ['otp:changeTckn']);

    await tester.enterText(field('SMS kodu'), '123456');
    await tester.enterText(field('PIN'), '999999');
    await tester.tap(find.text('Kaydet'));
    await tester.pumpAndSettle();
    expect(find.text('PIN hatalı. 4 deneme hakkın kaldı.'), findsOneWidget);

    await tester.enterText(field('PIN'), '482915');
    await tester.tap(find.text('Kaydet'));
    await tester.pumpAndSettle();

    // Kod bir kez doğrulandı; ikinci denemede aynı bilet kullanıldı.
    expect(auth.calls, ['otp:changeTckn', 'verify:123456']);
    expect(consents.calls, [
      'change:$_validTckn:999999:bilet',
      'change:$_validTckn:482915:bilet',
    ]);
    expect(find.text('sayfa:banka'), findsOneWidget);
  });

  testWidgets('Bağlı banka varken backend hatası gösterilir', (tester) async {
    final (_, consents) = await pumpEdit(tester);
    consents.errors.add(
      const ApiException(
        message:
            'Bağlı bankan varken kimlik numarası değiştirilemez. Önce bağlantıları kaldır.',
        statusCode: 409,
        code: 'tckn_change_blocked',
      ),
    );

    await tester.enterText(field('Yeni T.C. kimlik numarası'), _validTckn);
    await tester.tap(find.text('SMS kodu gönder'));
    await tester.pumpAndSettle();
    await tester.enterText(field('SMS kodu'), '123456');
    await tester.enterText(field('PIN'), '482915');
    await tester.tap(find.text('Kaydet'));
    await tester.pumpAndSettle();

    expect(find.textContaining('Bağlı bankan varken'), findsOneWidget);
  });
}
