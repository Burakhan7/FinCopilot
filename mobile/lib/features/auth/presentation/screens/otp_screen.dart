import 'dart:async';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:pin_code_fields/pin_code_fields.dart';
import 'package:fincopilot/core/api/api_exception.dart';
import 'package:fincopilot/core/constants/app_constants.dart';
import 'package:fincopilot/core/theme/app_colors.dart';
import 'package:fincopilot/features/auth/application/auth_flow.dart';
import 'package:fincopilot/features/auth/domain/auth_input.dart';
import 'package:fincopilot/features/auth/presentation/enter_app.dart';

/// SMS kodu. Kayıtta kod saklanıp ad ekranına geçilir (backend kodu
/// `register` sırasında doğrular); yeni cihaz doğrulamasında doğrudan `login`.
class OtpScreen extends ConsumerStatefulWidget {
  const OtpScreen({super.key});

  @override
  ConsumerState<OtpScreen> createState() => _OtpScreenState();
}

class _OtpScreenState extends ConsumerState<OtpScreen> {
  final _otpController = TextEditingController();
  bool _isLoading = false;
  String? _errorText;
  int _remainingSeconds = AppConstants.otpResendSeconds;
  Timer? _timer;

  @override
  void initState() {
    super.initState();
    _startTimer();
  }

  void _startTimer() {
    _remainingSeconds = AppConstants.otpResendSeconds;
    _timer?.cancel();
    _timer = Timer.periodic(const Duration(seconds: 1), (timer) {
      if (_remainingSeconds > 0) {
        setState(() => _remainingSeconds--);
      } else {
        timer.cancel();
      }
    });
  }

  @override
  void dispose() {
    _timer?.cancel();
    _otpController.dispose();
    super.dispose();
  }

  String get _formattedTime {
    final m = _remainingSeconds ~/ 60;
    final s = _remainingSeconds % 60;
    return '${m.toString().padLeft(2, '0')}:${s.toString().padLeft(2, '0')}';
  }

  Future<void> _onCompleted(String code) async {
    if (code.length != AppConstants.otpLength || _isLoading) return;
    final flow = ref.read(authFlowProvider.notifier);

    if (ref.read(authFlowProvider).mode == AuthFlowMode.register) {
      flow.setCode(code);
      context.goNamed('registerName');
      return;
    }

    setState(() {
      _isLoading = true;
      _errorText = null;
    });
    try {
      await flow.verifyDevice(code);
      if (mounted) await enterApp(context, ref);
    } catch (e) {
      if (mounted) {
        setState(() => _errorText = userMessageOf(e));
        _otpController.clear();
      }
    } finally {
      if (mounted) setState(() => _isLoading = false);
    }
  }

  Future<void> _resendOtp() async {
    try {
      await ref.read(authFlowProvider.notifier).resendOtp();
      _startTimer();
      _otpController.clear();
      if (mounted) {
        setState(() => _errorText = null);
        ScaffoldMessenger.of(context).showSnackBar(
          const SnackBar(content: Text('Yeni kod gönderildi.')),
        );
      }
    } catch (e) {
      if (mounted) {
        ScaffoldMessenger.of(context)
            .showSnackBar(SnackBar(content: Text(userMessageOf(e))));
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final phone = ref.watch(authFlowProvider.select((s) => s.phone));

    return Scaffold(
      appBar: AppBar(
        leading: BackButton(onPressed: () => context.goNamed('login')),
      ),
      body: SafeArea(
        child: Padding(
          padding: const EdgeInsets.all(24),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(
                'Doğrulama Kodu',
                style: theme.textTheme.headlineSmall?.copyWith(
                  fontWeight: FontWeight.bold,
                ),
              ),
              const SizedBox(height: 8),
              Text(
                '${phone == null ? 'Telefonuna' : '${AuthInput.formatPhone(phone)} numarasına'} '
                'gönderilen ${AppConstants.otpLength} haneli kodu gir.',
                style: theme.textTheme.bodyLarge?.copyWith(
                  color: AppColors.textSecondaryLight,
                ),
              ),
              const SizedBox(height: 32),
              PinCodeTextField(
                appContext: context,
                controller: _otpController,
                autoDisposeControllers: false, // dispose() bizde
                length: AppConstants.otpLength,
                keyboardType: TextInputType.number,
                animationType: AnimationType.fade,
                enabled: !_isLoading,
                pinTheme: PinTheme(
                  shape: PinCodeFieldShape.box,
                  borderRadius: BorderRadius.circular(12),
                  fieldHeight: 56,
                  fieldWidth: 48,
                  activeFillColor: theme.colorScheme.surface,
                  inactiveFillColor: theme.colorScheme.surface,
                  selectedFillColor: theme.colorScheme.surface,
                  activeColor: theme.colorScheme.primary,
                  inactiveColor: Colors.grey.shade300,
                  selectedColor: theme.colorScheme.primary,
                ),
                enableActiveFill: true,
                onCompleted: _onCompleted,
                onChanged: (value) {
                  // clear() da onChanged('') tetikler; mesajı silme.
                  if (value.isNotEmpty && _errorText != null) {
                    setState(() => _errorText = null);
                  }
                },
              ),
              if (_errorText != null) ...[
                Text(
                  _errorText!,
                  style: theme.textTheme.bodyMedium?.copyWith(
                    color: AppColors.error,
                  ),
                ),
                const SizedBox(height: 8),
              ],
              const SizedBox(height: 8),
              Center(
                child: _remainingSeconds > 0
                    ? Text(
                        'Tekrar gönder ($_formattedTime)',
                        style: theme.textTheme.bodyMedium?.copyWith(
                          color: AppColors.textSecondaryLight,
                        ),
                      )
                    : TextButton(
                        onPressed: _resendOtp,
                        child: const Text('Tekrar Gönder'),
                      ),
              ),
              if (_isLoading) ...[
                const SizedBox(height: 24),
                const Center(child: CircularProgressIndicator()),
              ],
            ],
          ),
        ),
      ),
    );
  }
}
