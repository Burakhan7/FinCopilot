import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fincopilot/core/api/api_call.dart';
import 'package:fincopilot/core/api/api_client.dart';
import 'package:fincopilot/core/constants/api_constants.dart';

/// #1 `get_financial_overview` — TASLAK sözleşme (docs/durum-ve-plan.md §12).
/// Tüm rakamlar backend'de hesaplanır; mobil sadece gösterir.
class FinancialOverview {
  const FinancialOverview({
    required this.asOf,
    required this.currency,
    required this.totalCash,
    required this.cardDebt,
    required this.overdraftUsed,
    required this.availableCredit,
    required this.netWorth,
    this.excludedCurrencies = const [],
  });

  factory FinancialOverview.fromJson(Map<String, dynamic> json) {
    double n(String k) => (json[k] as num).toDouble();
    return FinancialOverview(
      asOf: DateTime.parse(json['asOf'] as String),
      currency: json['currency'] as String,
      totalCash: n('totalCash'),
      cardDebt: n('cardDebt'),
      overdraftUsed: n('overdraftUsed'),
      availableCredit: n('availableCredit'),
      netWorth: n('netWorth'),
      excludedCurrencies: (json['excludedCurrencies'] as List<dynamic>? ?? [])
          .cast<String>(),
    );
  }

  final DateTime asOf;
  final String currency;
  final double totalCash;
  final double cardDebt;
  final double overdraftUsed;
  final double availableCredit;
  final double netWorth;

  /// Toplama katılmayan döviz cinsleri (⚖ döviz hesapları kararı).
  final List<String> excludedCurrencies;
}

final overviewProvider = FutureProvider.autoDispose<FinancialOverview>(
  (ref) => apiCall(() async {
    final res = await ref
        .read(apiClientProvider)
        .get<Map<String, dynamic>>(ApiConstants.dashboardOverview);
    return FinancialOverview.fromJson(res.data!);
  }),
  retry: (_, _) => null,
);
