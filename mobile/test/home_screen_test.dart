import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';

import 'package:fincopilot/features/consent/data/consent_repository.dart';
import 'package:fincopilot/features/dashboard/data/overview_repository.dart';
import 'package:fincopilot/features/dashboard/presentation/screens/home_screen.dart';
import 'package:fincopilot/main.dart';

/// GET /overview yanıtı biçiminde örnek (backend OverviewDto).
final _sample = Overview.fromJson({
  'connectedBanks': 1,
  'cash': [
    {'paraBirimi': 'TRY', 'total': 201587.21},
    {'paraBirimi': 'USD', 'total': 1850.0},
  ],
  'kmhUsed': 1250.75,
  'cardDebt': 28754.11,
  'upcomingPayments': [
    {
      'bankName': 'Anadolu Bank',
      'cardName': 'Platinum Kart',
      'sonNo': '7731',
      'dueDate': '2026-10-25',
      'periodDebt': 30074.75,
      'minPayment': 6014.95,
    },
  ],
  'recentTransactions': [
    {
      'occurredAt': '2026-10-21T09:15:00+03:00',
      'description': 'EFT - MAAS ODEMESI',
      'amount': 35000.0,
      'currency': 'TRY',
      'direction': 'A',
      'source': 'account',
      'bankName': 'Anadolu Bank',
      'sourceName': 'Maaş Hesabı',
    },
    {
      'occurredAt': '2026-10-20T19:02:00+03:00',
      'description': 'MIGROS 4521 KADIKOY',
      'amount': 412.9,
      'currency': 'TRY',
      'direction': 'B',
      'source': 'card',
      'bankName': 'Anadolu Bank',
      'sourceName': 'Platinum Kart',
    },
  ],
});

Future<void> pumpHome(WidgetTester tester, Overview overview) async {
  await tester.pumpWidget(
    ProviderScope(
      overrides: [
        overviewProvider.overrideWith((ref) async => overview),
        // Bu testlerde yenilenecek banka yok.
        bankRefreshProvider.overrideWith((ref) async => 0),
      ],
      child: const MaterialApp(home: HomeScreen()),
    ),
  );
  await tester.pump();
}

void main() {
  // Uygulama açılışındaki gibi (main.dart).
  setUpAll(initLocale);

  testWidgets('Açılıştaki banka yenilemesi bitince özet yeniden okunur', (
    tester,
  ) async {
    var overviewReads = 0;
    await tester.pumpWidget(
      ProviderScope(
        overrides: [
          overviewProvider.overrideWith((ref) async {
            overviewReads++;
            return _sample;
          }),
          // 1 banka yenilendi, biraz sürdü.
          bankRefreshProvider.overrideWith((ref) async {
            await Future<void>.delayed(const Duration(milliseconds: 300));
            return 1;
          }),
        ],
        child: const MaterialApp(home: HomeScreen()),
      ),
    );
    await tester.pump();

    expect(find.byType(LinearProgressIndicator), findsOneWidget);
    expect(overviewReads, 1);

    await tester.pump(const Duration(milliseconds: 400));
    await tester.pump();

    expect(find.byType(LinearProgressIndicator), findsNothing);
    expect(overviewReads, 2);
  });

  testWidgets('Ana sayfa backend özetini gösterir', (tester) async {
    await pumpHome(tester, _sample);

    expect(find.text('₺201.587,21'), findsOneWidget); // toplam bakiye (TL)
    expect(find.textContaining('USD 1.850,00'), findsOneWidget); // döviz ayrı
    expect(find.textContaining('KMH: ₺1.250,75'), findsOneWidget);
    expect(find.text('₺28.754,11'), findsOneWidget); // kart borcu

    expect(find.text('Platinum Kart ••7731'), findsOneWidget);
    expect(find.textContaining('son ödeme 25 Ekim'), findsOneWidget);

    await tester.scrollUntilVisible(find.text('MIGROS 4521 KADIKOY'), 200);
    expect(find.text('+₺35.000,00'), findsOneWidget);
    expect(find.text('-₺412,90'), findsOneWidget);
  });

  testWidgets('Banka yokken boş durumlar görünür', (tester) async {
    await pumpHome(
      tester,
      Overview.fromJson({
        'connectedBanks': 0,
        'cash': <dynamic>[],
        'kmhUsed': 0,
        'cardDebt': 0,
        'upcomingPayments': <dynamic>[],
        'recentTransactions': <dynamic>[],
      }),
    );

    expect(
      find.text('₺ --'),
      findsNWidgets(3),
    ); // günlük limit, bakiye, kart borcu
    expect(
      find.text('Banka bağladığında ödemelerin burada görünecek.'),
      findsOneWidget,
    );
  });
}
