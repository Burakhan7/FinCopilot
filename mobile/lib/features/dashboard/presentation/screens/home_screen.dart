import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:fincopilot/core/api/api_exception.dart';
import 'package:fincopilot/core/format/formatters.dart';
import 'package:fincopilot/core/theme/app_colors.dart';
import 'package:fincopilot/features/alerts/alerts.dart';
import 'package:fincopilot/features/consent/data/consent_repository.dart';
import 'package:fincopilot/features/dashboard/data/insights_repository.dart';
import 'package:fincopilot/features/dashboard/data/overview_repository.dart';
import 'package:fincopilot/features/dashboard/presentation/widgets/insight_cards.dart';
import 'package:fincopilot/features/dashboard/data/safe_to_spend_repository.dart';
import 'package:fincopilot/features/dashboard/presentation/widgets/safe_to_spend_card.dart';
import 'package:fincopilot/features/transactions/data/transaction_repository.dart';
import 'package:fincopilot/features/transactions/presentation/widgets/transaction_detail_sheet.dart';
import 'package:fincopilot/features/transactions/presentation/widgets/transaction_tile.dart';

/// Ana ekran: günlük limit (#8), araçlar, mali tablo (#1), yaklaşan ödemeler
/// (#2), bu ayın harcama dağılımı (#3), son işlemler. Banka yoksa "Banka bağla".
class HomeScreen extends ConsumerWidget {
  const HomeScreen({super.key});

  Future<void> _refresh(WidgetRef ref) async {
    ref
      ..invalidate(consentsProvider)
      ..invalidate(alertsProvider)
      ..invalidate(safeToSpendProvider)
      ..invalidate(overviewProvider)
      ..invalidate(obligationsProvider)
      ..invalidate(spendingProvider)
      ..invalidate(recentTransactionsProvider);
    try {
      await ref.read(consentsProvider.future);
    } catch (_) {}
  }

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final consents = ref.watch(consentsProvider);
    final hasBank = consents.value?.isNotEmpty ?? false;

    return Scaffold(
      appBar: AppBar(
        title: const Text('FinCopilot'),
        actions: [if (hasBank) const AlertsBell()],
      ),
      body: RefreshIndicator(
        onRefresh: () => _refresh(ref),
        child: ListView(
          padding: const EdgeInsets.all(16),
          children: [
            if (consents.isLoading && !consents.hasValue)
              const Padding(
                padding: EdgeInsets.all(32),
                child: Center(child: CircularProgressIndicator()),
              )
            else if (!hasBank)
              _ConnectBankCard(onTap: () => context.pushNamed('connectBank'))
            else ...[
              const SafeToSpendCard(),
              const SizedBox(height: 8),
              const ToolsRow(),
              const SizedBox(height: 8),
              const _OverviewCard(),
              const SizedBox(height: 24),
              const _SectionHeader('Yaklaşan Ödemeler'),
              const SizedBox(height: 8),
              const UpcomingPaymentsCard(),
              const SizedBox(height: 24),
              const _SectionHeader('Bu Ay Harcamaların'),
              const SizedBox(height: 8),
              const SpendingBreakdownCard(),
              const SizedBox(height: 24),
              Row(
                children: [
                  const Expanded(child: _SectionHeader('Son İşlemler')),
                  TextButton(
                    onPressed: () => context.goNamed('transactions'),
                    child: const Text('Tümü'),
                  ),
                ],
              ),
              const _RecentTransactions(),
            ],
          ],
        ),
      ),
    );
  }
}

class _OverviewCard extends ConsumerWidget {
  const _OverviewCard();

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final theme = Theme.of(context);
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(20),
        child: ref
            .watch(overviewProvider)
            .when(
              loading: () => const SizedBox(
                height: 120,
                child: Center(child: CircularProgressIndicator()),
              ),
              error: (e, _) => isNotYetAvailable(e)
                  ? const _Soon('Mali tablo yakında burada.')
                  : Row(
                      children: [
                        Expanded(child: Text(userMessageOf(e))),
                        TextButton(
                          onPressed: () => ref.invalidate(overviewProvider),
                          child: const Text('Tekrar dene'),
                        ),
                      ],
                    ),
              data: (o) {
                String m(double v) => Fmt.money(v, o.currency);
                return Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      'Net durum',
                      style: theme.textTheme.bodyMedium?.copyWith(
                        color: AppColors.textSecondaryLight,
                      ),
                    ),
                    const SizedBox(height: 4),
                    Text(
                      m(o.netWorth),
                      key: const Key('netWorth'),
                      style: theme.textTheme.headlineMedium?.copyWith(
                        fontWeight: FontWeight.bold,
                        color: o.netWorth < 0
                            ? AppColors.error
                            : AppColors.primary,
                      ),
                    ),
                    const SizedBox(height: 16),
                    Row(
                      children: [
                        Expanded(
                          child: _Figure('Toplam nakit', m(o.totalCash)),
                        ),
                        Expanded(child: _Figure('Kart borcu', m(o.cardDebt))),
                      ],
                    ),
                    const SizedBox(height: 12),
                    Row(
                      children: [
                        Expanded(
                          child: _Figure('KMH kullanımı', m(o.overdraftUsed)),
                        ),
                        Expanded(
                          child: _Figure(
                            'Kullanılabilir limit',
                            m(o.availableCredit),
                          ),
                        ),
                      ],
                    ),
                    const SizedBox(height: 12),
                    Text(
                      [
                        'Güncelleme ${Fmt.dateTimeShort(o.asOf)}',
                        if (o.excludedCurrencies.isNotEmpty)
                          '${o.excludedCurrencies.join(', ')} hesapları dahil değil',
                      ].join(' · '),
                      style: theme.textTheme.labelSmall?.copyWith(
                        color: AppColors.textSecondaryLight,
                      ),
                    ),
                  ],
                );
              },
            ),
      ),
    );
  }
}

