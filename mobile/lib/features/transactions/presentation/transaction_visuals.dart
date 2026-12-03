import 'package:flutter/material.dart';
import 'package:fincopilot/core/format/formatters.dart';
import 'package:fincopilot/core/theme/app_colors.dart';
import 'package:fincopilot/features/transactions/domain/transaction_models.dart';

/// Seed kategori slug'ları (EnrichmentConfigurations.cs) → ikon.
IconData categoryIcon(Category? c) => switch (c?.slug) {
  'market' => Icons.shopping_cart_outlined,
  'yeme-icme' => Icons.restaurant_outlined,
  'ulasim' => Icons.directions_bus_outlined,
  'fatura' => Icons.receipt_outlined,
  'kira' => Icons.home_outlined,
  'abonelik' => Icons.subscriptions_outlined,
  'saglik' => Icons.local_hospital_outlined,
  'egitim' => Icons.school_outlined,
  'eglence' => Icons.movie_outlined,
  'giyim' => Icons.checkroom_outlined,
  'maas' => Icons.payments_outlined,
  'transfer' => Icons.swap_horiz,
  'banka-masrafi' => Icons.account_balance_outlined,
  null => Icons.help_outline,
  _ => Icons.label_outline,
};

/// Giriş "+1.000,00 ₺", çıkış "-125,40 ₺".
String signedAmount(TransactionItem t) =>
    '${t.isOutflow ? '-' : '+'}${Fmt.money(t.amount, t.currency)}';

/// Çıkış: temanın metin rengi (null), giriş: yeşil.
Color? amountColor(TransactionItem t) => t.isOutflow ? null : AppColors.income;

const _months = [
  'Ocak', 'Şubat', 'Mart', 'Nisan', 'Mayıs', 'Haziran', //
  'Temmuz', 'Ağustos', 'Eylül', 'Ekim', 'Kasım', 'Aralık',
];

/// Gün başlığı: "Bugün", "Dün", "3 Aralık" (bu yıl) / "3 Aralık 2025".
String dayHeader(DateTime day, {DateTime? today}) {
  final d = day.toLocal();
  final days = -Fmt.daysUntil(d, today: today);
  if (days == 0) return 'Bugün';
  if (days == 1) return 'Dün';
  final now = today ?? DateTime.now();
  final base = '${d.day} ${_months[d.month - 1]}';
  return d.year == now.year ? base : '$base ${d.year}';
}
