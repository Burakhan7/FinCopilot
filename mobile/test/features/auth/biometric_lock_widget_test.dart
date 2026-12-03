import 'package:dio/dio.dart';
import 'package:fincopilot/core/api/api_client.dart';
import 'package:fincopilot/core/constants/api_constants.dart';
import 'package:fincopilot/core/device/biometric_auth.dart';
import 'package:fincopilot/core/storage/secure_storage.dart';
import 'package:fincopilot/features/auth/presentation/screens/pin_screen.dart';
import 'package:fincopilot/features/dashboard/presentation/screens/home_screen.dart';
import 'package:fincopilot/main.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:flutter_test/flutter_test.dart';

import 'auth_flow_test.dart' show FakeAuthBackend;
import 'onboarding_flow_widget_test.dart' show settle;

class FakeBiometric implements BiometricAuth {
  FakeBiometric({this.available = true, this.succeeds = true});

  bool available;
  bool succeeds;
  int prompts = 0;

  @override
  Future<bool> isAvailable() async => available;

  @override
  Future<bool> authenticate(String reason) async {
    prompts++;
    return succeeds;
  }
}

const phone = '+905321234567';

void main() {
  late FakeAuthBackend backend;
  late FakeBiometric biometric;

  Future<void> pumpApp(WidgetTester tester) async {
    final dio = Dio(BaseOptions(baseUrl: 'http://test'))
      ..httpClientAdapter = backend;
    await tester.pumpWidget(ProviderScope(
      overrides: [
        apiClientProvider.overrideWithValue(ApiClient(dio)),
        biometricAuthProvider.overrideWithValue(biometric),
      ],
      child: const FinCopilotApp(),
    ));
    await tester.pump(const Duration(milliseconds: 1600)); // splash
    await settle(tester);
  }

  Future<void> typePin(WidgetTester tester, String pin) async {
    await tester.enterText(
      find.descendant(
          of: find.byType(PinScreen), matching: find.byType(TextField)),
      pin,
    );
    await settle(tester);
  }

  /// Oturumu olan, bu cihazı kayıtlı kullanıcı.
  void signedIn({String? biometric}) {
    FlutterSecureStorage.setMockInitialValues({
      'onboarding_done': 'true',
      'refresh_token': 'ref-eski',
      'phone': phone,
      'device_id': 'cihaz-1',
      'biometric_unlock': ?biometric,
    });
    backend.registered[phone] = '482915';
    backend.knownDevices.add('$phone|cihaz-1');
  }

  setUp(() {
    backend = FakeAuthBackend();
    biometric = FakeBiometric();
  });

  testWidgets('biyometri açık: açılışta sorar, başarılıysa login yapmadan girer',
      (tester) async {
    signedIn(biometric: 'on');
    await pumpApp(tester);

    expect(biometric.prompts, 1);
    expect(find.byType(HomeScreen), findsOneWidget);
    expect(backend.authCalls, isEmpty, reason: 'sunucuda yeni oturum açılmamalı');
  });

  testWidgets('biyometri başarısız: PIN ile giriş yapılabilir, tekrar dene butonu var',
      (tester) async {
    signedIn(biometric: 'on');
    biometric.succeeds = false;
    await pumpApp(tester);

    expect(find.text('Hoş Geldin'), findsOneWidget);
    expect(find.byKey(const Key('biometricButton')), findsOneWidget);

    await typePin(tester, '482915');

    expect(find.byType(HomeScreen), findsOneWidget);
    expect(backend.authCalls, [ApiConstants.login]);
    expect(find.text('Biyometrik kilit'), findsNothing,
        reason: 'tercih zaten verilmiş, tekrar sorulmaz');
  });

  testWidgets('biyometri kapalıysa açılışta sormaz', (tester) async {
    signedIn(biometric: 'off');
    await pumpApp(tester);

    expect(biometric.prompts, 0);
    expect(find.byKey(const Key('biometricButton')), findsNothing);
  });

  testWidgets('girişten sonra bir kez sorar; "Kullan" + doğrulama → açılır',
      (tester) async {
    signedIn();
    await pumpApp(tester);
    await typePin(tester, '482915');

    expect(find.text('Biyometrik kilit'), findsOneWidget);
    await tester.tap(find.text('Kullan'));
    await settle(tester);

    expect(find.byType(HomeScreen), findsOneWidget);
    expect(biometric.prompts, 1);
    expect(await SecureStorageService().getBiometricUnlock(), isTrue);
  });

  testWidgets('"Şimdi değil" → kapalı kaydedilir', (tester) async {
    signedIn();
    await pumpApp(tester);
    await typePin(tester, '482915');

    await tester.tap(find.text('Şimdi değil'));
    await settle(tester);

    expect(find.byType(HomeScreen), findsOneWidget);
    expect(biometric.prompts, 0);
    expect(await SecureStorageService().getBiometricUnlock(), isFalse);
  });

  testWidgets('cihazda biyometri yoksa sormadan girer', (tester) async {
    signedIn();
    biometric.available = false;
    await pumpApp(tester);
    await typePin(tester, '482915');

    expect(find.text('Biyometrik kilit'), findsNothing);
    expect(find.byType(HomeScreen), findsOneWidget);
    expect(await SecureStorageService().getBiometricUnlock(), isNull);
  });

  testWidgets('başka numarayla giriş önceki biyometri tercihini sıfırlar',
      (tester) async {
    signedIn(biometric: 'on');
    biometric.succeeds = false; // kilitte kalsın
    const other = '+905559876543';
    backend.registered[other] = '739104';
    backend.knownDevices.add('$other|cihaz-1');
    await pumpApp(tester);

    await tester.tap(find.text('Farklı numarayla giriş yap'));
    await settle(tester);
    await tester.enterText(find.byKey(const Key('phoneField')), '5559876543');
    await tester.tap(find.text('Giriş Yap'));
    await settle(tester);
    await typePin(tester, '739104');

    expect(find.text('Biyometrik kilit'), findsOneWidget,
        reason: 'yeni kullanıcıya tekrar sorulur');
  });
}
