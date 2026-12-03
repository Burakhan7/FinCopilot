import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fincopilot/core/api/api_call.dart';
import 'package:fincopilot/core/api/api_client.dart';
import 'package:fincopilot/core/api/api_exception.dart';
import 'package:fincopilot/core/constants/api_constants.dart';
import 'package:fincopilot/core/format/formatters.dart';
import 'package:fincopilot/core/theme/app_colors.dart';
import 'package:fincopilot/core/widgets/async_section.dart';

// #4 `list_subscriptions` — TASLAK sözleşme (docs/durum-ve-plan.md §12).

class Subscription {
  const Subscription({
    required this.id,
    required this.name,
    required this.amount,
    required this.periodDays,
    required this.isSuggested,
    this.nextChargeDate,
    this.previousAmount,
  });

  factory Subscription.fromJson(Map<String, dynamic> j) {
    final inc = j['priceIncrease'] as Map<String, dynamic>?;
    final next = j['nextChargeDate'] as String?;
    return Subscription(
      id: j['id'] as String,
      name: j['name'] as String,
      amount: (j['amount'] as num).toDouble(),
      periodDays: j['periodDays'] as int,
      isSuggested: j['status'] == 'suggested',
      nextChargeDate: next == null ? null : DateTime.parse(next),
      previousAmount: inc == null ? null : (inc['from'] as num).toDouble(),
    );
  }

  final String id;
  final String name;
  final double amount;
  final int periodDays;

  /// true = tespit edildi, kullanıcı onayı bekliyor.
  final bool isSuggested;
  final DateTime? nextChargeDate;

  /// Fiyat arttıysa önceki tutar.
  final double? previousAmount;

  String get periodLabel => switch (periodDays) {
    >= 28 && <= 31 => 'aylık',
    >= 360 && <= 366 => 'yıllık',
    7 => 'haftalık',
    _ => '$periodDays günde bir',
  };
}

class SubscriptionList {
  const SubscriptionList({
    required this.currency,
    required this.monthlyTotal,
    required this.items,
  });

  factory SubscriptionList.fromJson(Map<String, dynamic> j) => SubscriptionList(
    currency: j['currency'] as String,
    monthlyTotal: (j['monthlyTotal'] as num).toDouble(),
    items: (j['items'] as List<dynamic>)
        .map((e) => Subscription.fromJson(e as Map<String, dynamic>))
        .toList(),
  );

  final String currency;

  /// Sadece onaylı aboneliklerin aylık toplamı (backend hesaplar).
  final double monthlyTotal;
  final List<Subscription> items;
}

final subscriptionsProvider = FutureProvider.autoDispose<SubscriptionList>(
  (ref) => apiCall(() async {
    final res = await ref
        .read(apiClientProvider)
        .get<Map<String, dynamic>>(ApiConstants.subscriptions);
    return SubscriptionList.fromJson(res.data!);
  }),
  retry: (_, _) => null,
);

Future<void> _setStatus(WidgetRef ref, String id, bool confirm) =>
    apiCall(() async {
      await ref
          .read(apiClientProvider)
          .put<Map<String, dynamic>>(
            ApiConstants.subscription(id),
            data: {'status': confirm ? 'confirmed' : 'rejected'},
          );
    });

/// Abonelikler: tespit edilenleri onayla/reddet, onaylılar ve aylık toplam.
class SubscriptionsScreen extends ConsumerWidget {
  const SubscriptionsScreen({super.key});

  Future<void> _decide(
    BuildContext context,
    WidgetRef ref,
    Subscription s,
    bool confirm,
  ) async {
    try {
      await _setStatus(ref, s.id, confirm);
      ref.invalidate(subscriptionsProvider);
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
    return Scaffold(
      appBar: AppBar(title: const Text('Abonelikler')),
      body: ListView(
        padding: const EdgeInsets.all(16),
        children: [
          AsyncSection(
            value: ref.watch(subscriptionsProvider),
            soonText: 'Abonelik takibi yakında burada.',
            onRetry: () => ref.invalidate(subscriptionsProvider),
            data: (list) {
              final suggested = list.items.where((s) => s.isSuggested).toList();
              final confirmed = list.items
                  .where((s) => !s.isSuggested)
                  .toList();
              String m(double v) => Fmt.money(v, list.currency);
              if (list.items.isEmpty) {
                return const SoonNote('Tekrarlayan ödeme bulunamadı.');
              }
              return Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  Card(
                    child: Padding(
                      padding: const EdgeInsets.all(16),
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(
                            'Aylık abonelik toplamı',
                            style: theme.textTheme.bodyMedium?.copyWith(
                              color: AppColors.textSecondaryLight,
                            ),
                          ),
                          Text(
                            m(list.monthlyTotal),
                            key: const Key('subsMonthly'),
                            style: theme.textTheme.headlineSmall?.copyWith(
                              fontWeight: FontWeight.bold,
                            ),
                          ),
                        ],
                      ),
                    ),
                  ),
                  if (suggested.isNotEmpty) ...[
                    const SizedBox(height: 16),
                    Text('Onay bekleyenler', style: theme.textTheme.titleSmall),
                    Text(
                      'Bunları tekrarlayan ödeme olarak tespit ettik. '
                      'Abonelik mi?',
                      style: theme.textTheme.bodySmall?.copyWith(
                        color: AppColors.textSecondaryLight,
                      ),
                    ),
                    const SizedBox(height: 8),
                    for (final s in suggested)
                      Card(
                        child: Padding(
                          padding: const EdgeInsets.fromLTRB(16, 8, 8, 8),
                          child: Row(
                            children: [
                              Expanded(child: _SubInfo(s, m)),
                              TextButton(
                                key: Key('reject-${s.id}'),
                                onPressed: () =>
                                    _decide(context, ref, s, false),
                                child: const Text('Değil'),
                              ),
                              FilledButton(
                                key: Key('confirm-${s.id}'),
                                onPressed: () => _decide(context, ref, s, true),
                                child: const Text('Abonelik'),
                              ),
                            ],
                          ),
                        ),
                      ),
                  ],
                  if (confirmed.isNotEmpty) ...[
                    const SizedBox(height: 16),
                    Text('Aboneliklerin', style: theme.textTheme.titleSmall),
                    const SizedBox(height: 8),
                    for (final s in confirmed)
                      Card(
                        child: Padding(
                          padding: const EdgeInsets.all(16),
                          child: _SubInfo(s, m),
                        ),
                      ),
                  ],
                ],
              );
            },
          ),
        ],
      ),
    );
  }
}

class _SubInfo extends StatelessWidget {
  const _SubInfo(this.s, this.money);

  final Subscription s;
  final String Function(double) money;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(
          s.name,
          style: theme.textTheme.titleSmall?.copyWith(
            fontWeight: FontWeight.w600,
          ),
        ),
        Text(
          [
            '${money(s.amount)} · ${s.periodLabel}',
            if (s.nextChargeDate != null)
              'sonraki ${Fmt.date(s.nextChargeDate!)}',
          ].join(' · '),
          style: theme.textTheme.bodySmall,
        ),
        if (s.previousAmount != null)
          Text(
            'Fiyat arttı: ${money(s.previousAmount!)} → ${money(s.amount)}',
            key: Key('increase-${s.id}'),
            style: theme.textTheme.bodySmall?.copyWith(
              color: AppColors.warning,
            ),
          ),
      ],
    );
  }
}
