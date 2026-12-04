import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';

import 'package:fincopilot/core/storage/secure_storage.dart';
import 'package:fincopilot/features/auth/presentation/screens/login_screen.dart';
import 'package:fincopilot/features/auth/presentation/screens/pin_screen.dart';
import 'package:fincopilot/features/onboarding/onboarding_screen.dart';
import 'package:fincopilot/main.dart';

/// Testte flutter_secure_storage'ın platform kanalı yok: bellek içi sahte depolama.
class FakeSecureStorage extends SecureStorageService {
  FakeSecureStorage({this.onboardingDone = false, this.refreshToken});

  final bool onboardingDone;
  final String? refreshToken;
  var legacyPinRemoved = false;

  @override
  Future<bool> isOnboardingDone() async => onboardingDone;

  @override
  Future<String?> getRefreshToken() async => refreshToken;

  @override
  Future<String?> getAccessToken() async => null;

  @override
  Future<void> removeLegacyPin() async => legacyPinRemoved = true;
}

Future<void> pumpApp(WidgetTester tester, FakeSecureStorage storage) async {
  await tester.pumpWidget(
    ProviderScope(
      overrides: [secureStorageProvider.overrideWithValue(storage)],
      child: const FinCopilotApp(),
    ),
  );
  // Açılış ekranı 1,5 sn bekleyip yönlendirir.
  await tester.pump(const Duration(milliseconds: 1600));
  await tester.pump(const Duration(milliseconds: 500));
}

void main() {
  testWidgets('Açılış ekranı uygulama adını gösterir', (tester) async {
    await tester.pumpWidget(
      ProviderScope(
        overrides: [secureStorageProvider.overrideWithValue(FakeSecureStorage())],
        child: const FinCopilotApp(),
      ),
    );

    expect(find.text('FinCopilot'), findsOneWidget);
    expect(find.text('Akıllı Finans Koçun'), findsOneWidget);

    await tester.pump(const Duration(seconds: 2)); // bekleyen zamanlayıcıyı bitir
  });

  testWidgets('İlk açılışta tanıtım ekranına gider', (tester) async {
    await pumpApp(tester, FakeSecureStorage());

    expect(find.byType(OnboardingScreen), findsOneWidget);
  });

  testWidgets('Tanıtımı görmüş ama oturumu yoksa girişe gider', (tester) async {
    await pumpApp(tester, FakeSecureStorage(onboardingDone: true));

    expect(find.byType(LoginScreen), findsOneWidget);
  });

  testWidgets('Cihazda oturum varsa kilit (PIN) ekranına gider, eski yerel PIN silinir', (
    tester,
  ) async {
    final storage = FakeSecureStorage(onboardingDone: true, refreshToken: 'r');
    await pumpApp(tester, storage);

    final pin = tester.widget<PinScreen>(find.byType(PinScreen));
    expect(pin.mode, PinMode.unlock);
    expect(find.text('PIN\'imi unuttum'), findsOneWidget);
    expect(storage.legacyPinRemoved, isTrue);
  });
}
