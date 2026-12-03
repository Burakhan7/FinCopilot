import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fincopilot/core/api/api_call.dart';
import 'package:fincopilot/core/api/api_client.dart';
import 'package:fincopilot/core/api/api_exception.dart';
import 'package:fincopilot/core/constants/api_constants.dart';
import 'package:fincopilot/core/format/formatters.dart';
import 'package:fincopilot/core/theme/app_colors.dart';
import 'package:fincopilot/core/widgets/amount_field.dart';
import 'package:fincopilot/core/widgets/async_section.dart';
import 'package:fincopilot/features/transactions/data/transaction_repository.dart';

// #9 `simulate_new_expense` — TASLAK sözleşme (docs/durum-ve-plan.md §12).
// Form tabanlı; tüm hesap backend'de (`forecast_cashflow` üzerinden).

enum ExpenseFrequency {
  once('once', 'Tek sefer'),
  monthly('monthly', 'Her ay'),
  installment('installment', 'Taksitli');

  const ExpenseFrequency(this.code, this.label);
  final String code;
  final String label;
}

class SimulationResult {
  const SimulationResult({
    required this.currency,
    required this.monthlyImpact,
    required this.currentDailyLimit,
    required this.newDailyLimit,
    required this.goesNegative,
    required this.riskyMonths,
    this.negativeDate,
  });

  factory SimulationResult.fromJson(Map<String, dynamic> j) {
    double n(String k) => (j[k] as num).toDouble();
    final neg = j['negativeDate'] as String?;
    return SimulationResult(
      currency: j['currency'] as String,
      monthlyImpact: n('monthlyImpact'),
      currentDailyLimit: n('currentDailyLimit'),
      newDailyLimit: n('newDailyLimit'),
      goesNegative: j['goesNegative'] as bool,
      negativeDate: neg == null ? null : DateTime.parse(neg),
      riskyMonths: (j['riskyMonths'] as List<dynamic>? ?? [])
          .map((m) => DateTime.parse('$m-01'))
          .toList(),
    );
  }

  final String currency;
  final double monthlyImpact;
  final double currentDailyLimit;
  final double newDailyLimit;
  final bool goesNegative;
  final DateTime? negativeDate;
  final List<DateTime> riskyMonths;
}

Future<SimulationResult> simulateExpense(
  ApiClient api, {
  required double amount,
  required ExpenseFrequency frequency,
  required DateTime startDate,
  int? installments,
}) => apiCall(() async {
  String ymd(DateTime d) =>
      '${d.year}-${d.month.toString().padLeft(2, '0')}'
      '-${d.day.toString().padLeft(2, '0')}';
  final res = await api.post<Map<String, dynamic>>(
    ApiConstants.expenseSimulation,
    data: {
      'amount': amount,
      'frequency': frequency.code,
      if (frequency == ExpenseFrequency.installment)
        'installments': installments,
      'startDate': ymd(startDate),
    },
  );
  return SimulationResult.fromJson(res.data!);
});

const _months = [
  'Ocak', 'Şubat', 'Mart', 'Nisan', 'Mayıs', 'Haziran', //
  'Temmuz', 'Ağustos', 'Eylül', 'Ekim', 'Kasım', 'Aralık',
];

/// "Bunu alırsam ne olur?" formu.
class ExpenseSimulationScreen extends ConsumerStatefulWidget {
  const ExpenseSimulationScreen({super.key, this.today});

  /// Test için; null = bugün.
  final DateTime? today;

  @override
  ConsumerState<ExpenseSimulationScreen> createState() =>
      _ExpenseSimulationScreenState();
}

