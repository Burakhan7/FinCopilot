import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:fincopilot/core/api/api_exception.dart';
import 'package:fincopilot/core/links/links.dart';
import 'package:fincopilot/core/theme/app_colors.dart';
import 'package:fincopilot/features/accounts/data/bank_data_repository.dart';
import 'package:fincopilot/features/consent/data/consent_repository.dart';
import 'package:fincopilot/features/consent/domain/consent_models.dart';

/// Bir bağlantının durumunu `GET /consents/{id}` ile izler:
/// banka onayı bekleniyor → bağlandı, veriler geliyor → hazır / başarısız.
/// Ayrık GKD'de (A) bağlantı bu sorgu sırasında tamamlanır.
class ConsentProgressScreen extends ConsumerStatefulWidget {
  const ConsentProgressScreen({
    super.key,
    required this.consentId,
    this.gkdUrl,
  });

  final String consentId;

  /// Y akışında banka sayfasını tekrar açmak için.
  final String? gkdUrl;

  static const pollInterval = Duration(seconds: 3);

  @override
  ConsumerState<ConsentProgressScreen> createState() =>
      _ConsentProgressScreenState();
}

class _ConsentProgressScreenState extends ConsumerState<ConsentProgressScreen> {
  Consent? _consent;
  String? _error;
  Timer? _timer;
  bool _fetching = false;

  @override
  void initState() {
    super.initState();
    _poll();
    _timer = Timer.periodic(ConsentProgressScreen.pollInterval, (_) => _poll());
  }

  @override
  void dispose() {
    _timer?.cancel();
    super.dispose();
  }

  Future<void> _poll() async {
    if (_fetching) return;
    _fetching = true;
    try {
      final consent = await ref
          .read(consentRepositoryProvider)
          .getConsent(widget.consentId);
      if (!mounted) return;
      setState(() {
        _consent = consent;
        _error = null;
      });
      if (!_keepPolling(consent.phase)) _timer?.cancel();
    } catch (e) {
      // Geçici hata: sorgu sürer, son bilinen durum ekranda kalır.
      if (mounted) setState(() => _error = userMessageOf(e));
    } finally {
      _fetching = false;
    }
  }

  static bool _keepPolling(ConsentPhase phase) =>
      phase == ConsentPhase.awaitingBank || phase == ConsentPhase.loadingData;

  void _goAccounts() {
    ref
      ..invalidate(consentsProvider)
      ..invalidate(accountsProvider)
      ..invalidate(cardsProvider);
    context.goNamed('accounts');
  }

  @override
  Widget build(BuildContext context) {
    final consent = _consent;
    return Scaffold(
      appBar: AppBar(
        title: Text(consent?.bankName ?? 'Banka Bağlantısı'),
        leading: IconButton(
          icon: const Icon(Icons.close),
          tooltip: 'Kapat',
          onPressed: _goAccounts,
        ),
      ),
      body: SafeArea(
        child: Padding(
          padding: const EdgeInsets.all(24),
          child: consent == null
              ? Center(
                  child: _error == null
                      ? const CircularProgressIndicator()
                      : Text(_error!, textAlign: TextAlign.center),
                )
              : _PhaseView(
                  consent: consent,
                  gkdUrl: widget.gkdUrl,
                  error: _error,
                  onDone: _goAccounts,
                  onRetry: () => context.pushReplacementNamed('connectBank'),
                  onReopenBank: widget.gkdUrl == null
                      ? null
                      : () => ref.read(externalUrlOpenerProvider)(
                          Uri.parse(widget.gkdUrl!),
                        ),
                ),
        ),
      ),
    );
  }
}

class _PhaseView extends StatelessWidget {
  const _PhaseView({
    required this.consent,
    required this.gkdUrl,
    required this.error,
    required this.onDone,
    required this.onRetry,
    required this.onReopenBank,
  });

  final Consent consent;
  final String? gkdUrl;
  final String? error;
  final VoidCallback onDone;
  final VoidCallback onRetry;
  final VoidCallback? onReopenBank;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final (icon, color, title, body) = switch (consent.phase) {
      ConsentPhase.awaitingBank => (
        Icons.hourglass_top,
        AppColors.info,
        'Banka onayı bekleniyor',
        consent.isDecoupled
            ? '${consent.bankName} uygulamasını aç ve FinCopilot '
                  'isteğini onayla. Onaylayınca burası kendiliğinden güncellenir.'
            : 'Banka sayfasında giriş yapıp onayladıktan sonra '
                  'FinCopilot\'a geri döneceksin.',
      ),
      ConsentPhase.loadingData => (
        Icons.sync,
        AppColors.info,
        'Bağlandı, hesapların getiriliyor',
        'Son 12 ayın hesap ve kart hareketleri alınıyor. '
            'Bu birkaç dakika sürebilir; uygulamayı kullanmaya devam edebilirsin.',
      ),
      ConsentPhase.ready => (
        Icons.check_circle,
        AppColors.success,
        'Hazır!',
        '${consent.bankName} hesapların FinCopilot\'a bağlandı.',
      ),
      ConsentPhase.dataDelayed => (
        Icons.schedule,
        AppColors.warning,
        'Bağlandı, veriler biraz gecikecek',
        'Banka şu an yanıt vermiyor ya da günlük sorgu hakkı doldu. '
            'Veriler otomatik olarak tekrar denenecek.',
      ),
      ConsentPhase.ended => (
        Icons.cancel,
        AppColors.error,
        'Bağlantı kurulamadı',
        consent.iptalNedeni?.isNotEmpty == true
            ? consent.iptalNedeni!
            : consent.durum,
      ),
    };
    final waiting =
        consent.phase == ConsentPhase.awaitingBank ||
        consent.phase == ConsentPhase.loadingData;

    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        const SizedBox(height: 32),
        Icon(icon, size: 72, color: color),
        const SizedBox(height: 24),
        Text(
          title,
          key: const Key('consentPhaseTitle'),
          textAlign: TextAlign.center,
          style: theme.textTheme.headlineSmall?.copyWith(
            fontWeight: FontWeight.bold,
          ),
        ),
        const SizedBox(height: 12),
        Text(
          body,
          textAlign: TextAlign.center,
          style: theme.textTheme.bodyLarge?.copyWith(
            color: AppColors.textSecondaryLight,
          ),
        ),
        if (waiting) ...[
          const SizedBox(height: 32),
          const Center(child: CircularProgressIndicator()),
        ],
        if (error != null) ...[
          const SizedBox(height: 16),
          Text(
            error!,
            textAlign: TextAlign.center,
            style: theme.textTheme.bodySmall?.copyWith(color: AppColors.error),
          ),
        ],
        const Spacer(),
        if (consent.phase == ConsentPhase.awaitingBank && onReopenBank != null)
          OutlinedButton.icon(
            onPressed: onReopenBank,
            icon: const Icon(Icons.open_in_browser),
            label: const Text('Banka sayfasını tekrar aç'),
          ),
        if (consent.phase == ConsentPhase.ended)
          ElevatedButton(onPressed: onRetry, child: const Text('Tekrar dene'))
        else if (!waiting || consent.phase == ConsentPhase.loadingData) ...[
          const SizedBox(height: 8),
          ElevatedButton(
            onPressed: onDone,
            child: const Text('Hesaplarıma git'),
          ),
        ],
      ],
    );
  }
}
