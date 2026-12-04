import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:fincopilot/core/api/api_exception.dart';
import 'package:fincopilot/core/storage/secure_storage.dart';
import 'package:fincopilot/features/consent/data/consent_repository.dart';

/// Banka, GKD'den sonra kullanıcıyı buraya döndürür:
/// mobilde `fincopilot://gkd-donus?...` deep link, web'de `/#/gkd-donus?...`.
/// Parametreler (rizaNo, drmKod, yetKod) olduğu gibi backend'e iletilir; doğrulama backend'de.
class GkdReturnScreen extends ConsumerStatefulWidget {
  const GkdReturnScreen({super.key, required this.bankParams});

  final Map<String, String> bankParams;

  @override
  ConsumerState<GkdReturnScreen> createState() => _GkdReturnScreenState();
}

enum _Step { completing, loadingData, done, failed }

class _GkdReturnScreenState extends ConsumerState<GkdReturnScreen> {
  _Step _step = _Step.completing;
  String _message = 'Banka onayı işleniyor...';
  String? _bankName;

  /// Banka kimlik numarasını eşleştiremedi (iptal kodu 08): numara düzeltilmeli.
  bool _tcknMismatch = false;

  @override
  void initState() {
    super.initState();
    _complete();
  }

  Future<void> _complete() async {
    final storage = ref.read(secureStorageProvider);
    final repo = ref.read(consentRepositoryProvider);

    final consentId = await storage.getPendingConsentId();
    if (consentId == null) {
      return _fail(
        'Bekleyen bir banka bağlantısı bulunamadı. Bağlantıyı yeniden başlat.',
      );
    }

    try {
      var consent = await repo.complete(consentId, widget.bankParams);
      await storage.clearPendingConsentId();
      _bankName = consent.bankName;

      if (consent.tcknMismatch) {
        _tcknMismatch = true;
        return _fail(
          'Bankaya girdiğin kimlik numarası, uygulamada kayıtlı numarayla eşleşmedi. '
          'Uygulamadaki numara yanlışsa düzeltip bankayı yeniden bağla.',
        );
      }
      if (!consent.isConnected) {
        return _fail(
          '${consent.bankName}: ${consent.iptalNedeni ?? consent.durum}',
        );
      }

      // 12 aylık ilk yükleme arka planda (Worker); bitene kadar durumu izle.
      _show(
        _Step.loadingData,
        '${consent.bankName} bağlandı. Son 12 ayın verileri alınıyor...',
      );
      for (var i = 0; i < 60 && !consent.initialLoadFinished; i++) {
        await Future<void>.delayed(const Duration(seconds: 2));
        if (!mounted) return;
        consent = await repo.get(consentId);
      }

      ref
        ..invalidate(accountsProvider)
        ..invalidate(cardsProvider);
      _show(
        _Step.done,
        consent.lastSyncStatus == 'succeeded'
            ? 'Hesapların ve kartların hazır.'
            : 'Bağlantı kuruldu; veriler biraz gecikebilir.',
      );
    } on ApiException catch (e) {
      _fail(e.message);
    }
  }

  void _show(_Step step, String message) {
    if (mounted) {
      setState(() {
        _step = step;
        _message = message;
      });
    }
  }

  void _fail(String message) => _show(_Step.failed, message);

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);

    return Scaffold(
      body: SafeArea(
        child: Center(
          child: Padding(
            padding: const EdgeInsets.all(32),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                switch (_step) {
                  _Step.completing ||
                  _Step.loadingData => const CircularProgressIndicator(),
                  _Step.done => Icon(
                    Icons.check_circle,
                    size: 72,
                    color: theme.colorScheme.primary,
                  ),
                  _Step.failed => Icon(
                    Icons.error_outline,
                    size: 72,
                    color: theme.colorScheme.error,
                  ),
                },
                const SizedBox(height: 24),
                if (_bankName != null)
                  Text(
                    _bankName!,
                    style: theme.textTheme.titleLarge?.copyWith(
                      fontWeight: FontWeight.bold,
                    ),
                  ),
                const SizedBox(height: 8),
                Text(
                  _message,
                  textAlign: TextAlign.center,
                  style: theme.textTheme.bodyLarge,
                ),
                const SizedBox(height: 32),
                if (_tcknMismatch) ...[
                  ElevatedButton(
                    onPressed: () => context.goNamed('tcknEdit'),
                    child: const Text('Kimlik numaramı düzelt'),
                  ),
                  const SizedBox(height: 8),
                ],
                if (_step == _Step.done || _step == _Step.failed)
                  ElevatedButton(
                    onPressed: () => context.goNamed('accounts'),
                    child: const Text('Hesaplara Git'),
                  ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}
