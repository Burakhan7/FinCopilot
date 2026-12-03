import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fincopilot/core/api/api_call.dart';
import 'package:fincopilot/core/api/api_client.dart';
import 'package:fincopilot/core/constants/api_constants.dart';

/// #5 `get_card_cycles`, #6 `plan_card_payment`, #5 `recommend_card` —
/// TASLAK sözleşme (docs/durum-ve-plan.md §12). Hesaplar backend'de.

double _n(Object? v) => (v as num).toDouble();
DateTime _d(Object? v) => DateTime.parse(v as String);

class PaymentPlan {
  const PaymentPlan({
    required this.payOn,
    required this.amount,
    required this.fromAccountName,
    required this.minimumOnlyInterest,
    required this.sufficientBalance,
  });

  factory PaymentPlan.fromJson(Map<String, dynamic> j) => PaymentPlan(
    payOn: _d(j['payOn']),
    amount: _n(j['amount']),
    fromAccountName: j['fromAccountName'] as String?,
    minimumOnlyInterest: _n(j['minimumOnlyInterest']),
    sufficientBalance: j['sufficientBalance'] as bool,
  );

  final DateTime payOn;
  final double amount;
  final String? fromAccountName;

  /// Sadece asgari ödenirse tahmini faiz.
  final double minimumOnlyInterest;
  final bool sufficientBalance;
}

class CardCycle {
  const CardCycle({
    required this.cardId,
    required this.cardName,
    required this.bankName,
    required this.statementDate,
    required this.dueDate,
    required this.daysLeft,
    required this.nextStatementDate,
    required this.periodDebt,
    required this.minPayment,
    required this.availableLimit,
    this.lastDigits,
    this.paymentPlan,
  });

  factory CardCycle.fromJson(Map<String, dynamic> j) => CardCycle(
    cardId: j['cardId'] as String,
    cardName: j['cardName'] as String,
    bankName: j['bankName'] as String,
    lastDigits: j['lastDigits'] as String?,
    statementDate: _d(j['statementDate']),
    dueDate: _d(j['dueDate']),
    daysLeft: j['daysLeft'] as int,
    nextStatementDate: _d(j['nextStatementDate']),
    periodDebt: _n(j['periodDebt']),
    minPayment: _n(j['minPayment']),
    availableLimit: _n(j['availableLimit']),
    paymentPlan: j['paymentPlan'] == null
        ? null
        : PaymentPlan.fromJson(j['paymentPlan'] as Map<String, dynamic>),
  );

  final String cardId;
  final String cardName;
  final String bankName;
  final String? lastDigits;
  final DateTime statementDate;
  final DateTime dueDate;
  final int daysLeft;
  final DateTime nextStatementDate;
  final double periodDebt;
  final double minPayment;
  final double availableLimit;
  final PaymentPlan? paymentPlan;
}

class RecommendedCard {
  const RecommendedCard({
    required this.cardId,
    required this.cardName,
    required this.bankName,
    required this.interestFreeDays,
    required this.paymentDate,
    required this.limitSufficient,
    this.lastDigits,
  });

  factory RecommendedCard.fromJson(Map<String, dynamic> j) => RecommendedCard(
    cardId: j['cardId'] as String,
    cardName: j['cardName'] as String,
    bankName: j['bankName'] as String,
    lastDigits: j['lastDigits'] as String?,
    interestFreeDays: j['interestFreeDays'] as int,
    paymentDate: _d(j['paymentDate']),
    limitSufficient: j['limitSufficient'] as bool,
  );

  final String cardId;
  final String cardName;
  final String bankName;
  final String? lastDigits;
  final int interestFreeDays;
  final DateTime paymentDate;
  final bool limitSufficient;
}

class CardRecommendation {
  const CardRecommendation({
    required this.currency,
    required this.reason,
    required this.alternatives,
    this.best,
  });

  factory CardRecommendation.fromJson(Map<String, dynamic> j) =>
      CardRecommendation(
        currency: j['currency'] as String,
        best: j['best'] == null
            ? null
            : RecommendedCard.fromJson(j['best'] as Map<String, dynamic>),
        reason: j['reason'] as String? ?? '',
        alternatives: (j['alternatives'] as List<dynamic>? ?? [])
            .map((e) => RecommendedCard.fromJson(e as Map<String, dynamic>))
            .toList(),
      );

  final String currency;

  /// null = hiçbir kartın limiti yetmiyor.
  final RecommendedCard? best;
  final String reason;
  final List<RecommendedCard> alternatives;
}

final cardCyclesProvider = FutureProvider.autoDispose<List<CardCycle>>(
  (ref) => apiCall(() async {
    final res = await ref
        .read(apiClientProvider)
        .get<List<dynamic>>(ApiConstants.cardCycles);
    return res.data!
        .map((e) => CardCycle.fromJson(e as Map<String, dynamic>))
        .toList();
  }),
  retry: (_, _) => null,
);

final cardInsightsRepositoryProvider = Provider<CardInsightsRepository>(
  (ref) => CardInsightsRepository(ref.read(apiClientProvider)),
);

class CardInsightsRepository {
  CardInsightsRepository(this._api);

  final ApiClient _api;

  Future<CardRecommendation> recommend(double amount) => apiCall(() async {
    final res = await _api.get<Map<String, dynamic>>(
      ApiConstants.cardRecommendation,
      queryParameters: {'amount': amount},
    );
    return CardRecommendation.fromJson(res.data!);
  });
}
