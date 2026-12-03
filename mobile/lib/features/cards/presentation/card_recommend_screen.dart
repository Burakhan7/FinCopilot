import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fincopilot/core/api/api_exception.dart';
import 'package:fincopilot/core/format/formatters.dart';
import 'package:fincopilot/core/theme/app_colors.dart';
import 'package:fincopilot/core/widgets/amount_field.dart';
import 'package:fincopilot/core/widgets/async_section.dart';
import 'package:fincopilot/features/cards/data/card_insights_repository.dart';
import 'package:fincopilot/features/transactions/data/transaction_repository.dart';

/// #5 "Bugün bu harcamayı hangi kartla yapayım?" — en uzun faizsiz süre.
class CardRecommendScreen extends ConsumerStatefulWidget {
  const CardRecommendScreen({super.key});

  @override
  ConsumerState<CardRecommendScreen> createState() =>
      _CardRecommendScreenState();
}

class _CardRecommendScreenState extends ConsumerState<CardRecommendScreen> {
  final _formKey = GlobalKey<FormState>();
  final _amount = TextEditingController();
  bool _loading = false;
  CardRecommendation? _result;
  Object? _error;

  @override
  void dispose() {
    _amount.dispose();
    super.dispose();
  }

  Future<void> _ask() async {
    if (!_formKey.currentState!.validate()) return;
    FocusScope.of(context).unfocus();
    setState(() {
      _loading = true;
      _error = null;
    });
    try {
      final r = await ref
          .read(cardInsightsRepositoryProvider)
          .recommend(parseAmount(_amount.text)!);
      setState(() => _result = r);
    } catch (e) {
      setState(() {
        _error = e;
        _result = null;
      });
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final r = _result;

    return Scaffold(
      appBar: AppBar(title: const Text('Hangi Kartla Ödesem?')),
      body: ListView(
        padding: const EdgeInsets.all(16),
        children: [
          Text(
            'Bugün yapacağın harcamanın tutarını gir; faizsiz en uzun süreyi '
            'veren ve limiti yeten kartı gösterelim.',
            style: theme.textTheme.bodyMedium?.copyWith(
              color: AppColors.textSecondaryLight,
            ),
          ),
          const SizedBox(height: 16),
          Form(
            key: _formKey,
            child: AmountField(
              key: const Key('recommendAmount'),
              controller: _amount,
              enabled: !_loading,
              onSubmitted: (_) => _ask(),
            ),
          ),
          const SizedBox(height: 12),
          ElevatedButton(
            onPressed: _loading ? null : _ask,
            child: _loading
                ? const SizedBox(
                    height: 20,
                    width: 20,
                    child: CircularProgressIndicator(strokeWidth: 2),
                  )
                : const Text('Kart Öner'),
          ),
          const SizedBox(height: 24),
          if (_error != null)
            isNotYetAvailable(_error!)
                ? const SoonNote('Kart önerisi yakında.')
                : Text(
                    userMessageOf(_error!),
                    style: const TextStyle(color: AppColors.error),
                  ),
          if (r != null && r.best == null)
            const Card(
              child: Padding(
                padding: EdgeInsets.all(16),
                child: Text(
                  'Bu tutar için limiti yeten bir kartın yok.',
                  key: Key('noCard'),
                ),
              ),
            ),
          if (r?.best case final best?) ...[
            Card(
              color: AppColors.success.withValues(alpha: 0.08),
              child: Padding(
                padding: const EdgeInsets.all(16),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Row(
                      children: [
                        const Icon(Icons.verified, color: AppColors.success),
                        const SizedBox(width: 8),
                        Expanded(
                          child: Text(
                            _cardLabel(best),
                            key: const Key('bestCard'),
                            style: theme.textTheme.titleMedium?.copyWith(
                              fontWeight: FontWeight.bold,
                            ),
                          ),
                        ),
                      ],
                    ),
                    const SizedBox(height: 8),
                    Text(
                      '${best.interestFreeDays} gün faizsiz · ödeme '
                      '${Fmt.date(best.paymentDate)}',
                      key: const Key('bestDays'),
                    ),
                    if (r!.reason.isNotEmpty) ...[
                      const SizedBox(height: 8),
                      Text(r.reason, style: theme.textTheme.bodySmall),
                    ],
                  ],
                ),
              ),
            ),
            if (r.alternatives.isNotEmpty) ...[
              const SizedBox(height: 16),
              Text('Diğer kartlar', style: theme.textTheme.titleSmall),
              for (final a in r.alternatives)
                ListTile(
                  contentPadding: EdgeInsets.zero,
                  leading: const Icon(Icons.credit_card),
                  title: Text(_cardLabel(a)),
                  subtitle: Text(
                    a.limitSufficient
                        ? '${a.interestFreeDays} gün faizsiz'
                        : 'Limit yetmiyor',
                  ),
                ),
            ],
          ],
        ],
      ),
    );
  }

  static String _cardLabel(RecommendedCard c) => [
    c.cardName,
    if (c.lastDigits != null) '•••• ${c.lastDigits}',
    '· ${c.bankName}',
  ].join(' ');
}
