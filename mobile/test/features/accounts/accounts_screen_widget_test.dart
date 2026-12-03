import 'dart:async';

import 'package:dio/dio.dart';
import 'package:fincopilot/core/api/api_client.dart';
import 'package:fincopilot/core/device/biometric_auth.dart';
import 'package:fincopilot/core/links/links.dart';
import 'package:fincopilot/core/theme/app_colors.dart';
import 'package:fincopilot/main.dart';
import 'package:fincopilot/router/app_router.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:flutter_test/flutter_test.dart';

import '../auth/biometric_lock_widget_test.dart' show FakeBiometric;
import '../auth/onboarding_flow_widget_test.dart' show settle;
import '../consent/fake_consent_backend.dart';

String ymd(DateTime d) =>
    '${d.year}-${d.month.toString().padLeft(2, '0')}-${d.day.toString().padLeft(2, '0')}';

void main() {
  late FakeConsentBackend backend;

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
          deepLinkSourceProvider.overrideWithValue(const Stream.empty()),
        ],
        child: const FinCopilotApp(),
      ),
    );
    await tester.pump(const Duration(milliseconds: 1600));
    await settle(tester);
    ProviderScope.containerOf(
      tester.element(find.byType(FinCopilotApp)),
    ).read(routerProvider).go('/accounts');
    await settle(tester);
  }

  /// Bağlı (K) ya da ilk yüklemesi süren bir Anadolu Bank bağlantısı.
  void connected({String syncStatus = 'succeeded'}) {
    backend.consents['c-1'] = {
      'id': 'c-1',
      'hhsKod': '9001',
      'bankName': 'Anadolu Bank',
      'rizaDrm': 'K',
      'durum': 'Bağlı',
      'gkdYontem': 'Y',
      'iptalNedeni': null,
      'lastSync': {
        'kind': 'backfill',
        'status': syncStatus,
        'startedAt': '2026-12-03T10:00:00Z',
        'finishedAt': syncStatus == 'running' ? null : '2026-12-03T10:02:00Z',
      },
    };
  }

  setUp(() => backend = FakeConsentBackend());

  testWidgets(
    'hesaplar bakiye ve KMH ile, kredi kartı ekstresiyle listelenir',
    (tester) async {
      connected();
      final due = DateTime.now().add(const Duration(days: 2));
      backend.accounts = [
        {
          'id': 'a-1',
          'hhsKod': '9001',
          'bankName': 'Anadolu Bank',
          'hspNoMasked': 'TR12 **** **** 3456',
          'name': 'Maaş Hesabı',
          'paraBirimi': 'TRY',
          'hspTip': 'BIREYSEL',
          'balance': {
            'bkyTtr': 12345.67,
            'kulKrdTtr': 5000,
            'paraBirimi': 'TRY',
            'bkyZmn': '2026-12-03T09:30:00Z',
          },
        },
        {
          'id': 'a-2',
          'hhsKod': '9001',
          'bankName': 'Anadolu Bank',
          'hspNoMasked': null,
          'name': null,
          'paraBirimi': 'TRY',
          'hspTip': null,
          'balance': {
            'bkyTtr': -250,
            'kulKrdTtr': null,
            'paraBirimi': 'TRY',
            'bkyZmn': '2026-12-03T09:30:00Z',
          },
        },
        {
          'id': 'a-3',
          'hhsKod': '9001',
          'bankName': 'Anadolu Bank',
          'hspNoMasked': null,
          'name': 'Döviz',
          'paraBirimi': 'USD',
          'hspTip': null,
          'balance': null,
        },
      ];
      backend.cards = [
        {
          'id': 'k-1',
          'hhsKod': '9001',
          'bankName': 'Anadolu Bank',
          'sonNo': '4321',
          'kartTipi': 'K',
          'name': 'Bonus Kart',
          'lastStatement': {
            'statementDate': '2026-11-25',
            'dueDate': ymd(due),
            'periodDebt': 8420.5,
            'minPayment': 2526.15,
            'creditLimit': 20000,
            'usedLimit': 9000,
          },
        },
        {
          'id': 'k-2',
          'hhsKod': '9001',
          'bankName': 'Anadolu Bank',
          'sonNo': '1111',
          'kartTipi': 'B',
          'name': null,
          'lastStatement': null,
        },
      ];

      await openAccounts(tester);

      expect(find.text('Maaş Hesabı'), findsOneWidget);
      expect(find.text('Anadolu Bank · TR12 **** **** 3456'), findsOneWidget);
      expect(find.text('12.345,67 ₺'), findsOneWidget);
      expect(find.text('Kullanılabilir KMH: 5.000,00 ₺'), findsOneWidget);

      final negative = tester.widget<Text>(
        find.byKey(const Key('balance-a-2')),
      );
      expect(negative.data, '-250,00 ₺');
      expect(negative.style?.color, AppColors.error);
      expect(find.text('Vadesiz hesap'), findsOneWidget, reason: 'adı yoksa');
      expect(find.text('Bakiye bekleniyor'), findsOneWidget);

      await tester.scrollUntilVisible(find.text('Bonus Kart'), 200);
      expect(
        find.text('Anadolu Bank · •••• 4321 · Kredi kartı'),
        findsOneWidget,
      );
      expect(find.text('8.420,50 ₺'), findsOneWidget);
      expect(find.text('2.526,15 ₺'), findsOneWidget);
      expect(
        tester.widget<Text>(find.byKey(const Key('dueDate'))).data,
        endsWith('2 gün kaldı'),
      );
      expect(
        find.text('Kullanılan limit 9.000,00 ₺ / 20.000,00 ₺'),
        findsOneWidget,
      );
      expect(
        find.text('Banka kartı'),
        findsOneWidget,
        reason: 'adı yoksa tipi',
      );

      await tester.scrollUntilVisible(find.text('Banka bağlantıları'), 200);
      expect(find.text('Banka bağlantıları'), findsOneWidget);
    },
  );

  testWidgets('ilk yükleme sürerken boş liste "getiriliyor" der', (
    tester,
  ) async {
    connected(syncStatus: 'running');
    await openAccounts(tester);

    expect(find.textContaining('Hesapların getiriliyor'), findsOneWidget);
    expect(find.text('Kartların getiriliyor.'), findsOneWidget);
  });

  testWidgets(
    'hesaplar alınamazsa bölümde hata ve tekrar dene; kartlar etkilenmez',
    (tester) async {
      connected();
      backend.accountsError = true;
      backend.cards = [
        {
          'id': 'k-2',
          'hhsKod': '9001',
          'bankName': 'Anadolu Bank',
          'sonNo': '1111',
          'kartTipi': 'B',
          'name': 'Vadesiz Kart',
          'lastStatement': null,
        },
      ];
      await openAccounts(tester);

      expect(
        find.text('Banka şu an yanıt vermiyor. Biraz sonra tekrar dene.'),
        findsOneWidget,
      );
      expect(find.text('Vadesiz Kart'), findsOneWidget);

      backend
        ..accountsError = false
        ..accounts = [
          {
            'id': 'a-1',
            'hhsKod': '9001',
            'bankName': 'Anadolu Bank',
            'hspNoMasked': null,
            'name': 'Maaş Hesabı',
            'paraBirimi': 'TRY',
            'hspTip': null,
            'balance': null,
          },
        ];
      await tester.tap(find.text('Tekrar dene'));
      await settle(tester);

      expect(find.text('Maaş Hesabı'), findsOneWidget);
    },
  );

  testWidgets('banka yoksa boş durum, hesap/kart istenmez', (tester) async {
    await openAccounts(tester);

    expect(find.text('Henüz banka bağlanmadı'), findsOneWidget);
    expect(backend.calls, isNot(contains('GET /accounts')));
  });
}
