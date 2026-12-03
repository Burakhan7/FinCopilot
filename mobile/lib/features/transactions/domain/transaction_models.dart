/// `GET /transactions`, `GET /categories` — TASLAK sözleşme
/// (docs/durum-ve-plan.md §12). Şekil değişirse sadece bu dosya ve
/// `data/transaction_repository.dart` değişir.
library;

class Category {
  const Category({
    required this.id,
    required this.slug,
    required this.name,
    this.isIncome = false,
  });

  factory Category.fromJson(Map<String, dynamic> json) => Category(
    id: json['id'] as int,
    slug: json['slug'] as String,
    name: json['name'] as String,
    isIncome: json['isIncome'] as bool? ?? false,
  );

  final int id;
  final String slug;
  final String name;
  final bool isIncome;

  @override
  bool operator ==(Object other) => other is Category && other.id == id;

  @override
  int get hashCode => id.hashCode;
}

enum TransactionSource {
  account,
  card;

  static TransactionSource of(String s) =>
      s == 'card' ? TransactionSource.card : TransactionSource.account;
}

class TransactionItem {
  const TransactionItem({
    required this.id,
    required this.source,
    required this.sourceId,
    required this.bankName,
    required this.sourceName,
    required this.occurredAt,
    required this.amount,
    required this.currency,
    required this.isOutflow,
    required this.description,
    this.merchantName,
    this.category,
    this.categorySource,
    this.installmentCount,
  });

  factory TransactionItem.fromJson(Map<String, dynamic> json) =>
      TransactionItem(
        id: json['id'] as String,
        source: TransactionSource.of(json['source'] as String),
        sourceId: json['sourceId'] as String,
        bankName: json['bankName'] as String,
        sourceName: json['sourceName'] as String? ?? '',
        occurredAt: DateTime.parse(json['occurredAt'] as String),
        amount: (json['amount'] as num).toDouble(),
        currency: json['currency'] as String,
        isOutflow: json['direction'] != 'in',
        description: json['description'] as String? ?? '',
        merchantName: json['merchantName'] as String?,
        category: json['category'] == null
            ? null
            : Category.fromJson(json['category'] as Map<String, dynamic>),
        categorySource: json['categorySource'] as String?,
        installmentCount: json['installmentCount'] as int?,
      );

  final String id;
  final TransactionSource source;
  final String sourceId;
  final String bankName;

  /// "Maaş Hesabı", "Bonus Kart •••• 4321"
  final String sourceName;
  final DateTime occurredAt;

  /// Her zaman pozitif; yön [isOutflow].
  final double amount;
  final String currency;
  final bool isOutflow;
  final String description;
  final String? merchantName;
  final Category? category;

  /// rule | ml | user | null
  final String? categorySource;
  final int? installmentCount;

  /// Listede görünen ad: işyeri biliniyorsa o, yoksa ham açıklama.
  String get title =>
      merchantName ?? (description.isEmpty ? 'İşlem' : description);
}

class TransactionPage {
  const TransactionPage({required this.items, this.nextCursor});

  factory TransactionPage.fromJson(Map<String, dynamic> json) =>
      TransactionPage(
        items: (json['items'] as List<dynamic>)
            .map((e) => TransactionItem.fromJson(e as Map<String, dynamic>))
            .toList(),
        nextCursor: json['nextCursor'] as String?,
      );

  final List<TransactionItem> items;

  /// null = son sayfa.
  final String? nextCursor;
}

/// Tarih aralığı kısayolları; [range] gün başı/sonu olarak verir.
enum PeriodPreset {
  all('Tüm zamanlar'),
  thisMonth('Bu ay'),
  lastMonth('Geçen ay'),
  last3Months('Son 3 ay');

  const PeriodPreset(this.label);
  final String label;

  (DateTime from, DateTime to)? range(DateTime today) => switch (this) {
    all => null,
    thisMonth => (
      DateTime(today.year, today.month),
      DateTime(today.year, today.month + 1, 0),
    ),
    lastMonth => (
      DateTime(today.year, today.month - 1),
      DateTime(today.year, today.month, 0),
    ),
    last3Months => (
      DateTime(today.year, today.month - 2),
      DateTime(today.year, today.month + 1, 0),
    ),
  };
}

/// Liste filtresi. Hesap/kart ekranından gelince [sourceId] dolu.
class TransactionFilter {
  const TransactionFilter({
    this.source,
    this.sourceId,
    this.sourceLabel,
    this.period = PeriodPreset.all,
    this.category,
    this.query = '',
  });

  final TransactionSource? source;
  final String? sourceId;

  /// Filtre çipinde görünen ad.
  final String? sourceLabel;
  final PeriodPreset period;
  final Category? category;
  final String query;

  TransactionFilter copyWith({
    PeriodPreset? period,
    Category? category,
    bool clearCategory = false,
    String? query,
    bool clearSource = false,
  }) => TransactionFilter(
    source: clearSource ? null : source,
    sourceId: clearSource ? null : sourceId,
    sourceLabel: clearSource ? null : sourceLabel,
    period: period ?? this.period,
    category: clearCategory ? null : (category ?? this.category),
    query: query ?? this.query,
  );

  bool get isEmpty =>
      sourceId == null &&
      period == PeriodPreset.all &&
      category == null &&
      query.trim().isEmpty;

  Map<String, dynamic> toQuery(DateTime today) {
    String ymd(DateTime d) =>
        '${d.year}-${d.month.toString().padLeft(2, '0')}'
        '-${d.day.toString().padLeft(2, '0')}';
    final r = period.range(today);
    return {
      if (source != null && sourceId != null) 'source': source!.name,
      if (sourceId != null) 'sourceId': sourceId,
      if (r != null) 'from': ymd(r.$1),
      if (r != null) 'to': ymd(r.$2),
      if (category != null) 'categoryId': category!.id,
      if (query.trim().isNotEmpty) 'q': query.trim(),
    };
  }
}