class _RecentTransactions extends ConsumerWidget {
  const _RecentTransactions();

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    return ref
        .watch(recentTransactionsProvider)
        .when(
          loading: () => const Padding(
            padding: EdgeInsets.all(16),
            child: Center(child: CircularProgressIndicator()),
          ),
          error: (e, _) => Card(
            child: Padding(
              padding: const EdgeInsets.all(16),
              child: isNotYetAvailable(e)
                  ? const _Soon('İşlem listesi yakında burada.')
                  : Text(userMessageOf(e)),
            ),
          ),
          data: (items) => items.isEmpty
              ? const Card(
                  child: Padding(
                    padding: EdgeInsets.all(16),
                    child: _Soon('Henüz işlem yok.'),
                  ),
                )
              : Card(
                  clipBehavior: Clip.antiAlias,
                  child: Column(
                    children: [
                      for (final t in items)
                        TransactionTile(
                          transaction: t,
                          onTap: () async {
                            final updated = await showTransactionDetail(
                              context,
                              t,
                            );
                            if (updated != null) {
                              ref.invalidate(recentTransactionsProvider);
                            }
                          },
                        ),
                    ],
                  ),
                ),
        );
  }
}

class _Figure extends StatelessWidget {
  const _Figure(this.label, this.value);

  final String label;
  final String value;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(
          label,
          style: theme.textTheme.labelSmall?.copyWith(
            color: AppColors.textSecondaryLight,
          ),
        ),
        Text(
          value,
          style: theme.textTheme.titleSmall?.copyWith(
            fontWeight: FontWeight.w600,
          ),
        ),
      ],
    );
  }
}

class _Soon extends StatelessWidget {
  const _Soon(this.text);

  final String text;

  @override
  Widget build(BuildContext context) => Row(
    children: [
      Icon(Icons.hourglass_empty, color: Colors.grey.shade400),
      const SizedBox(width: 12),
      Expanded(
        child: Text(
          text,
          style: Theme.of(
            context,
          ).textTheme.bodyMedium?.copyWith(color: AppColors.textSecondaryLight),
        ),
      ),
    ],
  );
}

class _ConnectBankCard extends StatelessWidget {
  const _ConnectBankCard({required this.onTap});

  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Card(
      color: AppColors.primary.withValues(alpha: 0.05),
      child: InkWell(
        onTap: onTap,
        borderRadius: BorderRadius.circular(16),
        child: Padding(
          padding: const EdgeInsets.all(20),
          child: Row(
            children: [
              Container(
                width: 48,
                height: 48,
                decoration: BoxDecoration(
                  color: AppColors.primary.withValues(alpha: 0.1),
                  borderRadius: BorderRadius.circular(12),
                ),
                child: const Icon(Icons.add_card, color: AppColors.primary),
              ),
              const SizedBox(width: 16),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      'Banka Bağla',
                      style: theme.textTheme.titleMedium?.copyWith(
                        fontWeight: FontWeight.w600,
                      ),
                    ),
                    const SizedBox(height: 4),
                    Text(
                      'Hesap ve kartlarını görmek için ilk bankanı bağla.',
                      style: theme.textTheme.bodySmall?.copyWith(
                        color: AppColors.textSecondaryLight,
                      ),
                    ),
                  ],
                ),
              ),
              const Icon(Icons.chevron_right, color: AppColors.primary),
            ],
          ),
        ),
      ),
    );
  }
}

class _SectionHeader extends StatelessWidget {
  const _SectionHeader(this.title);

  final String title;

  @override
  Widget build(BuildContext context) => Text(
    title,
    style: Theme.of(
      context,
    ).textTheme.titleMedium?.copyWith(fontWeight: FontWeight.bold),
  );
}
