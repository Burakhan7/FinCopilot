import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fincopilot/core/api/api_exception.dart';
import 'package:fincopilot/core/theme/app_colors.dart';
import 'package:fincopilot/features/transactions/data/transaction_repository.dart';

/// Bir uçtan gelen bölüm: yükleniyor / hata + tekrar dene / uç henüz yok
/// ("yakında") / veri. Taslak sözleşmeli tüm ekranlar bunu kullanır.
class AsyncSection<T> extends StatelessWidget {
  const AsyncSection({
    super.key,
    required this.value,
    required this.data,
    required this.soonText,
    required this.onRetry,
    this.loadingHeight = 80,
  });

  final AsyncValue<T> value;
  final Widget Function(T data) data;

  /// Backend ucu yokken gösterilecek metin.
  final String soonText;
  final VoidCallback onRetry;
  final double loadingHeight;

  @override
  Widget build(BuildContext context) => value.when(
    loading: () => SizedBox(
      height: loadingHeight,
      child: const Center(child: CircularProgressIndicator()),
    ),
    error: (e, _) => isNotYetAvailable(e)
        ? SoonNote(soonText)
        : Row(
            children: [
              Expanded(child: Text(userMessageOf(e))),
              TextButton(onPressed: onRetry, child: const Text('Tekrar dene')),
            ],
          ),
    data: data,
  );
}

/// "Yakında" notu.
class SoonNote extends StatelessWidget {
  const SoonNote(this.text, {super.key});

  final String text;

  @override
  Widget build(BuildContext context) => Row(
    children: [
      Icon(Icons.hourglass_empty, color: Colors.grey.shade400),
      const SizedBox(width: 12),
      Expanded(
        child: Text(
          text,
          style: Theme.of(
            context,
          ).textTheme.bodyMedium?.copyWith(color: AppColors.textSecondaryLight),
        ),
      ),
    ],
  );
}
