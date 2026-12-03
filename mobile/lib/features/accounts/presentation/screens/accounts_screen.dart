import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:fincopilot/core/api/api_exception.dart';
import 'package:fincopilot/core/theme/app_colors.dart';
import 'package:fincopilot/features/accounts/data/bank_data_repository.dart';
import 'package:fincopilot/features/accounts/presentation/widgets/bank_data_tiles.dart';
import 'package:fincopilot/features/consent/data/consent_repository.dart';
import 'package:fincopilot/features/consent/domain/consent_models.dart';
import 'package:fincopilot/features/consent/presentation/widgets/connections_list.dart';
import 'package:fincopilot/features/transactions/domain/transaction_models.dart';

/// Hesaplar (`GET /accounts`), kartlar (`GET /cards`) ve banka bağlantıları
/// (`GET /consents`). Hiç bağlantı yoksa "Banka bağla" boş durumu.
class AccountsScreen extends ConsumerWidget {
  const AccountsScreen({super.key});

  Future<void> _refresh(WidgetRef ref) async {
    ref
      ..invalidate(consentsProvider)
      ..invalidate(accountsProvider)
      ..invalidate(cardsProvider);
    try {
      await Future.wait([
        ref.read(consentsProvider.future),
        ref.read(accountsProvider.future),
        ref.read(cardsProvider.future),
      ]);
    } catch (_) {
      // Hata ilgili bölümde gösterilir.
    }
  }

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final consents = ref.watch(consentsProvider);

    return Scaffold(
      appBar: AppBar(
        title: const Text('Hesaplar'),
        actions: [
          IconButton(
            icon: const Icon(Icons.add),
            onPressed: () => context.pushNamed('connectBank'),
            tooltip: 'Banka Bağla',
          ),
        ],
      ),
      body: consents.when(
        loading: () => const Center(child: CircularProgressIndicator()),
        error: (e, _) => _ErrorRetry(
          message: userMessageOf(e),
          onRetry: () => ref.invalidate(consentsProvider),
        ),
        data: (list) {
          if (list.isEmpty) return const ConnectionsEmptyState();
          final syncing = list.any(
            (c) =>
                c.phase == ConsentPhase.loadingData ||
                c.phase == ConsentPhase.awaitingBank,
          );
          return RefreshIndicator(
            onRefresh: () => _refresh(ref),
            child: ListView(
              padding: const EdgeInsets.all(16),
              children: [
                const _SectionHeader('Hesaplar'),
                _AccountsSection(syncing: syncing),
                const SizedBox(height: 16),
                const _SectionHeader('Kartlar'),
                _CardsSection(syncing: syncing),
                const SizedBox(height: 16),
                const _SectionHeader('Banka bağlantıları'),
                ConnectionTiles(consents: list),
              ],
            ),
          );
        },
      ),
    );
  }
}

class _AccountsSection extends ConsumerWidget {
  const _AccountsSection({required this.syncing});

  final bool syncing;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    return ref
        .watch(accountsProvider)
        .when(
          loading: () => const _SectionLoading(),
          error: (e, _) => _ErrorRetry(
            message: userMessageOf(e),
            onRetry: () => ref.invalidate(accountsProvider),
          ),
          data: (accounts) => accounts.isEmpty
              ? _SectionEmpty(
                  syncing
                      ? 'Hesapların getiriliyor; ilk yükleme birkaç dakika sürebilir.'
                      : 'Bu bankalarda listelenecek hesap yok.',
                )
              : Column(
                  children: [
                    for (final a in accounts)
                      Padding(
                        padding: const EdgeInsets.only(bottom: 8),
                        child: AccountTile(
                          account: a,
                          onTap: () => context.goNamed(
                            'transactions',
                            extra: TransactionFilter(
                              source: TransactionSource.account,
                              sourceId: a.id,
                              sourceLabel: a.name ?? a.bankName,
                            ),
                          ),
                        ),
                      ),
                  ],
                ),
        );
  }
}

class _CardsSection extends ConsumerWidget {
  const _CardsSection({required this.syncing});

  final bool syncing;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    return ref
        .watch(cardsProvider)
        .when(
          loading: () => const _SectionLoading(),
          error: (e, _) => _ErrorRetry(
            message: userMessageOf(e),
            onRetry: () => ref.invalidate(cardsProvider),
          ),
          data: (cards) => cards.isEmpty
              ? _SectionEmpty(
                  syncing
                      ? 'Kartların getiriliyor.'
                      : 'Bu bankalarda listelenecek kart yok.',
                )
              : Column(
                  children: [
                    for (final c in cards)
                      Padding(
                        padding: const EdgeInsets.only(bottom: 8),
                        child: CardTile(
                          card: c,
                          onTap: () => context.goNamed(
                            'transactions',
                            extra: TransactionFilter(
                              source: TransactionSource.card,
                              sourceId: c.id,
                              sourceLabel: c.name ?? c.type.label,
                            ),
                          ),
                        ),
                      ),
                  ],
                ),
        );
  }
}

class _SectionHeader extends StatelessWidget {
  const _SectionHeader(this.title);

  final String title;

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.only(bottom: 8),
    child: Text(
      title,
      style: Theme.of(
        context,
      ).textTheme.titleMedium?.copyWith(fontWeight: FontWeight.bold),
    ),
  );
}

class _SectionLoading extends StatelessWidget {
  const _SectionLoading();

  @override
  Widget build(BuildContext context) => const Padding(
    padding: EdgeInsets.symmetric(vertical: 16),
    child: Center(child: CircularProgressIndicator()),
  );
}

class _SectionEmpty extends StatelessWidget {
  const _SectionEmpty(this.message);

  final String message;

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.symmetric(vertical: 8),
    child: Text(
      message,
      style: Theme.of(
        context,
      ).textTheme.bodyMedium?.copyWith(color: AppColors.textSecondaryLight),
    ),
  );
}

class _ErrorRetry extends StatelessWidget {
  const _ErrorRetry({required this.message, required this.onRetry});

  final String message;
  final VoidCallback onRetry;

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.symmetric(vertical: 8),
    child: Row(
      children: [
        Expanded(child: Text(message)),
        TextButton(onPressed: onRetry, child: const Text('Tekrar dene')),
      ],
    ),
  );
}
