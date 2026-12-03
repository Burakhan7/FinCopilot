import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:fincopilot/core/api/api_exception.dart';
import 'package:fincopilot/core/links/links.dart';
import 'package:fincopilot/core/storage/secure_storage.dart';
import 'package:fincopilot/core/theme/app_colors.dart';
import 'package:fincopilot/features/consent/data/consent_repository.dart';
import 'package:fincopilot/features/consent/domain/consent_models.dart';

/// Banka seç → yöntem seç → `POST /consents`.
/// `tckn_required` → TCKN ekranı → tekrar dene.
/// Y: banka sayfası tarayıcıda açılır, dönüş `fincopilot://gkd-donus` ile gelir.
/// A: kullanıcı bankanın uygulamasında onaylar; ilerleme ekranı durumu sorgular.
class BankConnectScreen extends ConsumerStatefulWidget {
  const BankConnectScreen({super.key});

  @override
  ConsumerState<BankConnectScreen> createState() => _BankConnectScreenState();
}

class _BankConnectScreenState extends ConsumerState<BankConnectScreen> {
  String? _selectedHhsKod;
  GkdMethod _method = GkdMethod.redirect;
  bool _isLoading = false;

  Future<void> _start() async {
    final hhsKod = _selectedHhsKod;
    if (hhsKod == null) return;

    setState(() => _isLoading = true);
    try {
      final start = await _createConsent(hhsKod);
      if (start == null || !mounted) return;

      if (start.gkdUrl != null) {
        await ref
            .read(secureStorageProvider)
            .setPendingConsent(start.consentId);
        final opened = await ref.read(externalUrlOpenerProvider)(
          Uri.parse(start.gkdUrl!),
        );
        if (!opened) _snack('Banka sayfası açılamadı. Tekrar dene.');
      }
      if (mounted) {
        context.pushReplacementNamed(
          'consentProgress',
          pathParameters: {'id': start.consentId},
          extra: start.gkdUrl,
        );
      }
    } catch (e) {
      _snack(userMessageOf(e));
    } finally {
      if (mounted) setState(() => _isLoading = false);
    }
  }

  /// TCKN yoksa önce TCKN ekranı; kaydedilirse bir kez daha dener.
  /// Kullanıcı vazgeçerse null.
  Future<ConsentStart?> _createConsent(String hhsKod) async {
    final repo = ref.read(consentRepositoryProvider);
    try {
      return await repo.createConsent(hhsKod, _method);
    } on ApiException catch (e) {
      if (e.code != 'tckn_required' || !mounted) rethrow;
      final saved = await context.pushNamed<bool>('tckn');
      if (saved != true) return null;
      return repo.createConsent(hhsKod, _method);
    }
  }

