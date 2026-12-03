import 'package:dio/dio.dart';
import 'package:fincopilot/core/api/api_client.dart';
import 'package:fincopilot/core/device/biometric_auth.dart';
import 'package:fincopilot/core/links/links.dart';
import 'package:fincopilot/core/widgets/amount_field.dart';
import 'package:fincopilot/features/subscriptions/subscriptions.dart';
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

String inDays(int n) => ymd(DateTime.now().add(Duration(days: n)));

void main() {
  late FakeConsentBackend backend;

  Future<void> open(WidgetTester tester, String location) async {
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
      ).read(routerProvider).push(location);
      await settle(tester);
    }
  }

  Future<void> scrollTo(WidgetTester tester, Finder f) async {
    await tester.scrollUntilVisible(
      f,
      300,
      scrollable: find.byType(Scrollable).first,
    );
    await settle(tester);
  }

  setUp(() {
    backend = FakeConsentBackend()
      ..draftEndpoints = true
      ..consents['c-1'] = {
        'id': 'c-1',
        'hhsKod': '9001',
        'bankName': 'Anadolu Bank',
        'rizaDrm': 'K',
        'durum': 'Bağlı',
        'gkdYontem': 'Y',
        'lastSync': null,
      };
  });

  group('ana ekran', () {
    testWidgets('#2 yaklaşan ödemeler: ilk 5, toplam, gün etiketi', (
      tester,
    ) async {
      backend.handlers['GET /dashboard/obligations'] = (_, q) {
        expect(q['days'], 30);
        return {
          'currency': 'TRY',
          'days': 30,
          'total': 9070.49,
          'items': [
            {
              'date': inDays(1),
              'type': 'card_payment',
              'title': 'Bonus Kart son ödeme',
              'amount': 8420.5,
            },
            for (var i = 0; i < 6; i++)
              {
                'date': inDays(10 + i),
                'type': 'subscription',
                'title': 'Abonelik $i',
                'amount': 10,
              },
          ],
        };
      };
      await open(tester, '/home');
      await scrollTo(tester, find.byKey(const Key('obligationsTotal')));

      expect(find.text('Bonus Kart son ödeme'), findsOneWidget);
      expect(find.textContaining('yarın'), findsOneWidget);
      expect(find.text('Abonelik 3'), findsOneWidget);
      expect(find.text('Abonelik 4'), findsNothing, reason: 'ilk 5');
      expect(
        tester.widget<Text>(find.byKey(const Key('obligationsTotal'))).data,
        '30 günde toplam 9.070,49 ₺ · 7 ödeme',
      );
    });

    testWidgets(
      '#3 harcama dağılımı: çubuklar; dokununca o kategorinin bu ayki işlemleri',
      (tester) async {
        backend.handlers['GET /dashboard/spending'] = (_, q) => {
          'currency': 'TRY',
          'from': '2026-12-01',
          'to': '2026-12-31',
          'total': 9876.5,
          'groups': [
            {
              'categoryId': 1,
              'slug': 'market',
              'name': 'Market',
              'amount': 3200.1,
              'percent': 32.4,
              'count': 18,
            },
            {
              'categoryId': null,
              'slug': null,
              'name': 'Kategorisiz',
              'amount': 120,
              'percent': 1.2,
              'count': 2,
            },
          ],
        };
        await open(tester, '/home');
        await scrollTo(tester, find.byKey(const Key('spending-none')));

        expect(find.text('Bu ay 9.876,50 ₺'), findsOneWidget);
        expect(find.text('3.200,10 ₺ · %32'), findsOneWidget);

        await tester.tap(find.byKey(const Key('spending-1')));
        await settle(tester);

        final q = backend.txQueries.last;
        expect(q['categoryId'], 1);
        expect(q['from'], endsWith('-01'));
        expect(find.text('Market'), findsWidgets, reason: 'kategori çipi');
      },
    );

    testWidgets('uçlar yokken bölümler "yakında"', (tester) async {
      await open(tester, '/home');
      await scrollTo(tester, find.text('Harcama dağılımı yakında burada.'));
      expect(find.text('Ödeme takvimi yakında burada.'), findsOneWidget);
    });
  });

  testWidgets(
    '#5/#6 kart ödemeleri: sayaç, borçlar, ödeme planı, faiz uyarısı',
    (tester) async {
      backend.handlers['GET /cards/cycles'] = (_, _) => [
        {
          'cardId': 'k-1',
          'cardName': 'Bonus Kart',
          'bankName': 'Anadolu Bank',
          'lastDigits': '4321',
          'statementDate': '2026-11-25',
          'dueDate': inDays(2),
          'daysLeft': 2,
          'nextStatementDate': '2026-12-25',
          'periodDebt': 8420.5,
          'minPayment': 2526.15,
          'availableLimit': 11580,
          'paymentPlan': {
            'payOn': inDays(1),
            'amount': 8420.5,
            'fromAccountName': 'Maaş Hesabı',
            'minimumOnlyInterest': 312.4,
            'sufficientBalance': false,
          },
        },
      ];
      await open(tester, '/card-cycles');

      expect(
        tester.widget<Text>(find.byKey(const Key('due-k-1'))).data,
        '2 gün kaldı',
      );
      expect(find.text('8.420,50 ₺'), findsOneWidget);
      expect(find.text('11.580,00 ₺'), findsOneWidget);
      expect(
        tester.widget<Text>(find.byKey(const Key('plan-k-1'))).data,
        endsWith('8.420,50 ₺ öde (Maaş Hesabı)'),
      );
      expect(
        find.text('Hesaplarındaki bakiye bu ödemeye yetmiyor.'),
        findsOneWidget,
      );
      expect(find.textContaining('312,40 ₺ faiz'), findsOneWidget);
    },
  );

  group('#5 kart önerisi', () {
    testWidgets('tutar girilince en iyi kart ve gerekçe', (tester) async {
      backend.handlers['GET /cards/recommendation'] = (_, q) {
        expect(q['amount'], 1250.5);
        return {
          'currency': 'TRY',
          'best': {
            'cardId': 'k-1',
            'cardName': 'Bonus Kart',
            'bankName': 'Anadolu Bank',
            'lastDigits': '4321',
            'interestFreeDays': 41,
            'paymentDate': '2027-01-14',
            'limitSufficient': true,
          },
          'reason': 'Kesim 25 Aralık\'ta.',
          'alternatives': [
            {
              'cardId': 'k-2',
              'cardName': 'World Kart',
              'bankName': 'Ege Bank',
              'lastDigits': '9999',
              'interestFreeDays': 12,
              'paymentDate': '2026-12-15',
              'limitSufficient': false,
            },
          ],
        };
      };
      await open(tester, '/card-recommend');

      await tester.tap(find.text('Kart Öner'));
      await settle(tester);
      expect(find.text('Geçerli bir tutar gir.'), findsOneWidget);

      await tester.enterText(
        find.byKey(const Key('recommendAmount')),
        '1.250,50',
      );
      await tester.tap(find.text('Kart Öner'));
      await settle(tester);

      expect(
        tester.widget<Text>(find.byKey(const Key('bestCard'))).data,
        'Bonus Kart •••• 4321 · Anadolu Bank',
      );
      expect(
        tester.widget<Text>(find.byKey(const Key('bestDays'))).data,
        '41 gün faizsiz · ödeme 14.01.2027',
      );
      expect(find.text('Limit yetmiyor'), findsOneWidget);
    });

    testWidgets('limiti yeten kart yoksa söyler; uç yoksa yakında', (
      tester,
    ) async {
      backend.handlers['GET /cards/recommendation'] = (_, _) => {
        'currency': 'TRY',
        'best': null,
        'reason': '',
        'alternatives': [],
      };
      await open(tester, '/card-recommend');
      await tester.enterText(find.byKey(const Key('recommendAmount')), '99999');
      await tester.tap(find.text('Kart Öner'));
      await settle(tester);
      expect(find.byKey(const Key('noCard')), findsOneWidget);

      backend.handlers.clear();
      await tester.tap(find.text('Kart Öner'));
      await settle(tester);
      expect(find.text('Kart önerisi yakında.'), findsOneWidget);
    });
  });

  testWidgets('#4 abonelikler: aylık toplam, fiyat artışı, onay/ret', (
    tester,
  ) async {
    final items = [
      {
        'id': 's-1',
        'name': 'Netflix',
        'amount': 229.99,
        'periodDays': 30,
        'nextChargeDate': '2026-12-12',
        'status': 'confirmed',
        'priceIncrease': {'from': 189.99, 'to': 229.99},
      },
      {
        'id': 's-2',
        'name': 'Spotify',
        'amount': 99.99,
        'periodDays': 30,
        'nextChargeDate': '2026-12-20',
        'status': 'suggested',
        'priceIncrease': null,
      },
      {
        'id': 's-3',
        'name': 'Market X',
        'amount': 450,
        'periodDays': 7,
        'nextChargeDate': null,
        'status': 'suggested',
        'priceIncrease': null,
      },
    ];
    final puts = <String>[];
    backend.handlers['GET /subscriptions'] = (_, _) => {
      'currency': 'TRY',
      'monthlyTotal': 229.99,
      'items': items,
    };
    for (final id in ['s-2', 's-3']) {
      backend.handlers['PUT /subscriptions/$id'] = (body, _) {
        puts.add('$id:${body['status']}');
        final it = items.firstWhere((i) => i['id'] == id);
        if (body['status'] == 'rejected') {
          items.remove(it);
        } else {
          it['status'] = 'confirmed';
        }
        return it;
      };
    }
    await open(tester, '/subscriptions');

    expect(find.text('229,99 ₺'), findsOneWidget);
    expect(find.text('Fiyat arttı: 189,99 ₺ → 229,99 ₺'), findsOneWidget);
    expect(find.text('Onay bekleyenler'), findsOneWidget);
    expect(find.textContaining('haftalık'), findsOneWidget);

    await tester.tap(find.byKey(const Key('confirm-s-2')));
    await settle(tester);
    await tester.tap(find.byKey(const Key('reject-s-3')));
    await settle(tester);

    expect(puts, ['s-2:confirmed', 's-3:rejected']);
    expect(find.text('Onay bekleyenler'), findsNothing);
    expect(find.text('Market X'), findsNothing);
    expect(find.text('Spotify'), findsOneWidget);
  });

  testWidgets('#9 simülasyon: taksitli form gövdesi ve sonuç', (tester) async {
    Map<String, dynamic>? sent;
    backend.handlers['POST /simulations/expense'] = (body, _) {
      sent = body;
      return {
        'currency': 'TRY',
        'monthlyImpact': 1000,
        'currentDailyLimit': 450,
        'newDailyLimit': 380,
        'goesNegative': false,
        'negativeDate': null,
        'riskyMonths': ['2027-01'],
      };
    };
    await open(tester, '/simulate');

    await tester.enterText(find.byType(AmountField), '6000');
    await tester.tap(find.text('Taksitli'));
    await settle(tester);
    await tester.tap(find.byKey(const Key('simInstallments')));
    await settle(tester);
    await tester.tap(find.text('12 taksit').last);
    await settle(tester);
    await tester.tap(find.text('Hesapla'));
    await settle(tester);

    expect(sent, {
      'amount': 6000.0,
      'frequency': 'installment',
      'installments': 12,
      'startDate': ymd(DateTime.now()),
    });
    expect(
      tester.widget<Text>(find.byKey(const Key('simImpact'))).data,
      'Aylık etkisi 1.000,00 ₺',
    );
    expect(
      tester.widget<Text>(find.byKey(const Key('simLimit'))).data,
      'Günlük limitin 450,00 ₺ → 380,00 ₺',
    );
    expect(
      tester.widget<Text>(find.byKey(const Key('simVerdict'))).data,
      'Zorlanacağın aylar: Ocak 2027',
    );
  });

  testWidgets('bildirimler: zilde okunmamış sayısı, dokununca okundu', (
    tester,
  ) async {
    var readCalls = 0;
    final items = [
      {
        'id': 'a-1',
        'type': 'card_due',
        'severity': 'warning',
        'title': 'Bonus Kart son ödeme 2 gün sonra',
        'body': 'Dönem borcu 8.420,50 ₺',
        'createdAt': '2026-12-03T05:00:00Z',
        'readAt': null,
      },
      {
        'id': 'a-2',
        'type': 'consent_expiring',
        'severity': 'info',
        'title': 'Banka izni bitiyor',
        'body': null,
        'createdAt': '2026-12-02T05:00:00Z',
        'readAt': '2026-12-02T06:00:00Z',
      },
    ];
    backend.handlers['GET /alerts'] = (_, _) => {
      'unreadCount': items.where((i) => i['readAt'] == null).length,
      'items': items,
    };
    backend.handlers['POST /alerts/a-1/read'] = (_, _) {
      readCalls++;
      items.first['readAt'] = '2026-12-03T06:00:00Z';
      return null;
    };
    await open(tester, '/home');

    expect(
      find.descendant(
        of: find.byKey(const Key('alertsBell')),
        matching: find.text('1'),
      ),
      findsOneWidget,
    );

    await tester.tap(find.byKey(const Key('alertsBell')));
    await settle(tester);
    expect(find.text('Bonus Kart son ödeme 2 gün sonra'), findsOneWidget);

    await tester.tap(find.byKey(const Key('alert-a-1')));
    await settle(tester);
    await tester.tap(find.byKey(const Key('alert-a-2')));
    await settle(tester);
    expect(readCalls, 1, reason: 'okunmuşa tekrar istek atılmaz');

    await tester.pageBack();
    await settle(tester);
    expect(
      find.descendant(
        of: find.byKey(const Key('alertsBell')),
        matching: find.text('1'),
      ),
      findsNothing,
    );
  });

  test('Subscription periyot etiketi', () {
    Subscription s(int d) => Subscription(
      id: 'x',
      name: 'x',
      amount: 1,
      periodDays: d,
      isSuggested: false,
    );
    expect(s(30).periodLabel, 'aylık');
    expect(s(365).periodLabel, 'yıllık');
    expect(s(7).periodLabel, 'haftalık');
    expect(s(14).periodLabel, '14 günde bir');
  });

  test('parseAmount Türkçe yazımı çözer', () {
    expect(parseAmount('1.250,50'), 1250.5);
    expect(parseAmount('6000'), 6000);
    expect(parseAmount('0'), isNull);
    expect(parseAmount('abc'), isNull);
    expect(parseAmount(''), isNull);
  });
}
