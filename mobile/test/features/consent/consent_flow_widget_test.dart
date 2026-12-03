import 'dart:async';

import 'package:dio/dio.dart';
import 'package:fincopilot/core/api/api_client.dart';
import 'package:fincopilot/core/device/biometric_auth.dart';
import 'package:fincopilot/core/links/links.dart';
import 'package:fincopilot/core/storage/secure_storage.dart';
import 'package:fincopilot/features/consent/presentation/screens/consent_progress_screen.dart';
import 'package:fincopilot/features/consent/presentation/screens/tckn_screen.dart';
import 'package:fincopilot/main.dart';
import 'package:fincopilot/router/app_router.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:flutter_test/flutter_test.dart';

import '../auth/biometric_lock_widget_test.dart' show FakeBiometric;
import '../auth/onboarding_flow_widget_test.dart' show settle;
import 'fake_consent_backend.dart';

void main() {
  late FakeConsentBackend backend;
  late StreamController<Uri> links;
  late List<Uri> opened;

  /// Oturumu açık, biyometriyle kilidi geçmiş kullanıcıyla Hesaplar sekmesi.
  Future<void> openAccounts(WidgetTester tester) async {
    FlutterSecureStorage.setMockInitialValues({
      'onboarding_done': 'true',
      'refresh_token': 'ref',
      'phone': '+905321234567',
      'biometric_unlock': 'on',
    });
    final dio = Dio(BaseOptions(baseUrl: 'http://test'))
      ..httpClientAdapter = backend;
    await tester.pumpWidget(
      ProviderScope(
        overrides: [
          apiClientProvider.overrideWithValue(ApiClient(dio)),
          biometricAuthProvider.overrideWithValue(FakeBiometric()),
          deepLinkSourceProvider.overrideWithValue(links.stream),
          externalUrlOpenerProvider.overrideWithValue((uri) async {
            opened.add(uri);
            return true;
          }),
        ],
        child: const FinCopilotApp(),
      ),
    );
    await tester.pump(const Duration(milliseconds: 1600)); // splash
    await settle(tester); // biyometri → ana ekran
    ProviderScope.containerOf(
      tester.element(find.byType(FinCopilotApp)),
    ).read(routerProvider).go('/accounts');
    await settle(tester);
  }

  Future<void> startConnect(
    WidgetTester tester, {
    bool decoupled = false,
  }) async {
    await tester.tap(find.text('Banka Bağla').last);
    await settle(tester);
    await tester.tap(find.text('Anadolu Bank'));
    await settle(tester);
    if (decoupled) {
      await tester.tap(find.text('Banka uygulaması'));
      await settle(tester);
    }
    await tester.tap(
      find.text(decoupled ? 'Onay İsteği Gönder' : 'Bankaya Git ve Onayla'),
    );
    await settle(tester);
  }

  Future<void> deepLink(WidgetTester tester, String query) async {
    links.add(Uri.parse('fincopilot://gkd-donus?$query'));
    await settle(tester);
  }

  String phaseTitle(WidgetTester tester) =>
      tester.widget<Text>(find.byKey(const Key('consentPhaseTitle'))).data!;

  setUp(() {
    backend = FakeConsentBackend();
    links = StreamController<Uri>.broadcast();
    opened = [];
  });

  tearDown(() => links.close());

  testWidgets(
    'Y akışı: TCKN istenir → banka sayfası açılır → dönüş → hazır → listede bağlı',
    (tester) async {
      await openAccounts(tester);
      expect(find.text('Henüz banka bağlanmadı'), findsOneWidget);

      await startConnect(tester);

      // tckn_required → TCKN ekranı
      expect(find.byType(TcknScreen), findsOneWidget);
      await tester.enterText(find.byKey(const Key('tcknField')), '12345678901');
      await tester.tap(find.text('Kaydet ve Devam Et'));
      await settle(tester);
      expect(
        find.text('Geçerli bir T.C. kimlik numarası gir.'),
        findsOneWidget,
      );

      await tester.enterText(find.byKey(const Key('tcknField')), '10000000146');
      await tester.tap(find.text('Kaydet ve Devam Et'));
      await settle(tester);

      // Banka sayfası tarayıcıda açıldı, ilerleme ekranı bekliyor
      expect(
        opened.single.toString(),
        'http://localhost:8090/gkd/R-1?drmKod=D-1',
      );
      expect(find.byType(ConsentProgressScreen), findsOneWidget);
      expect(phaseTitle(tester), 'Banka onayı bekleniyor');
      expect(await SecureStorageService().getPendingConsent(), 'c-1');

      // Banka onayladı ve uygulamaya döndü (aynı link iki kez gelse de tek callback)
      await deepLink(tester, 'rizaNo=R-1&drmKod=D-1&yetKod=YK');
      await deepLink(tester, 'rizaNo=R-1&drmKod=D-1&yetKod=YK');
      expect(backend.count('POST /consents/c-1/callback'), 1);
      expect(backend.calls, contains('POST /consents/c-1/callback'));
      expect(await SecureStorageService().getPendingConsent(), isNull);

      expect(
        phaseTitle(tester),
        anyOf('Bağlandı, hesapların getiriliyor', 'Hazır!'),
      );
      await tester.pump(ConsentProgressScreen.pollInterval);
      await settle(tester);
      expect(phaseTitle(tester), 'Hazır!');

      await tester.tap(find.text('Hesaplarıma git'));
      await settle(tester);
      expect(find.text('Anadolu Bank'), findsOneWidget);
      expect(find.textContaining('Bağlı'), findsOneWidget);
    },
  );

  testWidgets('A (ayrık) akışı: tarayıcı açılmaz, sorgu ile tamamlanır', (
    tester,
  ) async {
    backend.hasTckn = true;
    await openAccounts(tester);
    await startConnect(tester, decoupled: true);

    expect(opened, isEmpty);
    expect(phaseTitle(tester), 'Banka onayı bekleniyor');
    expect(find.textContaining('Anadolu Bank uygulamasını aç'), findsOneWidget);

    await tester.pump(ConsentProgressScreen.pollInterval); // bankada onaylandı
    await settle(tester);
    expect(phaseTitle(tester), 'Bağlandı, hesapların getiriliyor');

    await tester.pump(ConsentProgressScreen.pollInterval); // ilk yükleme bitti
    await settle(tester);
    expect(phaseTitle(tester), 'Hazır!');
    expect(
      backend.calls.where((c) => c.startsWith('POST /consents/')),
      isEmpty,
    );
  });

  testWidgets('bankada reddedildi (yetKod yok) → iptal nedeni gösterilir', (
    tester,
  ) async {
    backend.hasTckn = true;
    await openAccounts(tester);
    await startConnect(tester);

    await deepLink(tester, 'rizaNo=R-1&drmKod=D-1&rizaDrm=I&rizaIptDtyKod=08');

    expect(phaseTitle(tester), 'Bağlantı kurulamadı');
    expect(find.text('Bankaya girilen TCKN uyuşmadı'), findsOneWidget);
    expect(find.text('Tekrar dene'), findsOneWidget);
  });

  testWidgets('sahte/yanlış dönüş (drmKod uyuşmuyor) reddedilir', (
    tester,
  ) async {
    backend.hasTckn = true;
    await openAccounts(tester);
    await startConnect(tester);

    await deepLink(tester, 'rizaNo=R-1&drmKod=BASKA&yetKod=YK');

    expect(find.text('Banka onayı tamamlanamadı.'), findsOneWidget);
    expect(backend.consents['c-1']!['rizaDrm'], 'B');
  });

  testWidgets('bekleyen bağlantı yokken gelen dönüş', (tester) async {
    await openAccounts(tester);
    await deepLink(tester, 'rizaNo=R-9&drmKod=D-9&yetKod=YK');

    expect(
      find.textContaining('bekleyen bir bağlantı bulunamadı'),
      findsOneWidget,
    );
    expect(backend.calls.where((c) => c.contains('callback')), isEmpty);
  });

  testWidgets('bağlantı kaldırma onay ister ve listeyi günceller', (
    tester,
  ) async {
    backend.hasTckn = true;
    await openAccounts(tester);
    await startConnect(tester);
    await deepLink(tester, 'rizaNo=R-1&drmKod=D-1&yetKod=YK');
    await tester.pump(ConsentProgressScreen.pollInterval);
    await settle(tester);
    await tester.tap(find.text('Hesaplarıma git'));
    await settle(tester);

    await tester.tap(find.byTooltip('Seçenekler'));
    await settle(tester);
    await tester.tap(find.text('Bağlantıyı kaldır'));
    await settle(tester);
    expect(
      find.textContaining('bu bankadan yeni veri alınmayacak'),
      findsOneWidget,
    );

    await tester.tap(find.text('Kaldır'));
    await settle(tester);

    expect(backend.count('DELETE /consents/c-1'), 1);
    expect(find.text('İptal edildi'), findsOneWidget);
    expect(find.byTooltip('Seçenekler'), findsNothing);
  });
}