  void _snack(String message) {
    if (!mounted) return;
    ScaffoldMessenger.of(
      context,
    ).showSnackBar(SnackBar(content: Text(message)));
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final banks = ref.watch(banksProvider);

    return Scaffold(
      appBar: AppBar(
        title: const Text('Banka Bağla'),
        leading: IconButton(
          icon: const Icon(Icons.close),
          onPressed: () => context.pop(),
        ),
      ),
      body: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Text(
              'Banka Seç',
              style: theme.textTheme.titleMedium?.copyWith(
                fontWeight: FontWeight.bold,
              ),
            ),
            const SizedBox(height: 8),
            Text(
              'Hesap ve kart bilgilerini görüntülemek istediğin bankayı seç.',
              style: theme.textTheme.bodyMedium?.copyWith(
                color: AppColors.textSecondaryLight,
              ),
            ),
            const SizedBox(height: 16),
            Expanded(
              child: banks.when(
                data: (list) => list.isEmpty
                    ? const Center(child: Text('Bağlanabilir banka yok.'))
                    : _BankList(
                        banks: list,
                        selected: _selectedHhsKod,
                        onSelect: (k) => setState(() => _selectedHhsKod = k),
                      ),
                loading: () => const Center(child: CircularProgressIndicator()),
                error: (e, _) => _ErrorRetry(
                  message: userMessageOf(e),
                  onRetry: () => ref.invalidate(banksProvider),
                ),
              ),
            ),
            const SizedBox(height: 12),
            Text('Onay yöntemi', style: theme.textTheme.titleSmall),
            const SizedBox(height: 8),
            SegmentedButton<GkdMethod>(
              segments: const [
                ButtonSegment(
                  value: GkdMethod.redirect,
                  icon: Icon(Icons.open_in_browser),
                  label: Text('Banka sayfası'),
                ),
                ButtonSegment(
                  value: GkdMethod.decoupled,
                  icon: Icon(Icons.phone_android),
                  label: Text('Banka uygulaması'),
                ),
              ],
              selected: {_method},
              onSelectionChanged: _isLoading
                  ? null
                  : (s) => setState(() => _method = s.first),
            ),
            const SizedBox(height: 12),
            Container(
              padding: const EdgeInsets.all(12),
              decoration: BoxDecoration(
                color: AppColors.info.withValues(alpha: 0.08),
                borderRadius: BorderRadius.circular(12),
              ),
              child: Row(
                children: [
                  const Icon(
                    Icons.info_outline,
                    color: AppColors.info,
                    size: 20,
                  ),
                  const SizedBox(width: 8),
                  Expanded(
                    child: Text(
                      _method == GkdMethod.redirect
                          ? 'Banka şifren sadece bankanın kendi sayfasına girilir. '
                                'FinCopilot şifreni görmez.'
                          : 'İsteği bankanın mobil uygulamasında onaylayacaksın. '
                                'FinCopilot şifreni görmez.',
                      style: theme.textTheme.bodySmall?.copyWith(
                        color: AppColors.info,
                      ),
                    ),
                  ),
                ],
              ),
            ),
            const SizedBox(height: 16),
            ElevatedButton(
              onPressed: _selectedHhsKod != null && !_isLoading ? _start : null,
              child: _isLoading
                  ? const SizedBox(
                      height: 20,
                      width: 20,
                      child: CircularProgressIndicator(
                        strokeWidth: 2,
                        color: Colors.white,
                      ),
                    )
                  : Text(
                      _method == GkdMethod.redirect
                          ? 'Bankaya Git ve Onayla'
                          : 'Onay İsteği Gönder',
                    ),
            ),
            const SizedBox(height: 8),
          ],
        ),
      ),
    );
  }
}

class _BankList extends StatelessWidget {
  const _BankList({
    required this.banks,
    required this.selected,
    required this.onSelect,
  });

  final List<Bank> banks;
  final String? selected;
  final ValueChanged<String> onSelect;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return ListView.separated(
      itemCount: banks.length,
      separatorBuilder: (_, _) => const SizedBox(height: 8),
      itemBuilder: (context, i) {
        final bank = banks[i];
        final isSelected = selected == bank.hhsKod;
        return Card(
          shape: RoundedRectangleBorder(
            borderRadius: BorderRadius.circular(12),
            side: BorderSide(
              color: isSelected
                  ? theme.colorScheme.primary
                  : Colors.grey.shade200,
              width: isSelected ? 2 : 1,
            ),
          ),
          child: ListTile(
            contentPadding: const EdgeInsets.symmetric(
              horizontal: 16,
              vertical: 8,
            ),
            leading: CircleAvatar(
              backgroundColor: theme.colorScheme.primary.withValues(alpha: 0.1),
              child: Icon(
                Icons.account_balance,
                color: theme.colorScheme.primary,
              ),
            ),
            title: Text(
              bank.name,
              style: theme.textTheme.titleSmall?.copyWith(
                fontWeight: FontWeight.w600,
              ),
            ),
            trailing: isSelected
                ? Icon(Icons.check_circle, color: theme.colorScheme.primary)
                : null,
            onTap: () => onSelect(bank.hhsKod),
          ),
        );
      },
    );
  }
}

class _ErrorRetry extends StatelessWidget {
  const _ErrorRetry({required this.message, required this.onRetry});

  final String message;
  final VoidCallback onRetry;

  @override
  Widget build(BuildContext context) => Center(
    child: Column(
      mainAxisSize: MainAxisSize.min,
      children: [
        Text(message, textAlign: TextAlign.center),
        const SizedBox(height: 12),
        OutlinedButton(onPressed: onRetry, child: const Text('Tekrar dene')),
      ],
    ),
  );
}
