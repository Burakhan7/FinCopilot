import 'package:dio/dio.dart';
import 'package:fincopilot/core/api/api_client.dart';
import 'package:fincopilot/core/links/links.dart';
import 'package:fincopilot/core/storage/secure_storage.dart';
import 'package:fincopilot/features/consent/application/gkd_return.dart';
import 'package:fincopilot/features/consent/data/consent_repository.dart';
import 'package:fincopilot/features/consent/domain/consent_models.dart';
import 'package:fincopilot/features/consent/domain/tckn.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:flutter_test/flutter_test.dart';

import 'fake_consent_backend.dart';

Consent consent(String drm, {String? sync}) => Consent.fromJson({
  'id': 'c',
  'hhsKod': '9001',
  'bankName': 'Anadolu Bank',
  'rizaDrm': drm,
  'durum': '-',
  'gkdYontem': 'Y',
  'lastSync': sync == null
      ? null
      : {
          'kind': 'backfill',
          'status': sync,
          'startedAt': '2026-12-03T10:00:00Z',
          'finishedAt': null,
        },
});

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();

  group('Tckn (backend Tckn.IsValid ile aynı)', () {
    test('geçerli', () {
      expect(Tckn.isValid('10000000146'), isTrue);
    });
    test('geçersiz', () {
      for (final t in [
        '',
        '1000000014',
        '00000000146',
        '10000000147',
        '1000000014a',
      ]) {
        expect(Tckn.isValid(t), isFalse, reason: t);
      }
    });
  });

  test('Consent.phase', () {
    expect(consent('B').phase, ConsentPhase.awaitingBank);
    expect(consent('Y').phase, ConsentPhase.awaitingBank);
    expect(consent('K').phase, ConsentPhase.loadingData);
    expect(consent('K', sync: 'running').phase, ConsentPhase.loadingData);
    expect(consent('K', sync: 'succeeded').phase, ConsentPhase.ready);
    expect(consent('K', sync: 'quota').phase, ConsentPhase.dataDelayed);
    expect(consent('K', sync: 'failed').phase, ConsentPhase.dataDelayed);
    expect(consent('I').phase, ConsentPhase.ended);
    expect(consent('S').phase, ConsentPhase.ended);
  });

  group('GkdLinks', () {
    test('sadece fincopilot://gkd-donus eşleşir', () {
      expect(GkdLinks.matches(Uri.parse('fincopilot://gkd-donus?a=1')), isTrue);
      expect(GkdLinks.matches(Uri.parse('fincopilot://callback?a=1')), isFalse);
      expect(GkdLinks.matches(Uri.parse('https://gkd-donus/x')), isFalse);
    });
    test('uygulama içi rotaya parametreleri taşır', () {
      final loc = GkdLinks.toLocation(
        Uri.parse('fincopilot://gkd-donus?rizaNo=R-1&drmKod=a%2Bb&yetKod=Y'),
      );
      final uri = Uri.parse(loc);
      expect(uri.path, '/gkd-donus');
      expect(uri.queryParameters, {
        'rizaNo': 'R-1',
        'drmKod': 'a+b',
        'yetKod': 'Y',
      });
    });
  });

  group('GkdReturnHandler', () {
    late FakeConsentBackend backend;
    late SecureStorageService storage;
    late ConsentRepository repo;

    setUp(() async {
      FlutterSecureStorage.setMockInitialValues({});
      backend = FakeConsentBackend()..hasTckn = true;
      storage = SecureStorageService();
      repo = ConsentRepository(
        ApiClient(
          Dio(BaseOptions(baseUrl: 'http://test'))..httpClientAdapter = backend,
        ),
      );
      await repo.createConsent('9001', GkdMethod.redirect);
      await storage.setPendingConsent('c-1');
    });

    test('aynı dönüş eşzamanlı iki kez gelse de tek callback', () async {
      final handler = GkdReturnHandler(repo, storage);
      const params = {'rizaNo': 'R-1', 'drmKod': 'D-1', 'yetKod': 'Y'};

      final results = await Future.wait([
        handler.handle(params),
        handler.handle(params),
      ]);

      expect(results.every((r) => r is GkdReturnDone), isTrue);
      expect(backend.count('POST /consents/c-1/callback'), 1);
      expect(await storage.getPendingConsent(), isNull);
    });

    test(
      'zaten işlenmiş (consent_not_pending) → yine ilerleme ekranı',
      () async {
        await repo.completeGkd(
          'c-1',
          rizaNo: 'R-1',
          drmKod: 'D-1',
          yetKod: 'Y',
        );

        final r = await GkdReturnHandler(
          repo,
          storage,
        ).handle({'rizaNo': 'R-1', 'drmKod': 'D-1', 'yetKod': 'Y'});

        expect(r, isA<GkdReturnDone>());
      },
    );

    test('drm_kod_invalid → tekrar denenmez, bekleyen kayıt silinir', () async {
      final r = await GkdReturnHandler(
        repo,
        storage,
      ).handle({'rizaNo': 'R-1', 'drmKod': 'SAHTE'});

      expect(
        r,
        isA<GkdReturnFailed>().having((f) => f.canRetry, 'canRetry', false),
      );
      expect(await storage.getPendingConsent(), isNull);
    });

    test('drmKod yoksa bilinmeyen dönüş', () async {
      final r = await GkdReturnHandler(repo, storage).handle({'rizaNo': 'R-1'});
      expect(r, isA<GkdReturnUnknown>());
      expect(backend.calls.where((c) => c.contains('callback')), isEmpty);
    });
  });
}
