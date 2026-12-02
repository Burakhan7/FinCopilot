import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:fincopilot/core/api/api_exception.dart';
import 'package:fincopilot/core/storage/secure_storage.dart';
import 'package:fincopilot/core/theme/app_colors.dart';
import 'package:fincopilot/features/auth/application/auth_flow.dart';
import 'package:fincopilot/features/auth/domain/auth_input.dart';
import 'package:fincopilot/features/auth/presentation/screens/pin_screen.dart';

/// Telefon girişi. Backend numaranın kayıtlı olup olmadığını söylemediği için
/// kullanıcı "Giriş yap" ya da "Hesap oluştur" seçer.
class LoginScreen extends ConsumerStatefulWidget {
  const LoginScreen({super.key});

  @override
  ConsumerState<LoginScreen> createState() => _LoginScreenState();
}

class _LoginScreenState extends ConsumerState<LoginScreen> {
  final _phoneController = TextEditingController();
  final _formKey = GlobalKey<FormState>();
  bool _isLoading = false;

  @override
  void initState() {
    super.initState();
    _prefillPhone();
  }

  Future<void> _prefillPhone() async {
    final phone = await ref.read(secureStorageProvider).getPhone();
    if (phone != null && mounted && _phoneController.text.isEmpty) {
      _phoneController.text = phone.substring(3); // +90'sız
    }
  }

  @override
  void dispose() {
    _phoneController.dispose();
    super.dispose();
  }

  String? _validatePhone(String? value) {
    if (value == null || value.trim().isEmpty) return 'Telefon numarası gerekli.';
    if (AuthInput.normalizePhone(value) == null) {
      return 'Geçerli bir cep numarası gir (5XX XXX XX XX).';
    }
    return null;
  }

  String? _validPhoneOrNull() {
    if (!_formKey.currentState!.validate()) return null;
    return AuthInput.normalizePhone(_phoneController.text);
  }

  void _login() {
    final phone = _validPhoneOrNull();
    if (phone == null) return;
    ref.read(authFlowProvider.notifier).startLogin(phone);
    context.goNamed('pin', extra: PinMode.login);
  }

  Future<void> _register() async {
    final phone = _validPhoneOrNull();
    if (phone == null) return;

    setState(() => _isLoading = true);
    try {
      await ref.read(authFlowProvider.notifier).startRegister(phone);
      if (mounted) context.goNamed('otp');
    } catch (e) {
      if (mounted) {
        ScaffoldMessenger.of(context)
            .showSnackBar(SnackBar(content: Text(userMessageOf(e))));
      }
    } finally {
      if (mounted) setState(() => _isLoading = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);

    return Scaffold(
      body: SafeArea(
        child: Padding(
          padding: const EdgeInsets.all(24),
          child: Form(
            key: _formKey,
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                const SizedBox(height: 48),
                Text(
                  'Merhaba!',
                  style: theme.textTheme.headlineMedium?.copyWith(
                    fontWeight: FontWeight.bold,
                  ),
                ),
                const SizedBox(height: 8),
                Text(
                  'Telefon numaranı girerek başla.',
                  style: theme.textTheme.bodyLarge?.copyWith(
                    color: AppColors.textSecondaryLight,
                  ),
                ),
                const SizedBox(height: 40),
                TextFormField(
                  key: const Key('phoneField'),
                  controller: _phoneController,
                  keyboardType: TextInputType.phone,
                  enabled: !_isLoading,
                  inputFormatters: [
                    FilteringTextInputFormatter.allow(RegExp(r'[\d\s\-\+\(\)]')),
                    LengthLimitingTextInputFormatter(17),
                  ],
                  validator: _validatePhone,
                  decoration: const InputDecoration(
                    labelText: 'Telefon Numarası',
                    hintText: '5XX XXX XX XX',
                    prefixIcon: Icon(Icons.phone_outlined),
                    prefixText: '+90 ',
                  ),
                ),
                const SizedBox(height: 24),
                ElevatedButton(
                  onPressed: _isLoading ? null : _login,
                  child: const Text('Giriş Yap'),
                ),
                const SizedBox(height: 12),
                OutlinedButton(
                  onPressed: _isLoading ? null : _register,
                  child: _isLoading
                      ? const SizedBox(
                          height: 20,
                          width: 20,
                          child: CircularProgressIndicator(strokeWidth: 2),
                        )
                      : const Text('Hesap Oluştur'),
                ),
                const Spacer(),
                Text(
                  'Devam ederek kullanım koşullarını kabul etmiş olursunuz.',
                  style: theme.textTheme.bodySmall?.copyWith(
                    color: AppColors.textSecondaryLight,
                  ),
                  textAlign: TextAlign.center,
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}
