import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fincopilot/core/format/formatters.dart';
import 'package:fincopilot/core/theme/app_colors.dart';
import 'package:fincopilot/core/widgets/async_section.dart';
import 'package:fincopilot/features/cards/data/card_insights_repository.dart';

/// #5 kart döngüleri + #6 ödeme planı: her kredi kartı için son ödeme sayacı,
/// dönem borcu, kalan limit ve "ne zaman, ne kadar, hangi hesaptan" önerisi.
class CardCyclesScreen extends ConsumerWidget {
  const CardCyclesScreen({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    return Scaffold(
      appBar: AppBar(title: const Text('Kart Ödemeleri')),
      body: RefreshIndicator(
        onRefresh: () => ref
            .refresh(cardCyclesProvider.future)
            .catchError((_) => const <CardCycle>[]),
        child: ListView(
          padding: const EdgeInsets.all(16),
          children: [
            AsyncSection(
              value: ref.watch(cardCyclesProvider),
              soonText: 'Kart ödeme takibi yakında burada.',
              onRetry: () => ref.invalidate(cardCyclesProvider),
              data: (cycles) => cycles.isEmpty
                  ? const SoonNote('Bağlı kredi kartı yok.')
                  : Column(
                      children: [for (final c in cycles) _CycleCard(cycle: c)],
                    ),
            ),
          ],
        ),
      ),
    );
  }
}

class _CycleCard extends StatelessWidget {
  const _CycleCard({required this.cycle});

  final CardCycle cycle;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final c = cycle;
    String tl(double v) => Fmt.money(v, 'TRY');
    final (dueText, dueColor) = switch (c.daysLeft) {
      < 0 => ('Son ödeme geçti', AppColors.error),
      0 => ('Son ödeme bugün', AppColors.error),
      <= 3 => ('${c.daysLeft} gün kaldı', AppColors.warning),
      _ => ('${c.daysLeft} gün kaldı', AppColors.textSecondaryLight),
    };
    final plan = c.paymentPlan;

    return Card(
      margin: const EdgeInsets.only(bottom: 12),
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Row(
              children: [
                const Icon(Icons.credit_card),
                const SizedBox(width: 8),
                Expanded(
                  child: Text(
                    [
                      c.cardName,
                      if (c.lastDigits != null) '•••• ${c.lastDigits}',
                    ].join(' '),
                    style: theme.textTheme.titleSmall?.copyWith(
                      fontWeight: FontWeight.w600,
                    ),
                  ),
                ),
                Text(
                  dueText,
                  key: Key('due-${c.cardId}'),
                  style: theme.textTheme.labelMedium?.copyWith(color: dueColor),
                ),
              ],
            ),
            const SizedBox(height: 2),
            Text(
              '${c.bankName} · son ödeme ${Fmt.date(c.dueDate)} · '
              'sonraki kesim ${Fmt.date(c.nextStatementDate)}',
              style: theme.textTheme.bodySmall?.copyWith(
                color: AppColors.textSecondaryLight,
              ),
            ),
            const Divider(height: 24),
            Row(
              children: [
                Expanded(child: _Fig('Dönem borcu', tl(c.periodDebt))),
                Expanded(child: _Fig('Asgari', tl(c.minPayment))),
                Expanded(child: _Fig('Kalan limit', tl(c.availableLimit))),
              ],
            ),
            if (plan != null) ...[
              const SizedBox(height: 12),
              Container(
                padding: const EdgeInsets.all(12),
                decoration: BoxDecoration(
                  color:
                      (plan.sufficientBalance
                              ? AppColors.info
                              : AppColors.warning)
                          .withValues(alpha: 0.08),
                  borderRadius: BorderRadius.circular(12),
                ),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      'Önerilen: ${Fmt.date(plan.payOn)} tarihinde '
                      '${tl(plan.amount)} öde'
                      '${plan.fromAccountName == null ? '' : ' (${plan.fromAccountName})'}',
                      key: Key('plan-${c.cardId}'),
                      style: theme.textTheme.bodyMedium?.copyWith(
                        fontWeight: FontWeight.w600,
                      ),
                    ),
                    if (!plan.sufficientBalance) ...[
                      const SizedBox(height: 4),
                      Text(
                        'Hesaplarındaki bakiye bu ödemeye yetmiyor.',
                        style: theme.textTheme.bodySmall?.copyWith(
                          color: AppColors.warning,
                        ),
                      ),
                    ],
                    if (plan.minimumOnlyInterest > 0) ...[
                      const SizedBox(height: 4),
                      Text(
                        'Sadece asgariyi ödersen yaklaşık '
                        '${tl(plan.minimumOnlyInterest)} faiz çıkar.',
                        style: theme.textTheme.bodySmall,
                      ),
                    ],
                  ],
                ),
              ),
            ],
          ],
        ),
      ),
    );
  }
}

class _Fig extends StatelessWidget {
  const _Fig(this.label, this.value);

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
        Text(value, style: theme.textTheme.bodyMedium),
      ],
    );
  }
}
