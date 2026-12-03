import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';
import 'package:fincopilot/core/api/api_client.dart';
import 'package:fincopilot/core/api/api_exception.dart';
import 'package:fincopilot/core/constants/api_constants.dart';

/// GET /overview: ana sayfa özeti (hesaplamalar backend'de).
class Overview {
  const Overview({
    required this.connectedBanks,
    required this.cash,
    required this.kmhUsed,
    required this.cardDebt,
    required this.upcomingPayments,
    required this.recentTransactions,
  });

  factory Overview.fromJson(Map<String, dynamic> j) => Overview(
    connectedBanks: j['connectedBanks'] as int,
    cash: {
      for (final c in (j['cash'] as List).cast<Map<String, dynamic>>())
        c['paraBirimi'] as String: (c['total'] as num).toDouble(),
    },
    kmhUsed: (j['kmhUsed'] as num).toDouble(),
    cardDebt: (j['cardDebt'] as num).toDouble(),
    upcomingPayments: (j['upcomingPayments'] as List)
        .cast<Map<String, dynamic>>()
        .map(UpcomingPayment.fromJson)
        .toList(),
    recentTransactions: (j['recentTransactions'] as List)
        .cast<Map<String, dynamic>>()
        .map(RecentTransaction.fromJson)
        .toList(),
  );

  final int connectedBanks;

  /// Para birimi → net bakiye (döviz TL'ye çevrilmez).
  final Map<String, double> cash;
  final double kmhUsed;
  final double cardDebt;
  final List<UpcomingPayment> upcomingPayments;
  final List<RecentTransaction> recentTransactions;
}

class UpcomingPayment {
  const UpcomingPayment({
    required this.bankName,
    required this.cardName,
    required this.sonNo,
    required this.dueDate,
    required this.periodDebt,
    required this.minPayment,
  });

  factory UpcomingPayment.fromJson(Map<String, dynamic> j) => UpcomingPayment(
    bankName: j['bankName'] as String,
    cardName: j['cardName'] as String,
    sonNo: j['sonNo'] as String? ?? '',
    dueDate: DateTime.parse(j['dueDate'] as String),
    periodDebt: (j['periodDebt'] as num).toDouble(),
    minPayment: (j['minPayment'] as num).toDouble(),
  );

  final String bankName;
  final String cardName;
  final String sonNo;
  final DateTime dueDate;
  final double periodDebt;
  final double minPayment;
}

class RecentTransaction {
  const RecentTransaction({
    required this.occurredAt,
    required this.description,
    required this.amount,
    required this.currency,
    required this.isIncome,
    required this.isCard,
    required this.bankName,
    required this.sourceName,
  });

  factory RecentTransaction.fromJson(Map<String, dynamic> j) =>
      RecentTransaction(
        occurredAt: DateTime.parse(j['occurredAt'] as String).toLocal(),
        description: j['description'] as String,
        amount: (j['amount'] as num).toDouble(),
        currency: j['currency'] as String,
        isIncome: j['direction'] == 'A',
        isCard: j['source'] == 'card',
        bankName: j['bankName'] as String,
        sourceName: j['sourceName'] as String,
      );

  final DateTime occurredAt;
  final String description;
  final double amount;
  final String currency;

  /// Hesaba giriş veya kartta iade.
  final bool isIncome;
  final bool isCard;
  final String bankName;
  final String sourceName;
}

/// Tutar biçimi: ₺1.234,50 / USD 1.850,00
String formatMoney(double value, String currency) => NumberFormat.currency(
  locale: 'tr_TR',
  symbol: currency == 'TRY' ? '₺' : '$currency ',
).format(value);

final overviewProvider = FutureProvider.autoDispose<Overview>((ref) async {
  try {
    final res = await ref
        .read(apiClientProvider)
        .get<Map<String, dynamic>>(ApiConstants.overview);
    return Overview.fromJson(res.data!);
  } catch (e) {
    throw ApiException.from(e);
  }
});
