import 'package:flutter/material.dart';
import 'package:fincopilot/core/format/formatters.dart';
import 'package:fincopilot/core/theme/app_colors.dart';
import 'package:fincopilot/features/accounts/domain/bank_data_models.dart';

/// Dokununca (ör. o hesabın işlemleri) dalga efekti olan kart.
class _TappableCard extends StatelessWidget {
  const _TappableCard({required this.child, this.onTap});

  final Widget child;
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context) => Card(
    clipBehavior: Clip.antiAlias,
    child: InkWell(onTap: onTap, child: child),
  );
}

class AccountTile extends StatelessWidget {
  const AccountTile({super.key, required this.account, this.onTap});

  final Account account;
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final balance = account.balance;
    final negative = (balance?.amount ?? 0) < 0;

    return _TappableCard(
      onTap: onTap,
      child: Padding(
        padding: const EdgeInsets.fromLTRB(16, 12, 16, 12),
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            CircleAvatar(
              backgroundColor: theme.colorScheme.primary.withValues(alpha: 0.1),
              child: Icon(
                Icons.account_balance_wallet_outlined,
                color: theme.colorScheme.primary,
              ),
            ),
            const SizedBox(width: 12),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    account.name ?? 'Vadesiz hesap',
                    style: theme.textTheme.titleSmall?.copyWith(
                      fontWeight: FontWeight.w600,
                    ),
                  ),
                  const SizedBox(height: 2),
                  Text(
                    [
                      account.bankName,
                      if (account.maskedIban != null) account.maskedIban!,
                    ].join(' · '),
                    style: theme.textTheme.bodySmall?.copyWith(
                      color: AppColors.textSecondaryLight,
                    ),
                  ),
                  if (balance?.availableOverdraft != null) ...[
                    const SizedBox(height: 4),
                    Text(
                      'Kullanılabilir KMH: '
                      '${Fmt.money(balance!.availableOverdraft!, balance.currency)}',
                      style: theme.textTheme.bodySmall,
                    ),
                  ],
                ],
              ),
            ),
            const SizedBox(width: 8),
            Column(
              crossAxisAlignment: CrossAxisAlignment.end,
              children: [
                Text(
                  balance == null
                      ? '—'
                      : Fmt.money(balance.amount, balance.currency),
                  key: Key('balance-${account.id}'),
                  style: theme.textTheme.titleMedium?.copyWith(
                    fontWeight: FontWeight.bold,
                    color: negative ? AppColors.error : null,
                  ),
                ),
                const SizedBox(height: 2),
                Text(
                  balance == null
                      ? 'Bakiye bekleniyor'
                      : Fmt.dateTimeShort(balance.at),
                  style: theme.textTheme.labelSmall?.copyWith(
                    color: AppColors.textSecondaryLight,
                  ),
                ),
              ],
            ),
          ],
        ),
      ),
    );
  }
}

class CardTile extends StatelessWidget {
  const CardTile({super.key, required this.card, this.today, this.onTap});

  final PaymentCard card;
  final VoidCallback? onTap;

  /// Test için; null = bugün.
  final DateTime? today;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final statement = card.lastStatement;

    return _TappableCard(
      onTap: onTap,
      child: Padding(
        padding: const EdgeInsets.fromLTRB(16, 12, 16, 12),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                CircleAvatar(
                  backgroundColor: theme.colorScheme.secondary.withValues(
                    alpha: 0.12,
                  ),
                  child: Icon(
                    card.type == CardType.credit
                        ? Icons.credit_card
                        : Icons.payment,
                    color: theme.colorScheme.secondary,
                  ),
                ),
                const SizedBox(width: 12),
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        card.name ?? card.type.label,
                        style: theme.textTheme.titleSmall?.copyWith(
                          fontWeight: FontWeight.w600,
                        ),
                      ),
                      const SizedBox(height: 2),
                      Text(
                        [
                          card.bankName,
                          if (card.lastDigits != null)
                            '•••• ${card.lastDigits}',
                          card.type.label,
                        ].join(' · '),
                        style: theme.textTheme.bodySmall?.copyWith(
                          color: AppColors.textSecondaryLight,
                        ),
                      ),
                    ],
                  ),
                ),
              ],
            ),
            if (statement != null) ...[
              const Divider(height: 24),
              _StatementView(statement: statement, today: today),
            ] else if (card.type == CardType.credit) ...[
              const SizedBox(height: 8),
              Text(
                'Ekstre bilgisi henüz yok.',
                style: theme.textTheme.bodySmall?.copyWith(
                  color: AppColors.textSecondaryLight,
                ),
              ),
            ],
          ],
        ),
      ),
    );
  }
}

class _StatementView extends StatelessWidget {
  const _StatementView({required this.statement, this.today});

  final Statement statement;
  final DateTime? today;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    // StatementDto para birimi döndürmüyor (tabloda `currency` var);
    // şimdilik TL. Öneri: docs/durum-ve-plan.md §12.
    String tl(double v) => Fmt.money(v, 'TRY');

    final days = Fmt.daysUntil(statement.dueDate, today: today);
    final (dueText, dueColor) = switch (days) {
      < 0 => ('Son ödeme tarihi geçti', AppColors.error),
      0 => ('Son ödeme bugün', AppColors.error),
      <= 3 => ('$days gün kaldı', AppColors.warning),
      _ => ('$days gün kaldı', AppColors.textSecondaryLight),
    };
    final limit = statement.creditLimit;
    final used = statement.usedLimit;

    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Row(
          children: [
            Expanded(
              child: _Figure(
                label: 'Dönem borcu',
                value: tl(statement.periodDebt),
              ),
            ),
            Expanded(
              child: _Figure(
                label: 'Asgari ödeme',
                value: tl(statement.minPayment),
              ),
            ),
          ],
        ),
        const SizedBox(height: 8),
        Row(
          children: [
            Icon(Icons.event, size: 16, color: dueColor),
            const SizedBox(width: 4),
            Text(
              'Son ödeme ${Fmt.date(statement.dueDate)} · $dueText',
              key: const Key('dueDate'),
              style: theme.textTheme.bodySmall?.copyWith(color: dueColor),
            ),
          ],
        ),
        if (limit != null && limit > 0 && used != null) ...[
          const SizedBox(height: 12),
          LinearProgressIndicator(
            value: (used / limit).clamp(0, 1).toDouble(),
            minHeight: 6,
            borderRadius: BorderRadius.circular(3),
          ),
          const SizedBox(height: 4),
          Text(
            'Kullanılan limit ${tl(used)} / ${tl(limit)}',
            style: theme.textTheme.labelSmall?.copyWith(
              color: AppColors.textSecondaryLight,
            ),
          ),
        ],
      ],
    );
  }
}

class _Figure extends StatelessWidget {
  const _Figure({required this.label, required this.value});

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
