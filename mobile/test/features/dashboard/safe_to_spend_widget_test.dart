import 'package:dio/dio.dart';
import 'package:fincopilot/core/api/api_client.dart';
import 'package:fincopilot/core/device/biometric_auth.dart';
import 'package:fincopilot/core/links/links.dart';
import 'package:fincopilot/core/theme/app_colors.dart';
import 'package:fincopilot/features/dashboard/data/safe_to_spend_repository.dart';
import 'package:fincopilot/main.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:flutter_test/flutter_test.dart';

import '../auth/biometric_lock_widget_test.dart' show FakeBiometric;
import '../auth/onboarding_flow_widget_test.dart' show settle;
import '../consent/fake_consent_backend.dart';

Map<String, dynamic> sts({
  double limit = 450,
  double spent = 120.5,
  double? remaining,
  String status = 'ok',
  String reason = 'payday',
  String? negativeDate,
}) => {
  'date': '2026-12-03',
  'currency': 'TRY',
  'dailyLimit': limit,
  'spentToday': spent,
  'remainingToday': remaining ?? limit - spent,
  'until': '2026-12-15',
  'untilReason': reason,
  'daysLeft': 12,
  'status': status,
  'projectedNegativeDate': negativeDate,
};

void main() {
  late FakeConsentBackend backend;

  Future<void> openHome(WidgetTester tester) async {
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
  }

  Text remaining(WidgetTester tester) =>
      tester.widget<Text>(find.byKey(const Key('safeToSpendRemaining')));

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

  testWidgets('ucu yokken "yakında"', (tester) async {
    await openHome(tester);
    expect(find.text('Günlük harcama limiti yakında burada.'), findsOneWidget);
  });

  testWidgets('normal gün: kalan, limit, harcanan, maaş gününe kalan', (
    tester,
  ) async {
    backend.safeToSpend = sts();
    await openHome(tester);

    expect(find.text('Bugün harcayabileceğin'), findsOneWidget);
    expect(remaining(tester).data, '329,50 ₺');
    expect(remaining(tester).style?.color, AppColors.primary);
    expect(
      find.text(
        'Günlük limit 450,00 ₺ · bugün 120,50 ₺ harcandı · '
        'Maaş gününe 12 gün',
      ),
      findsOneWidget,
    );
    expect(find.byKey(const Key('safeToSpendWarning')), findsNothing);
  });

  testWidgets(
    'limit aşıldı: aşılan tutar kırmızı, maaş günü bilinmiyorsa ay sonu',
    (tester) async {
      backend.safeToSpend = sts(
        limit: 200,
        spent: 279.5,
        status: 'tight',
        reason: 'month_end',
      );
      await openHome(tester);

      expect(find.text('Bugünkü limit aşıldı'), findsOneWidget);
      expect(remaining(tester).data, '79,50 ₺');
      expect(remaining(tester).style?.color, AppColors.error);
      expect(find.textContaining('Ay sonuna 12 gün'), findsOneWidget);
    },
  );

  testWidgets('bakiye yetmiyor: eksiye düşme tarihiyle uyarı', (tester) async {
    backend.safeToSpend = sts(
      limit: 0,
      spent: 0,
      status: 'negative',
      negativeDate: '2026-12-20',
    );
    await openHome(tester);

    expect(
      tester.widget<Text>(find.byKey(const Key('safeToSpendWarning'))).data,
      'Bu gidişle 20.12.2026 tarihinde eksiye düşebilirsin.',
    );
  });

  test('status eşlemesi', () {
    expect(SafeToSpendStatus.of('tight'), SafeToSpendStatus.tight);
    expect(SafeToSpendStatus.of('negative'), SafeToSpendStatus.negative);
    expect(SafeToSpendStatus.of(null), SafeToSpendStatus.ok);
    expect(SafeToSpendStatus.of('bilinmeyen'), SafeToSpendStatus.ok);
  });
}
