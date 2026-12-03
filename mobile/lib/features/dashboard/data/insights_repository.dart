import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fincopilot/core/api/api_call.dart';
import 'package:fincopilot/core/api/api_client.dart';
import 'package:fincopilot/core/constants/api_constants.dart';

/// #2 `get_future_obligations` ve #3 `get_spending_breakdown` — TASLAK
/// sözleşme (docs/durum-ve-plan.md §12). Tutarlar ve yüzdeler backend'de.

double _n(Object? v) => (v as num).toDouble();

enum ObligationType {
  cardPayment('card_payment', 'Kart ödemesi'),
  installment('installment', 'Taksit'),
  subscription('subscription', 'Abonelik'),
  rent('rent', 'Kira'),
  bill('bill', 'Fatura'),
  loan('loan', 'Kredi'),
  other('other', 'Ödeme');

  const ObligationType(this.code, this.label);
  final String code;
  final String label;

  static ObligationType of(String s) =>
      values.firstWhere((t) => t.code == s, orElse: () => other);
}

class Obligation {
  const Obligation({
    required this.date,
    required this.type,
    required this.title,
    required this.amount,
  });

  factory Obligation.fromJson(Map<String, dynamic> j) => Obligation(
    date: DateTime.parse(j['date'] as String),
    type: ObligationType.of(j['type'] as String),
    title: j['title'] as String,
    amount: _n(j['amount']),
  );

  final DateTime date;
  final ObligationType type;
  final String title;
  final double amount;
}

class Obligations {
  const Obligations({
    required this.currency,
    required this.days,
    required this.total,
    required this.items,
  });

  factory Obligations.fromJson(Map<String, dynamic> j) => Obligations(
    currency: j['currency'] as String,
    days: j['days'] as int,
    total: _n(j['total']),
    items: (j['items'] as List<dynamic>)
        .map((e) => Obligation.fromJson(e as Map<String, dynamic>))
        .toList(),
  );

  final String currency;
  final int days;
  final double total;
  final List<Obligation> items;
}

class SpendingGroup {
  const SpendingGroup({
    required this.name,
    required this.amount,
    required this.percent,
    required this.count,
    this.categoryId,
    this.slug,
  });

  factory SpendingGroup.fromJson(Map<String, dynamic> j) => SpendingGroup(
    categoryId: j['categoryId'] as int?,
    slug: j['slug'] as String?,
    name: j['name'] as String,
    amount: _n(j['amount']),
    percent: _n(j['percent']),
    count: j['count'] as int,
  );

  /// null = kategorisiz.
  final int? categoryId;
  final String? slug;
  final String name;
  final double amount;
  final double percent;
  final int count;
}

class SpendingBreakdown {
  const SpendingBreakdown({
    required this.currency,
    required this.total,
    required this.groups,
  });

  factory SpendingBreakdown.fromJson(Map<String, dynamic> j) =>
      SpendingBreakdown(
        currency: j['currency'] as String,
        total: _n(j['total']),
        groups: (j['groups'] as List<dynamic>)
            .map((e) => SpendingGroup.fromJson(e as Map<String, dynamic>))
            .toList(),
      );

  final String currency;
  final double total;
  final List<SpendingGroup> groups;
}

final obligationsProvider = FutureProvider.autoDispose<Obligations>(
  (ref) => apiCall(() async {
    final res = await ref
        .read(apiClientProvider)
        .get<Map<String, dynamic>>(
          ApiConstants.dashboardObligations,
          queryParameters: {'days': 30},
        );
    return Obligations.fromJson(res.data!);
  }),
  retry: (_, _) => null,
);

final spendingProvider = FutureProvider.autoDispose<SpendingBreakdown>(
  (ref) => apiCall(() async {
    final res = await ref
        .read(apiClientProvider)
        .get<Map<String, dynamic>>(
          ApiConstants.dashboardSpending,
          queryParameters: {'period': 'this_month'},
        );
    return SpendingBreakdown.fromJson(res.data!);
  }),
  retry: (_, _) => null,
);
