import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

/// "1.250,50" gibi Türkçe yazılmış tutarı sayıya çevirir; geçersizse null.
double? parseAmount(String input) {
  final s = input
      .trim()
      .replaceAll('.', '')
      .replaceAll(' ', '')
      .replaceAll(',', '.');
  if (s.isEmpty) return null;
  final v = double.tryParse(s);
  return v == null || v <= 0 ? null : v;
}

/// TL tutar alanı (rakam, nokta, virgül).
class AmountField extends StatelessWidget {
  const AmountField({
    super.key,
    required this.controller,
    this.label = 'Tutar',
    this.onSubmitted,
    this.enabled = true,
  });

  final TextEditingController controller;
  final String label;
  final ValueChanged<String>? onSubmitted;
  final bool enabled;

  @override
  Widget build(BuildContext context) => TextFormField(
    controller: controller,
    enabled: enabled,
    keyboardType: const TextInputType.numberWithOptions(decimal: true),
    inputFormatters: [FilteringTextInputFormatter.allow(RegExp(r'[\d.,]'))],
    validator: (v) =>
        parseAmount(v ?? '') == null ? 'Geçerli bir tutar gir.' : null,
    onFieldSubmitted: onSubmitted,
    decoration: InputDecoration(
      labelText: label,
      suffixText: '₺',
      prefixIcon: const Icon(Icons.payments_outlined),
    ),
  );
}
