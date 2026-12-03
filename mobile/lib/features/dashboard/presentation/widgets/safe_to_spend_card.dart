import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fincopilot/core/api/api_exception.dart';
import 'package:fincopilot/core/format/formatters.dart';
import 'package:fincopilot/core/theme/app_colors.dart';
import 'package:fincopilot/features/dashboard/data/safe_to_spend_repository.dart';
import 'package:fincopilot/features/transactions/data/transaction_repository.dart';

/// #8 Günlük harcama limiti: bugün ne kadar harcayabilirim?
class SafeToSpendCard extends ConsumerWidget {
  const SafeToSpendCard({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final theme = Theme.of(context);
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(20),
        child: ref
            .watch(safeToSpendProvider)
            .when(
              loading: () => const SizedBox(
                height: 96,
                child: Center(child: CircularProgressIndicator()),
              ),
              error: (e, _) => isNotYetAvailable(e)
                  ? Row(
                      children: [
                        Icon(
                          Icons.hourglass_empty,
                          color: Colors.grey.shade400,
                        ),
                        const SizedBox(width: 12),
                        Expanded(
                          child: Text(
                            'Günlük harcama limiti yakında burada.',
                            style: theme.textTheme.bodyMedium?.copyWith(
                              color: AppColors.textSecondaryLight,
                            ),
                          ),
                        ),
                      ],
                    )
                  : Row(
                      children: [
                        Expanded(child: Text(userMessageOf(e))),
                        TextButton(
                          onPressed: () => ref.invalidate(safeToSpendProvider),
                          child: const Text('Tekrar dene'),
                        ),
                      ],
                    ),
              data: (s) => _Content(s),
            ),
      ),
    );
  }
}

class _Content extends StatelessWidget {
  const _Content(this.s);

  final SafeToSpend s;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    String m(double v) => Fmt.money(v, s.currency);
    final over = s.remainingToday < 0;
    final color = switch (s.status) {
      SafeToSpendStatus.negative => AppColors.error,
      _ when over => AppColors.error,
      SafeToSpendStatus.tight => AppColors.warning,
      SafeToSpendStatus.ok => AppColors.primary,
    };
    final progress = s.dailyLimit <= 0
        ? 1.0
        : (s.spentToday / s.dailyLimit).clamp(0, 1).toDouble();
    final untilText = s.untilIsPayday
        ? 'Maaş gününe ${s.daysLeft} gün'
        : 'Ay sonuna ${s.daysLeft} gün';

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(
          over ? 'Bugünkü limit aşıldı' : 'Bugün harcayabileceğin',
          style: theme.textTheme.bodyMedium?.copyWith(
            color: AppColors.textSecondaryLight,
          ),
        ),
        const SizedBox(height: 4),
        Text(
          m(over ? -s.remainingToday : s.remainingToday),
          key: const Key('safeToSpendRemaining'),
          style: theme.textTheme.headlineLarge?.copyWith(
            fontWeight: FontWeight.bold,
            color: color,
          ),
        ),
        const SizedBox(height: 12),
        LinearProgressIndicator(
          value: progress,
          minHeight: 6,
          color: color,
          borderRadius: BorderRadius.circular(3),
        ),
        const SizedBox(height: 8),
        Text(
          'Günlük limit ${m(s.dailyLimit)} · bugün ${m(s.spentToday)} '
          'harcandı · $untilText',
          style: theme.textTheme.bodySmall?.copyWith(
            color: AppColors.textSecondaryLight,
          ),
        ),
        if (s.status == SafeToSpendStatus.negative) ...[
          const SizedBox(height: 12),
          Container(
            padding: const EdgeInsets.all(12),
            decoration: BoxDecoration(
              color: AppColors.error.withValues(alpha: 0.08),
              borderRadius: BorderRadius.circular(12),
            ),
            child: Row(
              children: [
                const Icon(Icons.warning_amber, color: AppColors.error),
                const SizedBox(width: 8),
                Expanded(
                  child: Text(
                    s.projectedNegativeDate == null
                        ? '${s.untilIsPayday ? 'Maaş gününe' : 'Ay sonuna'} '
                              'kadar bakiyen yetmeyebilir.'
                        : 'Bu gidişle ${Fmt.date(s.projectedNegativeDate!)} '
                              'tarihinde eksiye düşebilirsin.',
                    key: const Key('safeToSpendWarning'),
                    style: theme.textTheme.bodySmall?.copyWith(
                      color: AppColors.error,
                    ),
                  ),
                ),
              ],
            ),
          ),
        ],
      ],
    );
  }
}
