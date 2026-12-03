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

/// [daysAgo] gün önce, öğlen (yerel saat → UTC ISO).
String at(int daysAgo) {
  final now = DateTime.now();
  return DateTime(
    now.year,
    now.month,
    now.day,
    12,
  ).subtract(Duration(days: daysAgo)).toUtc().toIso8601String();
}

Map<String, dynamic> tx(
  int i, {
  int daysAgo = 0,
  String direction = 'out',
  double amount = 125.40,
  String? merchant = 'Migros',
  Map<String, dynamic>? category = const {
    'id': 1,
    'slug': 'market',
    'name': 'Market',
  },
  String sourceId = 'k-1',
}) => {
  'id': 't-$i',
  'source': 'card',
  'sourceId': sourceId,
  'bankName': 'Anadolu Bank',
  'sourceName': 'Bonus Kart •••• 4321',
  'occurredAt': at(daysAgo),
  'amount': amount,
  'currency': 'TRY',
  'direction': direction,
  'description': 'MIGROS 4521 KADIKOY #$i',
  'merchantName': merchant,
  'category': category,
  'categorySource': category == null ? null : 'rule',
  'installmentCount': null,
};

void main() {
  late FakeConsentBackend backend;

  Future<void> openApp(WidgetTester tester, String location) async {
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
    if (location != '/home') {
      ProviderScope.containerOf(
        tester.element(find.byType(FinCopilotApp)),
      ).read(routerProvider).go(location);
      await settle(tester);
    }
  }

  /// Ana ekran uzun; "Son İşlemler" bölümü kaydırınca çizilir (ve sorgulanır).
  Future<void> scrollToRecent(WidgetTester tester) async {
    await tester.scrollUntilVisible(
      find.text('Son İşlemler'),
      300,
      scrollable: find.byType(Scrollable).first,
    );
    await tester.drag(find.byType(Scrollable).first, const Offset(0, -400));
    await settle(tester);
  }

  void connected() {
    backend.consents['c-1'] = {
      'id': 'c-1',
      'hhsKod': '9001',
      'bankName': 'Anadolu Bank',
      'rizaDrm': 'K',
      'durum': 'Bağlı',
      'gkdYontem': 'Y',
      'lastSync': {
        'kind': 'backfill',
        'status': 'succeeded',
        'startedAt': '2026-12-03T10:00:00Z',
        'finishedAt': '2026-12-03T10:02:00Z',
      },
    };
  }

  /// İşlemler ekranının sorguları (ana ekranın "son 5" sorgusu hariç).
  List<Map<String, dynamic>> listQueries() =>
      backend.txQueries.where((q) => q['limit'] == 50).toList();

  setUp(() {
    backend = FakeConsentBackend();
    connected();
  });

  group('backend ucu yokken (gerçek durum: 404)', () {
    testWidgets('işlemler sekmesi ve ana ekran "yakında" der, çökmez', (
      tester,
    ) async {
      await openApp(tester, '/home');

      expect(find.text('Mali tablo yakında burada.'), findsOneWidget);
      await scrollToRecent(tester);
      expect(find.text('İşlem listesi yakında burada.'), findsOneWidget);

      await tester.tap(find.text('İşlemler'));
      await settle(tester);
      expect(find.textContaining('İşlem listesi yakında.'), findsOneWidget);
    });
  });

  group('taslak sözleşmeyle', () {
    setUp(() => backend.draftEndpoints = true);

    testWidgets('gün başlıkları, tutar biçimi ve kaydırdıkça sonraki sayfa', (
      tester,
    ) async {
      backend.transactions = [
        tx(
          0,
          direction: 'in',
          amount: 1000,
          merchant: null,
          category: const {'id': 11, 'slug': 'maas', 'name': 'Maaş'},
        ),
        for (var i = 1; i < 120; i++) tx(i, daysAgo: i ~/ 10),
      ];
      await openApp(tester, '/transactions');

      expect(find.text('Bugün'), findsOneWidget);
      expect(find.text('+1.000,00 ₺'), findsOneWidget);
      final income = tester.widget<Text>(find.text('+1.000,00 ₺'));
      expect(income.style?.color, AppColors.income);
      expect(find.text('-125,40 ₺'), findsWidgets);
      expect(listQueries(), hasLength(1), reason: 'ilk sayfa');

      await tester.fling(
        find.byType(ListView).last,
        const Offset(0, -6000),
        3000,
      );
      await settle(tester);
      await tester.fling(
        find.byType(ListView).last,
        const Offset(0, -6000),
        3000,
      );
      await settle(tester);

      expect(listQueries().map((q) => q['cursor']), [null, '50', '100']);
      expect(find.byKey(const Key('tx-t-119')), findsOneWidget);
    });

    testWidgets('arama, kategori ve dönem filtresi sorguya yansır', (
      tester,
    ) async {
      backend.transactions = [
        tx(1),
        tx(
          2,
          merchant: 'Starbucks',
          category: const {'id': 2, 'slug': 'yeme-icme', 'name': 'Yeme-İçme'},
        ),
      ];
      await openApp(tester, '/transactions');

      await tester.enterText(find.byKey(const Key('txSearch')), 'star');
      await tester.pump(const Duration(milliseconds: 450)); // debounce
      await settle(tester);
      expect(backend.txQueries.last['q'], 'star');
      expect(find.text('Starbucks'), findsOneWidget);
      expect(find.text('Migros'), findsNothing);

      await tester.tap(find.text('Tüm kategoriler'));
      await settle(tester);
      await tester.tap(find.text('Yeme-İçme').last);
      await settle(tester);
      expect(backend.txQueries.last['categoryId'], 2);

      await tester.tap(find.text('Tüm zamanlar'));
      await settle(tester);
      await tester.tap(find.text('Bu ay').last, warnIfMissed: false);
      await settle(tester);
      final q = backend.txQueries.last;
      final now = DateTime.now();
      expect(
        q['from'],
        '${now.year}-${now.month.toString().padLeft(2, '0')}-01',
      );
      expect(q['to'], isNotNull);
      expect(q['q'], 'star', reason: 'önceki filtreler korunur');
    });

    testWidgets(
      'kategori düzeltme: seç, işyerine uygula, kaydet → liste güncellenir',
      (tester) async {
        backend.transactions = [tx(1, category: null)];
        await openApp(tester, '/transactions');

        expect(find.textContaining('Kategorisiz'), findsOneWidget);
        await tester.tap(find.byKey(const Key('tx-t-1')));
        await settle(tester);

        expect(find.text('Migros işlemlerinin hepsine uygula'), findsOneWidget);
        await tester.tap(find.widgetWithText(ChoiceChip, 'Yeme-İçme'));
        await settle(tester);
        await tester.tap(find.text('Kategoriyi Kaydet'));
        await settle(tester);

        expect(backend.categoryUpdates.single, {
          'id': 't-1',
          'categoryId': 2,
          'applyToMerchant': true,
        });
        expect(find.textContaining('Kategorisiz'), findsNothing);
        expect(find.textContaining('Yeme-İçme'), findsOneWidget);
      },
    );

    testWidgets('hesaplar sekmesinden karta dokununca o kartın işlemleri', (
      tester,
    ) async {
      backend
        ..cards = [
          {
            'id': 'k-1',
            'hhsKod': '9001',
            'bankName': 'Anadolu Bank',
            'sonNo': '4321',
            'kartTipi': 'B',
            'name': 'Bonus Kart',
            'lastStatement': null,
          },
        ]
        ..transactions = [tx(1), tx(2, sourceId: 'k-baska', merchant: 'Başka')];
      await openApp(tester, '/accounts');

      await tester.tap(find.text('Bonus Kart'));
      await settle(tester);

      expect(find.widgetWithText(InputChip, 'Bonus Kart'), findsOneWidget);
      expect(backend.txQueries.last['source'], 'card');
      expect(backend.txQueries.last['sourceId'], 'k-1');
      expect(find.text('Başka'), findsNothing);

      // Çipi kaldırınca tüm işlemler
      await tester.tap(find.byTooltip('Filtreyi kaldır'));
      await settle(tester);
      expect(backend.txQueries.last.containsKey('sourceId'), isFalse);
      expect(find.text('Başka'), findsOneWidget);
    });

    testWidgets('ana ekran: mali tablo ve son 5 işlem', (tester) async {
      backend
        ..overview = {
          'asOf': '2026-12-03T09:30:00Z',
          'currency': 'TRY',
          'totalCash': 12345.67,
          'cardDebt': 8420.5,
          'overdraftUsed': 250,
          'availableCredit': 11580,
          'netWorth': 3675.17,
          'excludedCurrencies': ['USD'],
        }
        ..transactions = [for (var i = 0; i < 8; i++) tx(i)];
      await openApp(tester, '/home');

      expect(
        tester.widget<Text>(find.byKey(const Key('netWorth'))).data,
        '3.675,17 ₺',
      );
      expect(find.text('12.345,67 ₺'), findsOneWidget);
      expect(find.text('8.420,50 ₺'), findsOneWidget);
      expect(find.textContaining('USD hesapları dahil değil'), findsOneWidget);
      await scrollToRecent(tester);
      expect(backend.txQueries.where((q) => q['limit'] == 5), hasLength(1));
      expect(find.byKey(const Key('tx-t-4')), findsOneWidget);
      expect(find.byKey(const Key('tx-t-5')), findsNothing);

      await tester.tap(find.text('Tümü'));
      await settle(tester);
      expect(find.text('İşlemler'), findsWidgets);
    });

    testWidgets('banka bağlı değilse ana ekran sadece "Banka bağla" gösterir', (
      tester,
    ) async {
      backend.consents.clear();
      await openApp(tester, '/home');

      expect(find.text('Banka Bağla'), findsOneWidget);
      expect(backend.calls.where((c) => c.contains('dashboard')), isEmpty);
    });
  });
}
