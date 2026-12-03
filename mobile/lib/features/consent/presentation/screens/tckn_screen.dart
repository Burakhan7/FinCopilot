import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:fincopilot/core/api/api_exception.dart';
import 'package:fincopilot/core/theme/app_colors.dart';
import 'package:fincopilot/features/consent/data/consent_repository.dart';
import 'package:fincopilot/features/consent/domain/tckn.dart';

/// İlk banka bağlamadan önce bir kez: `PUT /me/tckn`. Kaydedilince `true` ile döner.
class TcknScreen extends ConsumerStatefulWidget {
  const TcknScreen({super.key});

  @override
  ConsumerState<TcknScreen> createState() => _TcknScreenState();
}

class _TcknScreenState extends ConsumerState<TcknScreen> {
  final _formKey = GlobalKey<FormState>();
  final _controller = TextEditingController();
  bool _isLoading = false;
  String? _serverError;

  @override
  void dispose() {
    _controller.dispose();
    super.dispose();
  }

  Future<void> _save() async {
    setState(() => _serverError = null);
    if (!_formKey.currentState!.validate()) return;

    setState(() => _isLoading = true);
    try {
      await ref.read(consentRepositoryProvider).setTckn(_controller.text);
      if (mounted) context.pop(true);
    } on ApiException catch (e) {
      if (e.code == 'tckn_already_set') {
        if (mounted) context.pop(true); // zaten kayıtlı: devam edilebilir
        return;
      }
      setState(() => _serverError = e.message);
    } catch (e) {
      setState(() => _serverError = userMessageOf(e));
    } finally {
      if (mounted) setState(() => _isLoading = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);

    return Scaffold(
      appBar: AppBar(title: const Text('Kimlik Bilgisi')),
      body: SafeArea(
        child: Padding(
          padding: const EdgeInsets.all(24),
          child: Form(
            key: _formKey,
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                Text(
                  'T.C. kimlik numaran',
                  style: theme.textTheme.headlineSmall?.copyWith(
                    fontWeight: FontWeight.bold,
                  ),
                ),
                const SizedBox(height: 8),
                Text(
                  'Bankalar hesap bilgisi paylaşımında seni kimlik numaranla '
                  'tanır. Bir kez sorulur, şifreli saklanır ve sonradan '
                  'değiştirilemez.',
                  style: theme.textTheme.bodyMedium?.copyWith(
                    color: AppColors.textSecondaryLight,
                  ),
                ),
                const SizedBox(height: 32),
                TextFormField(
                  key: const Key('tcknField'),
                  controller: _controller,
                  keyboardType: TextInputType.number,
                  autofocus: true,
                  enabled: !_isLoading,
                  inputFormatters: [
                    FilteringTextInputFormatter.digitsOnly,
                    LengthLimitingTextInputFormatter(11),
                  ],
                  validator: (v) => Tckn.isValid(v ?? '')
                      ? null
                      : 'Geçerli bir T.C. kimlik numarası gir.',
                  onFieldSubmitted: (_) => _save(),
                  decoration: InputDecoration(
                    labelText: 'T.C. Kimlik No',
                    prefixIcon: const Icon(Icons.badge_outlined),
                    errorText: _serverError,
                  ),
                ),
                const SizedBox(height: 24),
                ElevatedButton(
                  onPressed: _isLoading ? null : _save,
                  child: _isLoading
                      ? const SizedBox(
                          height: 20,
                          width: 20,
                          child: CircularProgressIndicator(strokeWidth: 2),
                        )
                      : const Text('Kaydet ve Devam Et'),
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}
