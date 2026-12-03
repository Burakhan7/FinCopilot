import 'package:flutter/material.dart';
import 'package:fincopilot/core/theme/app_colors.dart';
import 'package:fincopilot/features/transactions/domain/transaction_models.dart';
import 'package:fincopilot/features/transactions/presentation/transaction_visuals.dart';

class TransactionTile extends StatelessWidget {
  const TransactionTile({super.key, required this.transaction, this.onTap});

  final TransactionItem transaction;
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final t = transaction;
    final subtitle = [
      t.category?.name ?? 'Kategorisiz',
      if (t.sourceName.isNotEmpty) t.sourceName,
      if ((t.installmentCount ?? 1) > 1) '${t.installmentCount} taksit',
    ].join(' · ');

    return ListTile(
      key: Key('tx-${t.id}'),
      onTap: onTap,
      contentPadding: const EdgeInsets.symmetric(horizontal: 16),
      leading: CircleAvatar(
        backgroundColor: theme.colorScheme.primary.withValues(alpha: 0.08),
        child: Icon(categoryIcon(t.category), color: theme.colorScheme.primary),
      ),
      title: Text(t.title, maxLines: 1, overflow: TextOverflow.ellipsis),
      subtitle: Text(
        subtitle,
        maxLines: 1,
        overflow: TextOverflow.ellipsis,
        style: theme.textTheme.bodySmall?.copyWith(
          color: t.category == null
              ? AppColors.warning
              : AppColors.textSecondaryLight,
        ),
      ),
      trailing: Text(
        signedAmount(t),
        style: theme.textTheme.titleSmall?.copyWith(
          fontWeight: FontWeight.w600,
          color: amountColor(t),
        ),
      ),
    );
  }
}