class _ExpenseSimulationScreenState
    extends ConsumerState<ExpenseSimulationScreen> {
  final _formKey = GlobalKey<FormState>();
  final _amount = TextEditingController();
  ExpenseFrequency _frequency = ExpenseFrequency.once;
  int _installments = 6;
  late DateTime _start = widget.today ?? DateTime.now();
  bool _loading = false;
  SimulationResult? _result;
  Object? _error;

  @override
  void dispose() {
    _amount.dispose();
    super.dispose();
  }

  Future<void> _pickDate() async {
    final today = widget.today ?? DateTime.now();
    final picked = await showDatePicker(
      context: context,
      initialDate: _start,
      firstDate: DateTime(today.year, today.month, today.day),
      lastDate: today.add(const Duration(days: 365)),
    );
    if (picked != null) setState(() => _start = picked);
  }

  Future<void> _simulate() async {
    if (!_formKey.currentState!.validate()) return;
    FocusScope.of(context).unfocus();
    setState(() {
      _loading = true;
      _error = null;
    });
    try {
      final r = await simulateExpense(
        ref.read(apiClientProvider),
        amount: parseAmount(_amount.text)!,
        frequency: _frequency,
        startDate: _start,
        installments: _installments,
      );
      setState(() => _result = r);
    } catch (e) {
      setState(() {
        _error = e;
        _result = null;
      });
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Scaffold(
      appBar: AppBar(title: const Text('Masraf Simülasyonu')),
      body: ListView(
        padding: const EdgeInsets.all(16),
        children: [
          Text(
            'Yeni bir harcamanın günlük limitine ve önümüzdeki aylara '
            'etkisini gör.',
            style: theme.textTheme.bodyMedium?.copyWith(
              color: AppColors.textSecondaryLight,
            ),
          ),
          const SizedBox(height: 16),
          Form(
            key: _formKey,
            child: AmountField(
              key: const Key('simAmount'),
              controller: _amount,
              enabled: !_loading,
              label: _frequency == ExpenseFrequency.installment
                  ? 'Toplam tutar'
                  : _frequency == ExpenseFrequency.monthly
                  ? 'Aylık tutar'
                  : 'Tutar',
            ),
          ),
          const SizedBox(height: 12),
          SegmentedButton<ExpenseFrequency>(
            segments: [
              for (final f in ExpenseFrequency.values)
                ButtonSegment(value: f, label: Text(f.label)),
            ],
            selected: {_frequency},
            onSelectionChanged: _loading
                ? null
                : (s) => setState(() => _frequency = s.first),
          ),
          if (_frequency == ExpenseFrequency.installment) ...[
            const SizedBox(height: 12),
            DropdownButtonFormField<int>(
              key: const Key('simInstallments'),
              initialValue: _installments,
              decoration: const InputDecoration(labelText: 'Taksit sayısı'),
              items: [
                for (final n in const [2, 3, 4, 6, 9, 12, 18, 24])
                  DropdownMenuItem(value: n, child: Text('$n taksit')),
              ],
              onChanged: (v) => setState(() => _installments = v ?? 6),
            ),
          ],
          const SizedBox(height: 4),
          ListTile(
            contentPadding: EdgeInsets.zero,
            leading: const Icon(Icons.event),
            title: const Text('Başlangıç'),
            trailing: Text(Fmt.date(_start)),
            onTap: _loading ? null : _pickDate,
          ),
          const SizedBox(height: 8),
          ElevatedButton(
            onPressed: _loading ? null : _simulate,
            child: _loading
                ? const SizedBox(
                    height: 20,
                    width: 20,
                    child: CircularProgressIndicator(strokeWidth: 2),
                  )
                : const Text('Hesapla'),
          ),
          const SizedBox(height: 24),
          if (_error != null)
            isNotYetAvailable(_error!)
                ? const SoonNote('Simülasyon yakında.')
                : Text(
                    userMessageOf(_error!),
                    style: const TextStyle(color: AppColors.error),
                  ),
          if (_result case final r?) _ResultCard(r),
        ],
      ),
    );
  }
}

class _ResultCard extends StatelessWidget {
  const _ResultCard(this.r);

  final SimulationResult r;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    String m(double v) => Fmt.money(v, r.currency);
    final color = r.goesNegative
        ? AppColors.error
        : r.riskyMonths.isNotEmpty
        ? AppColors.warning
        : AppColors.success;

    return Card(
      color: color.withValues(alpha: 0.06),
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              'Aylık etkisi ${m(r.monthlyImpact)}',
              key: const Key('simImpact'),
              style: theme.textTheme.titleMedium?.copyWith(
                fontWeight: FontWeight.bold,
              ),
            ),
            const SizedBox(height: 8),
            Text(
              'Günlük limitin ${m(r.currentDailyLimit)} → ${m(r.newDailyLimit)}',
              key: const Key('simLimit'),
            ),
            const SizedBox(height: 8),
            Text(
              r.goesNegative
                  ? 'Dikkat: ${r.negativeDate == null ? 'bakiyen' : '${Fmt.date(r.negativeDate!)} tarihinde bakiyen'} eksiye düşüyor.'
                  : r.riskyMonths.isEmpty
                  ? 'Bütçen bu harcamayı kaldırıyor.'
                  : 'Zorlanacağın aylar: '
                        '${r.riskyMonths.map((d) => '${_months[d.month - 1]} ${d.year}').join(', ')}',
              key: const Key('simVerdict'),
              style: theme.textTheme.bodyMedium?.copyWith(color: color),
            ),
          ],
        ),
      ),
    );
  }
}
