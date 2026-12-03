import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:fincopilot/core/format/formatters.dart';
import 'package:fincopilot/core/theme/app_colors.dart';
import 'package:fincopilot/core/widgets/async_section.dart';
import 'package:fincopilot/features/dashboard/data/insights_repository.dart';
import 'package:fincopilot/features/transactions/domain/transaction_models.dart';
import 'package:fincopilot/features/transactions/presentation/transaction_visuals.dart';

IconData _obligationIcon(ObligationType t) => switch (t) {
  ObligationType.cardPayment => Icons.credit_card,
  ObligationType.installment => Icons.view_week_outlined,
  ObligationType.subscription => Icons.subscriptions_outlined,
  ObligationType.rent => Icons.home_outlined,
  ObligationType.bill => Icons.receipt_outlined,
  ObligationType.loan => Icons.account_balance_outlined,
  ObligationType.other => Icons.event_note,
};

String _dueLabel(DateTime d) {
  final days = Fmt.daysUntil(d);
  return switch (days) {
    < 0 => 'gecikti',
    0 => 'bugün',
    1 => 'yarın',
    _ => '$days gün',
  };
}

/// #2 Önümüzdeki 30 günün ödemeleri (ilk 5) ve toplamı.
class UpcomingPaymentsCard extends ConsumerWidget {
  const UpcomingPaymentsCard({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final theme = Theme.of(context);
    return Card(
      clipBehavior: Clip.antiAlias,
      child: Padding(
        padding: const EdgeInsets.symmetric(vertical: 12),
        child: AsyncSection(
          value: ref.watch(obligationsProvider),
          soonText: 'Ödeme takvimi yakında burada.',
          onRetry: () => ref.invalidate(obligationsProvider),
          data: (o) {
            if (o.items.isEmpty) {
              return const Padding(
                padding: EdgeInsets.symmetric(horizontal: 16),
                child: SoonNote('Önümüzdeki 30 günde bilinen ödeme yok.'),
              );
            }
            return Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                for (final item in o.items.take(5))
                  ListTile(
                    dense: true,
                    leading: Icon(_obligationIcon(item.type)),
                    title: Text(item.title),
                    subtitle: Text(
                      '${Fmt.date(item.date)} · ${_dueLabel(item.date)}',
                    ),
                    trailing: Text(
                      Fmt.money(item.amount, o.currency),
                      style: theme.textTheme.titleSmall?.copyWith(
                        fontWeight: FontWeight.w600,
                        color: Fmt.daysUntil(item.date) <= 2
                            ? AppColors.warning
                            : null,
                      ),
                    ),
                  ),
                Padding(
                  padding: const EdgeInsets.fromLTRB(16, 4, 16, 0),
                  child: Text(
                    '${o.days} günde toplam ${Fmt.money(o.total, o.currency)}'
                    '${o.items.length > 5 ? ' · ${o.items.length} ödeme' : ''}',
                    key: const Key('obligationsTotal'),
                    style: theme.textTheme.labelMedium?.copyWith(
                      color: AppColors.textSecondaryLight,
                    ),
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

/// #3 Bu ayın harcama dağılımı — paketsiz yatay çubuklar (grafik paketi
/// kararı ⚖ #4 verilince halka grafiğe çevrilebilir). Dokununca o
/// kategorinin bu ayki işlemleri.
class SpendingBreakdownCard extends ConsumerWidget {
  const SpendingBreakdownCard({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final theme = Theme.of(context);
    return Card(
      clipBehavior: Clip.antiAlias,
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: AsyncSection(
          value: ref.watch(spendingProvider),
          soonText: 'Harcama dağılımı yakında burada.',
          onRetry: () => ref.invalidate(spendingProvider),
          data: (s) {
            if (s.groups.isEmpty) {
              return const SoonNote('Bu ay henüz harcama yok.');
            }
            return Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                Text(
                  'Bu ay ${Fmt.money(s.total, s.currency)}',
                  key: const Key('spendingTotal'),
                  style: theme.textTheme.titleMedium?.copyWith(
                    fontWeight: FontWeight.bold,
                  ),
                ),
                const SizedBox(height: 12),
                for (final g in s.groups.take(6))
                  _SpendingBar(group: g, currency: s.currency),
              ],
            );
          },
        ),
      ),
    );
  }
}

class _SpendingBar extends StatelessWidget {
  const _SpendingBar({required this.group, required this.currency});

  final SpendingGroup group;
  final String currency;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final category = group.categoryId == null
        ? null
        : Category(
            id: group.categoryId!,
            slug: group.slug ?? '',
            name: group.name,
          );

    return InkWell(
      key: Key('spending-${group.categoryId ?? 'none'}'),
      onTap: category == null
          ? null
          : () => context.goNamed(
              'transactions',
              extra: TransactionFilter(
                category: category,
                period: PeriodPreset.thisMonth,
              ),
            ),
      child: Padding(
        padding: const EdgeInsets.symmetric(vertical: 6),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Row(
              children: [
                Icon(categoryIcon(category), size: 18),
                const SizedBox(width: 8),
                Expanded(child: Text(group.name)),
                Text(
                  '${Fmt.money(group.amount, currency)} · '
                  '%${group.percent.toStringAsFixed(0)}',
                  style: theme.textTheme.bodySmall,
                ),
              ],
            ),
            const SizedBox(height: 4),
            LinearProgressIndicator(
              value: (group.percent / 100).clamp(0, 1).toDouble(),
              minHeight: 6,
              borderRadius: BorderRadius.circular(3),
            ),
          ],
        ),
      ),
    );
  }
}

/// Araçlar: kart ödemeleri, kart önerisi, abonelikler, masraf simülasyonu.
class ToolsRow extends StatelessWidget {
  const ToolsRow({super.key});

  static const _tools = [
    (Icons.event_available, 'Kart ödemeleri', 'cardCycles'),
    (Icons.recommend_outlined, 'Hangi kart?', 'cardRecommend'),
    (Icons.subscriptions_outlined, 'Abonelikler', 'subscriptions'),
    (Icons.calculate_outlined, 'Simülasyon', 'simulate'),
  ];

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Row(
      children: [
        for (final (icon, label, route) in _tools)
          Expanded(
            child: InkWell(
              borderRadius: BorderRadius.circular(12),
              onTap: () => context.pushNamed(route),
              child: Padding(
                padding: const EdgeInsets.symmetric(vertical: 8),
                child: Column(
                  children: [
                    CircleAvatar(
                      backgroundColor: theme.colorScheme.primary.withValues(
                        alpha: 0.1,
                      ),
                      child: Icon(icon, color: theme.colorScheme.primary),
                    ),
                    const SizedBox(height: 6),
                    Text(
                      label,
                      textAlign: TextAlign.center,
                      style: theme.textTheme.labelSmall,
                    ),
                  ],
                ),
              ),
            ),
          ),
      ],
    );
  }
}
