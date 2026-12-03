import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fincopilot/core/api/api_call.dart';
import 'package:fincopilot/core/api/api_client.dart';
import 'package:fincopilot/core/constants/api_constants.dart';

/// Günlük harcama limitinin durumu. Eşikler backend kural motorunda.
enum SafeToSpendStatus {
  ok,

  /// Limit düşük ya da bugün aşıldı.
  tight,

  /// Maaş gününe kadar bakiye yetmiyor.
  negative;

  static SafeToSpendStatus of(String? s) => switch (s) {
    'tight' => tight,
    'negative' => negative,
    _ => ok,
  };
}

/// #8 `get_safe_to_spend` — TASLAK sözleşme (docs/durum-ve-plan.md §12).
/// Tüm tutarlar ve durum backend'de hesaplanır; mobil sadece gösterir.
class SafeToSpend {
  const SafeToSpend({
    required this.currency,
    required this.dailyLimit,
    required this.spentToday,
    required this.remainingToday,
    required this.until,
    required this.untilIsPayday,
    required this.daysLeft,
    required this.status,
    this.projectedNegativeDate,
  });

  factory SafeToSpend.fromJson(Map<String, dynamic> json) {
    double n(String k) => (json[k] as num).toDouble();
    final negative = json['projectedNegativeDate'] as String?;
    return SafeToSpend(
      currency: json['currency'] as String,
      dailyLimit: n('dailyLimit'),
      spentToday: n('spentToday'),
      remainingToday: n('remainingToday'),
      until: DateTime.parse(json['until'] as String),
      untilIsPayday: json['untilReason'] == 'payday',
      daysLeft: json['daysLeft'] as int,
      status: SafeToSpendStatus.of(json['status'] as String?),
      projectedNegativeDate: negative == null ? null : DateTime.parse(negative),
    );
  }

  final String currency;
  final double dailyLimit;
  final double spentToday;

  /// Negatifse bugünkü limit aşıldı.
  final double remainingToday;
  final DateTime until;

  /// false = maaş günü bilinmiyor, ay sonuna kadar hesaplandı.
  final bool untilIsPayday;
  final int daysLeft;
  final SafeToSpendStatus status;
  final DateTime? projectedNegativeDate;
}

final safeToSpendProvider = FutureProvider.autoDispose<SafeToSpend>(
  (ref) => apiCall(() async {
    final res = await ref
        .read(apiClientProvider)
        .get<Map<String, dynamic>>(ApiConstants.dashboardSafeToSpend);
    return SafeToSpend.fromJson(res.data!);
  }),
  retry: (_, _) => null,
);
