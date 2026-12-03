import 'package:intl/intl.dart';

/// Gösterim biçimleri. Tarih biçimleri elle: `intl` tarih yerel verisi
/// (initializeDateFormatting) yüklenmeden 'tr' kullanılamıyor.
abstract final class Fmt {
  static final _number = NumberFormat('#,##0.00', 'tr_TR');

  static const _symbols = {
    'TRY': '₺',
    'TL': '₺',
    'USD': '\$',
    'EUR': '€',
    'GBP': '£',
  };

  /// 1234.5, TRY → "1.234,50 ₺" · negatif: "-1.234,50 ₺"
  static String money(double amount, String currency) {
    final symbol = _symbols[currency.toUpperCase()] ?? currency;
    return '${_number.format(amount)} $symbol';
  }

  static String _two(int n) => n.toString().padLeft(2, '0');

  /// 15.12.2026
  static String date(DateTime d) => '${_two(d.day)}.${_two(d.month)}.${d.year}';

  /// 15.12 14:05 (yerel saat)
  static String dateTimeShort(DateTime d) {
    final t = d.toLocal();
    return '${_two(t.day)}.${_two(t.month)} ${_two(t.hour)}:${_two(t.minute)}';
  }

  /// [due] gününe kaç gün kaldı ([today] gün başı alınır). Geçmişse negatif.
  static int daysUntil(DateTime due, {DateTime? today}) {
    final now = today ?? DateTime.now();
    final a = DateTime.utc(now.year, now.month, now.day);
    final b = DateTime.utc(due.year, due.month, due.day);
    return b.difference(a).inDays;
  }
}
