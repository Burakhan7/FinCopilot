/// Backend `AccountDto`, `BalanceDto`, `CardDto`, `StatementDto`.
///
/// Tutarlar JSON'da sayı (⚖ #6 tutar tipi kararı henüz verilmedi). Burada
/// sadece gösterim için `double`; hesaplama backend'in işi.
library;

double _num(Object? v) => (v as num).toDouble();
double? _numOrNull(Object? v) => v == null ? null : (v as num).toDouble();

class Balance {
  const Balance({
    required this.amount,
    required this.currency,
    required this.at,
    this.availableOverdraft,
  });

  factory Balance.fromJson(Map<String, dynamic> json) => Balance(
    amount: _num(json['bkyTtr']),
    availableOverdraft: _numOrNull(json['kulKrdTtr']),
    currency: json['paraBirimi'] as String,
    at: DateTime.parse(json['bkyZmn'] as String),
  );

  /// `bkyTtr`: hesap bakiyesi.
  final double amount;

  /// `kulKrdTtr`: kullanılabilir kredi (KMH) tutarı; KMH yoksa null.
  final double? availableOverdraft;
  final String currency;

  /// `bkyZmn`: bakiyenin bankadaki zamanı.
  final DateTime at;
}

class Account {
  const Account({
    required this.id,
    required this.hhsKod,
    required this.bankName,
    required this.currency,
    this.maskedIban,
    this.name,
    this.type,
    this.balance,
  });

  factory Account.fromJson(Map<String, dynamic> json) => Account(
    id: json['id'] as String,
    hhsKod: json['hhsKod'] as String,
    bankName: json['bankName'] as String,
    maskedIban: json['hspNoMasked'] as String?,
    name: json['name'] as String?,
    currency: json['paraBirimi'] as String,
    type: json['hspTip'] as String?,
    balance: json['balance'] == null
        ? null
        : Balance.fromJson(json['balance'] as Map<String, dynamic>),
  );

  final String id;
  final String hhsKod;
  final String bankName;
  final String? maskedIban;
  final String? name;
  final String currency;
  final String? type;

  /// İlk bakiye henüz alınmadıysa null.
  final Balance? balance;
}

/// Kredi kartı ekstresi. Tarihler backend'de `DateOnly` (yyyy-MM-dd).
class Statement {
  const Statement({
    required this.statementDate,
    required this.dueDate,
    required this.periodDebt,
    required this.minPayment,
    this.creditLimit,
    this.usedLimit,
  });

  factory Statement.fromJson(Map<String, dynamic> json) => Statement(
    statementDate: DateTime.parse(json['statementDate'] as String),
    dueDate: DateTime.parse(json['dueDate'] as String),
    periodDebt: _num(json['periodDebt']),
    minPayment: _num(json['minPayment']),
    creditLimit: _numOrNull(json['creditLimit']),
    usedLimit: _numOrNull(json['usedLimit']),
  );

  final DateTime statementDate;
  final DateTime dueDate;
  final double periodDebt;
  final double minPayment;
  final double? creditLimit;
  final double? usedLimit;
}

enum CardType {
  debit('B', 'Banka kartı'),
  credit('K', 'Kredi kartı'),
  prepaid('P', 'Ön ödemeli kart'),
  other('', 'Kart');

  const CardType(this.code, this.label);
  final String code;
  final String label;

  static CardType of(String code) =>
      values.firstWhere((t) => t.code == code, orElse: () => other);
}

class PaymentCard {
  const PaymentCard({
    required this.id,
    required this.hhsKod,
    required this.bankName,
    required this.type,
    this.lastDigits,
    this.name,
    this.lastStatement,
  });

  factory PaymentCard.fromJson(Map<String, dynamic> json) => PaymentCard(
    id: json['id'] as String,
    hhsKod: json['hhsKod'] as String,
    bankName: json['bankName'] as String,
    lastDigits: json['sonNo'] as String?,
    type: CardType.of(json['kartTipi'] as String),
    name: json['name'] as String?,
    lastStatement: json['lastStatement'] == null
        ? null
        : Statement.fromJson(json['lastStatement'] as Map<String, dynamic>),
  );

  final String id;
  final String hhsKod;
  final String bankName;
  final String? lastDigits;
  final CardType type;
  final String? name;

  /// Sadece kredi kartında ve ekstre alındıysa.
  final Statement? lastStatement;
}
