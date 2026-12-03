import 'package:dio/dio.dart';
import 'package:fincopilot/core/api/api_client.dart';
import 'package:fincopilot/core/constants/api_constants.dart';
import 'package:fincopilot/core/device/biometric_auth.dart';
import 'package:fincopilot/features/auth/presentation/screens/login_screen.dart';
import 'package:fincopilot/features/auth/presentation/screens/otp_screen.dart';
import 'package:fincopilot/features/auth/presentation/screens/pin_screen.dart';
import 'package:fincopilot/features/auth/presentation/screens/register_name_screen.dart';
import 'package:fincopilot/features/dashboard/presentation/screens/home_screen.dart';
import 'package:fincopilot/main.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:flutter_test/flutter_test.dart';

import 'auth_flow_test.dart' show FakeAuthBackend;

/// pin_code_fields'ın imleç animasyonu sonsuz döndüğü için pumpAndSettle
/// bitmez; sahte HTTP ve geçişler için sabit süre ilerlet.
Future<void> settle(WidgetTester tester) async {
  for (var i = 0; i < 10; i++) {
    await tester.pump(const Duration(milliseconds: 100));
  }
}

class _NoBiometric implements BiometricAuth {
  @override
  Future<bool> isAvailable() async => false;

  @override
  Future<bool> authenticate(String reason) async => false;
}

void main() {
  late FakeAuthBackend backend;

  Future<void> pumpApp(WidgetTester tester) async {
    final dio = Dio(BaseOptions(baseUrl: 'http://test'))
      ..httpClientAdapter = backend;
    await tester.pumpWidget(ProviderScope(
      overrides: [
        apiClientProvider.overrideWithValue(ApiClient(dio)),
        // Platform kanalına gitme; biyometri senaryoları ayrı dosyada.
        biometricAuthProvider.overrideWithValue(_NoBiometric()),
      ],
      child: const FinCopilotApp(),
    ));
    await tester.pump(const Duration(milliseconds: 1600)); // splash
    await settle(tester);
  }

  /// PinCodeTextField içindeki gizli TextField'a yazar.
  Future<void> typeCode(WidgetTester tester, Type screen, String code) async {
    await tester.enterText(
      find.descendant(of: find.byType(screen), matching: find.byType(TextField)),
      code,
    );
    await settle(tester);
  }

  setUp(() {
    backend = FakeAuthBackend();
  });

  testWidgets('kayıt: telefon → kod → ad → PIN ×2 → ana ekran', (tester) async {
    FlutterSecureStorage.setMockInitialValues({'onboarding_done': 'true'});
    await pumpApp(tester);
    expect(find.byType(LoginScreen), findsOneWidget);

    await tester.enterText(find.byKey(const Key('phoneField')), '0532 123 45 67');
    await tester.tap(find.text('Hesap Oluştur'));
    await settle(tester);
    expect(find.byType(OtpScreen), findsOneWidget);
    expect(find.textContaining('+90 532 123 45 67'), findsOneWidget);

    await typeCode(tester, OtpScreen, '123456');
    expect(find.byType(RegisterNameScreen), findsOneWidget);

    await tester.enterText(find.byKey(const Key('fullNameField')), 'Ayşe Yılmaz');
    await tester.tap(find.text('Devam'));
    await settle(tester);
    expect(find.text('PIN Oluştur'), findsOneWidget);

    await typeCode(tester, PinScreen, '123456'); // zayıf
    expect(find.textContaining('kolay tahmin'), findsOneWidget);

    await typeCode(tester, PinScreen, '482915');
    expect(find.text('PIN Onayla'), findsOneWidget);
    await typeCode(tester, PinScreen, '482915');

    expect(find.byType(HomeScreen), findsOneWidget);
    expect(backend.authCalls, [ApiConstants.otp, ApiConstants.register]);
    final register =
        backend.bodies[backend.calls.indexOf(ApiConstants.register)];
    expect(register['phone'], '+905321234567');
    expect(register['fullName'], 'Ayşe Yılmaz');
  });

  testWidgets('yeni cihazda giriş: PIN → SMS kodu → ana ekran', (tester) async {
    FlutterSecureStorage.setMockInitialValues({'onboarding_done': 'true'});
    backend.registered['+905321234567'] = '482915';
    await pumpApp(tester);

    await tester.enterText(find.byKey(const Key('phoneField')), '5321234567');
    await tester.tap(find.text('Giriş Yap'));
    await settle(tester);

    await typeCode(tester, PinScreen, '000001');
    expect(find.text('Telefon numarası veya PIN hatalı.'), findsOneWidget);

    await typeCode(tester, PinScreen, '482915');
    expect(find.byType(OtpScreen), findsOneWidget);

    await typeCode(tester, OtpScreen, '123456');
    expect(find.byType(HomeScreen), findsOneWidget);
    expect(backend.authCalls, [
      ApiConstants.login,
      ApiConstants.login,
      ApiConstants.otp,
      ApiConstants.login,
    ]);
  });

  testWidgets('oturum varken açılış: kilit ekranı, PIN ile giriş', (tester) async {
    FlutterSecureStorage.setMockInitialValues({
      'onboarding_done': 'true',
      'refresh_token': 'ref-eski',
      'phone': '+905321234567',
      'device_id': 'cihaz-1',
    });
    backend.registered['+905321234567'] = '482915';
    backend.knownDevices.add('+905321234567|cihaz-1');
    await pumpApp(tester);

    expect(find.text('Hoş Geldin'), findsOneWidget);
    await typeCode(tester, PinScreen, '482915');

    expect(find.byType(HomeScreen), findsOneWidget);
    expect(backend.authCalls, [ApiConstants.login]);
  });
}
