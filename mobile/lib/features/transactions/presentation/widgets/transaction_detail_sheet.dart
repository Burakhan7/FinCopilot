import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fincopilot/core/api/api_exception.dart';
import 'package:fincopilot/core/format/formatters.dart';
import 'package:fincopilot/core/theme/app_colors.dart';
import 'package:fincopilot/features/transactions/data/transaction_repository.dart';
import 'package:fincopilot/features/transactions/domain/transaction_models.dart';
import 'package:fincopilot/features/transactions/presentation/transaction_visuals.dart';

/// İşlem ayrıntısı + kategori düzeltme. Kaydedilirse güncel işlemle kapanır.
Future<TransactionItem?> showTransactionDetail(
  BuildContext context,
  TransactionItem transaction,
) => showModalBottomSheet<TransactionItem>(
  context: context,
  isScrollControlled: true,
  showDragHandle: true,
  builder: (_) => TransactionDetailSheet(transaction: transaction),
);

class TransactionDetailSheet extends ConsumerStatefulWidget {
  const TransactionDetailSheet({super.key, required this.transaction});

  final TransactionItem transaction;

  @override
  ConsumerState<TransactionDetailSheet> createState() =>
      _TransactionDetailSheetState();
}

class _TransactionDetailSheetState
    extends ConsumerState<TransactionDetailSheet> {
  late Category? _selected = widget.transaction.category;
  bool _applyToMerchant = true;
  bool _saving = false;
  String? _error;

  bool get _changed =>
      _selected != null && _selected != widget.transaction.category;

  Future<void> _save() async {
    setState(() {
      _saving = true;
      _error = null;
    });
    try {
      final updated = await ref
          .read(transactionRepositoryProvider)
          .setCategory(
            widget.transaction.id,
            _selected!.id,
            applyToMerchant:
                widget.transaction.merchantName != null && _applyToMerchant,
          );
      if (mounted) Navigator.pop(context, updated);
    } catch (e) {
      setState(() => _error = userMessageOf(e));
    } finally {
      if (mounted) setState(() => _saving = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final t = widget.transaction;
    final categories = ref.watch(categoriesProvider);
    final local = t.occurredAt.toLocal();

    return SafeArea(
      child: Padding(
        padding: EdgeInsets.fromLTRB(
          24,
          0,
          24,
          24 + MediaQuery.viewInsetsOf(context).bottom,
        ),
        child: SingleChildScrollView(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Text(
                signedAmount(t),
                textAlign: TextAlign.center,
                style: theme.textTheme.headlineMedium?.copyWith(
                  fontWeight: FontWeight.bold,
                  color: amountColor(t),
                ),
              ),
              const SizedBox(height: 4),
              Text(
                t.title,
                textAlign: TextAlign.center,
                style: theme.textTheme.titleMedium,
              ),
              const SizedBox(height: 16),
              _Row(
                'Tarih',
                '${Fmt.date(local)} '
                    '${local.hour.toString().padLeft(2, '0')}:'
                    '${local.minute.toString().padLeft(2, '0')}',
              ),
              _Row('Hesap / kart', '${t.bankName} · ${t.sourceName}'),
              if (t.merchantName != null && t.description.isNotEmpty)
                _Row('Açıklama', t.description),
              if ((t.installmentCount ?? 1) > 1)
                _Row('Taksit', '${t.installmentCount} taksit'),
              if (t.categorySource != null)
                _Row('Kategori kaynağı', switch (t.categorySource) {
                  'user' => 'Senin seçimin',
                  'ml' => 'Otomatik (model)',
                  _ => 'Otomatik (kural)',
                }),
              const Divider(height: 32),
              Text('Kategori', style: theme.textTheme.titleSmall),
              const SizedBox(height: 8),
              categories.when(
                loading: () => const Center(child: CircularProgressIndicator()),
                error: (e, _) => Text(
                  isNotYetAvailable(e)
                      ? 'Kategori düzeltme yakında.'
                      : userMessageOf(e),
                ),
                data: (list) => Wrap(
                  spacing: 8,
                  runSpacing: 8,
                  children: [
                    for (final c in list)
                      ChoiceChip(
                        avatar: Icon(categoryIcon(c), size: 18),
                        label: Text(c.name),
                        selected: _selected == c,
                        onSelected: _saving
                            ? null
                            : (_) => setState(() => _selected = c),
                      ),
                  ],
                ),
              ),
              if (t.merchantName != null) ...[
                const SizedBox(height: 8),
                SwitchListTile(
                  contentPadding: EdgeInsets.zero,
                  value: _applyToMerchant,
                  onChanged: _saving
                      ? null
                      : (v) => setState(() => _applyToMerchant = v),
                  title: Text('${t.merchantName} işlemlerinin hepsine uygula'),
                ),
              ],
              if (_error != null) ...[
                const SizedBox(height: 8),
                Text(_error!, style: const TextStyle(color: AppColors.error)),
              ],
              const SizedBox(height: 16),
              ElevatedButton(
                onPressed: _changed && !_saving ? _save : null,
                child: _saving
                    ? const SizedBox(
                        height: 20,
                        width: 20,
                        child: CircularProgressIndicator(strokeWidth: 2),
                      )
                    : const Text('Kategoriyi Kaydet'),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class _Row extends StatelessWidget {
  const _Row(this.label, this.value);

  final String label;
  final String value;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 4),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          SizedBox(
            width: 120,
            child: Text(
              label,
              style: theme.textTheme.bodySmall?.copyWith(
                color: AppColors.textSecondaryLight,
              ),
            ),
          ),
          Expanded(child: Text(value, style: theme.textTheme.bodyMedium)),
        ],
      ),
    );
  }
}
