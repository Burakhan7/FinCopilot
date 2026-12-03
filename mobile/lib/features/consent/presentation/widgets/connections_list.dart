import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:fincopilot/core/api/api_exception.dart';
import 'package:fincopilot/core/theme/app_colors.dart';
import 'package:fincopilot/features/consent/data/consent_repository.dart';
import 'package:fincopilot/features/consent/domain/consent_models.dart';

/// Bağlı bankalar (`GET /consents`) ve bağlantı kaldırma (`DELETE /consents/{id}`).
/// Hiç bağlantı yoksa "Banka bağla" boş durumu.
class ConnectionsList extends ConsumerWidget {
  const ConnectionsList({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final consents = ref.watch(consentsProvider);

    return consents.when(
      loading: () => const Center(child: CircularProgressIndicator()),
      error: (e, _) => Center(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Text(userMessageOf(e), textAlign: TextAlign.center),
            const SizedBox(height: 12),
            OutlinedButton(
              onPressed: () => ref.invalidate(consentsProvider),
              child: const Text('Tekrar dene'),
            ),
          ],
        ),
      ),
      data: (list) {
        // Süresi dolmuş / iptal olanlar en altta.
        final visible = [
          ...list.where((c) => c.phase != ConsentPhase.ended),
          ...list.where((c) => c.phase == ConsentPhase.ended),
        ];
        if (visible.isEmpty) return const _EmptyState();
        return RefreshIndicator(
          onRefresh: () => ref.refresh(consentsProvider.future),
          child: ListView.separated(
            padding: const EdgeInsets.all(16),
            itemCount: visible.length,
            separatorBuilder: (_, _) => const SizedBox(height: 8),
            itemBuilder: (context, i) => _ConsentTile(consent: visible[i]),
          ),
        );
      },
    );
  }
}

class _ConsentTile extends ConsumerWidget {
  const _ConsentTile({required this.consent});

  final Consent consent;

  Future<void> _revoke(BuildContext context, WidgetRef ref) async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: const Text('Bağlantıyı kaldır'),
        content: Text(
          '${consent.bankName} bağlantısı kaldırılacak; bu bankadan yeni '
          'veri alınmayacak. Tekrar bağlamak için banka onayı gerekir.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(context, false),
            child: const Text('Vazgeç'),
          ),
          FilledButton(
            style: FilledButton.styleFrom(backgroundColor: AppColors.error),
            onPressed: () => Navigator.pop(context, true),
            child: const Text('Kaldır'),
          ),
        ],
      ),
    );
    if (confirmed != true) return;

    try {
      await ref.read(consentRepositoryProvider).revoke(consent.id);
      ref.invalidate(consentsProvider);
    } catch (e) {
      if (context.mounted) {
        ScaffoldMessenger.of(
          context,
        ).showSnackBar(SnackBar(content: Text(userMessageOf(e))));
      }
    }
  }

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final theme = Theme.of(context);
    final (label, color) = switch (consent.phase) {
      ConsentPhase.awaitingBank => ('Onay bekleniyor', AppColors.info),
      ConsentPhase.loadingData => ('Veriler geliyor', AppColors.info),
      ConsentPhase.ready => ('Bağlı', AppColors.success),
      ConsentPhase.dataDelayed => ('Bağlı · gecikmeli', AppColors.warning),
      ConsentPhase.ended => (consent.durum, AppColors.textSecondaryLight),
    };
    final active = consent.phase != ConsentPhase.ended;

    return Card(
      child: ListTile(
        leading: CircleAvatar(
          backgroundColor: color.withValues(alpha: 0.12),
          child: Icon(Icons.account_balance, color: color),
        ),
        title: Text(
          consent.bankName,
          style: theme.textTheme.titleSmall?.copyWith(
            fontWeight: FontWeight.w600,
          ),
        ),
        subtitle: Text(_subtitle(label)),
        onTap: active
            ? () => context.pushNamed(
                'consentProgress',
                pathParameters: {'id': consent.id},
              )
            : null,
        trailing: active
            ? PopupMenuButton<String>(
                tooltip: 'Seçenekler',
                onSelected: (_) => _revoke(context, ref),
                itemBuilder: (_) => const [
                  PopupMenuItem(
                    value: 'revoke',
                    child: Text('Bağlantıyı kaldır'),
                  ),
                ],
              )
            : null,
      ),
    );
  }

  String _subtitle(String label) {
    final sync = consent.lastSync;
    final finished = sync?.finishedAt;
    if (consent.phase == ConsentPhase.ready && finished != null) {
      final t = finished.toLocal();
      String two(int n) => n.toString().padLeft(2, '0');
      final when =
          '${two(t.day)}.${two(t.month)} ${two(t.hour)}:${two(t.minute)}';
      return '$label · son güncelleme $when';
    }
    return label;
  }
}

class _EmptyState extends StatelessWidget {
  const _EmptyState();

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Center(
      child: Padding(
        padding: const EdgeInsets.all(32),
        child: Column(
          mainAxisAlignment: MainAxisAlignment.center,
          children: [
            Icon(
              Icons.account_balance_outlined,
              size: 80,
              color: Colors.grey.shade400,
            ),
            const SizedBox(height: 24),
            Text(
              'Henüz banka bağlanmadı',
              style: theme.textTheme.titleLarge?.copyWith(
                fontWeight: FontWeight.bold,
              ),
            ),
            const SizedBox(height: 8),
            Text(
              'Hesap ve kartlarını görmek için bir banka bağla.',
              style: theme.textTheme.bodyLarge?.copyWith(
                color: AppColors.textSecondaryLight,
              ),
              textAlign: TextAlign.center,
            ),
            const SizedBox(height: 32),
            ElevatedButton.icon(
              onPressed: () => context.pushNamed('connectBank'),
              icon: const Icon(Icons.add),
              label: const Text('Banka Bağla'),
            ),
          ],
        ),
      ),
    );
  }
}
