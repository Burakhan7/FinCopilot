import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:pin_code_fields/pin_code_fields.dart';
import 'package:fincopilot/core/api/api_exception.dart';
import 'package:fincopilot/core/constants/app_constants.dart';
import 'package:fincopilot/core/device/biometric_auth.dart';
import 'package:fincopilot/core/storage/secure_storage.dart';
import 'package:fincopilot/core/theme/app_colors.dart';
import 'package:fincopilot/features/auth/application/app_lock.dart';
import 'package:fincopilot/features/auth/application/auth_flow.dart';
import 'package:fincopilot/features/auth/domain/auth_input.dart';
import 'package:fincopilot/features/auth/presentation/enter_app.dart';

enum PinMode {
  /// Kayıt: PIN iki kez girilir → `/auth/register`.
  create,

  /// Telefonla giriş: PIN → `/auth/login`.
  login,

  /// Uygulama açılışı: biyometri açıksa önce o (login'siz), yoksa / başarısızsa
  /// kayıtlı telefon + PIN → `/auth/login`.
  unlock,
}

/// PIN cihazda saklanmaz; her doğrulama backend'de yapılır.
class PinScreen extends ConsumerStatefulWidget {
  const PinScreen({super.key, required this.mode});

  final PinMode mode;

  @override
  ConsumerState<PinScreen> createState() => _PinScreenState();
}

class _PinScreenState extends ConsumerState<PinScreen> {
  final _pinController = TextEditingController();
  late PinMode _mode = widget.mode;
  String? _firstPin; // create modunda ilk giriş
  String? _errorText;
  bool _isLoading = false;
  bool _biometricReady = false; // kilit ekranında biyometri butonu gösterilsin mi

  @override
  void initState() {
    super.initState();
    if (widget.mode == PinMode.unlock) {
      WidgetsBinding.instance.addPostFrameCallback((_) => _tryBiometricUnlock());
    }
  }

  @override
  void didUpdateWidget(PinScreen oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (oldWidget.mode != widget.mode) _resetTo(widget.mode);
  }

  @override
  void dispose() {
    _pinController.dispose();
    super.dispose();
  }

  void _resetTo(PinMode mode, {String? error}) {
    setState(() {
      _mode = mode;
      _firstPin = null;
      _errorText = error;
    });
    _pinController.clear();
  }

  void _fail(String message) {
    setState(() => _errorText = message);
    _pinController.clear();
    HapticFeedback.heavyImpact();
  }

  Future<void> _onCompleted(String pin) async {
    if (_isLoading) return;
    if (_mode == PinMode.create) {
      await _onCreate(pin);
    } else {
      await _onLogin(pin);
    }
  }

  Future<void> _onCreate(String pin) async {
    if (_firstPin == null) {
      final error = AuthInput.pinError(pin);
      if (error != null) return _fail(error);
      setState(() {
        _firstPin = pin;
        _errorText = null;
      });
      _pinController.clear();
      return;
    }

    if (pin != _firstPin) {
      _firstPin = null;
      return _fail('PIN eşleşmedi. Baştan dene.');
    }

    await _run(() async {
      await ref.read(authFlowProvider.notifier).register(pin);
      if (mounted) await enterApp(context, ref);
    }, onError: (e) {
      final code = e is ApiException ? e.code : null;
      if (code == 'phone_already_registered') {
        // Akış giriş moduna geçti, SMS kodu korunuyor.
        _resetTo(PinMode.login, error: userMessageOf(e));
      } else if (code == 'otp_invalid') {
        _snack(userMessageOf(e));
        context.goNamed('otp');
      } else {
        _firstPin = null;
        _fail(userMessageOf(e));
      }
    });
  }

  Future<void> _onLogin(String pin) async {
    await _run(() async {
      final result = await ref.read(authFlowProvider.notifier).login(pin);
      if (!mounted) return;
      if (result == LoginResult.needsSmsCode) {
        _snack('Bu cihazdan ilk kez giriş yapıyorsun; SMS kodunu gir.');
        context.goNamed('otp');
      } else {
        await enterApp(context, ref);
      }
    }, onError: (e) => _fail(userMessageOf(e)));
  }

  /// Kilit ekranı: biyometri açıksa önce onu dene. Başarılıysa login YAPILMAZ —
  /// cihazdaki oturum (refresh token) sürer, sunucuda yeni oturum açılmaz.
  Future<void> _tryBiometricUnlock() async {
    final storage = ref.read(secureStorageProvider);
    final biometric = ref.read(biometricAuthProvider);
    if (await storage.getBiometricUnlock() != true ||
        !await biometric.isAvailable()) {
      return;
    }
    if (!mounted) return;
    setState(() => _biometricReady = true);
    if (await biometric.authenticate('FinCopilot\'u açmak için doğrula') &&
        mounted) {
      ref.read(appUnlockedProvider.notifier).unlock();
      context.goNamed('home');
    }
  }

  Future<void> _run(
    Future<void> Function() body, {
    required void Function(Object e) onError,
  }) async {
    setState(() {
      _isLoading = true;
      _errorText = null;
    });
    try {
      await body();
    } catch (e) {
      if (mounted) onError(e);
    } finally {
      if (mounted) setState(() => _isLoading = false);
    }
  }

  void _snack(String message) {
    ScaffoldMessenger.of(context)
        .showSnackBar(SnackBar(content: Text(message)));
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final phone = ref.watch(authFlowProvider.select((s) => s.phone));

    final (title, subtitle) = switch (_mode) {
      PinMode.create when _firstPin != null => (
          'PIN Onayla',
          'Aynı PIN\'i tekrar gir.'
        ),
      PinMode.create => (
          'PIN Oluştur',
          '${AppConstants.pinLength} haneli bir PIN belirle.'
        ),
      PinMode.login => (
          'PIN\'ini Gir',
          phone == null ? '' : AuthInput.formatPhone(phone)
        ),
      PinMode.unlock => ('Hoş Geldin', 'Devam etmek için PIN\'ini gir.'),
    };

    return Scaffold(
      appBar: _mode == PinMode.unlock
          ? null
          : AppBar(
              leading: BackButton(onPressed: () => context.goNamed('login')),
            ),
      body: SafeArea(
        child: Padding(
          padding: const EdgeInsets.all(24),
          child: Column(
            children: [
              SizedBox(height: _mode == PinMode.unlock ? 80 : 24),
              Container(
                width: 72,
                height: 72,
                decoration: BoxDecoration(
                  color: theme.colorScheme.primaryContainer,
                  borderRadius: BorderRadius.circular(20),
                ),
                child: Icon(
                  Icons.lock_outlined,
                  size: 36,
                  color: theme.colorScheme.primary,
                ),
              ),
              const SizedBox(height: 32),
              Text(
                title,
                style: theme.textTheme.headlineSmall?.copyWith(
                  fontWeight: FontWeight.bold,
                ),
              ),
              const SizedBox(height: 8),
              Text(
                subtitle,
                style: theme.textTheme.bodyLarge?.copyWith(
                  color: AppColors.textSecondaryLight,
                ),
              ),
              const SizedBox(height: 40),
              SizedBox(
                width: 280,
                child: PinCodeTextField(
                  appContext: context,
                  controller: _pinController,
                  autoDisposeControllers: false, // dispose() bizde
                  length: AppConstants.pinLength,
                  keyboardType: TextInputType.number,
                  obscureText: true,
                  obscuringCharacter: '●',
                  animationType: AnimationType.scale,
                  enabled: !_isLoading,
                  pinTheme: PinTheme(
                    shape: PinCodeFieldShape.circle,
                    fieldHeight: 20,
                    fieldWidth: 20,
                    activeFillColor: theme.colorScheme.primary,
                    inactiveFillColor: Colors.grey.shade300,
                    selectedFillColor:
                        theme.colorScheme.primary.withValues(alpha: 0.5),
                    activeColor: Colors.transparent,
                    inactiveColor: Colors.transparent,
                    selectedColor: Colors.transparent,
                  ),
                  enableActiveFill: true,
                  onCompleted: _onCompleted,
                  onChanged: (value) {
                    // clear() da onChanged('') tetikler; hata mesajı ancak
                    // kullanıcı yeniden yazmaya başlayınca kalkmalı.
                    if (value.isNotEmpty && _errorText != null) {
                      setState(() => _errorText = null);
                    }
                  },
                ),
              ),
              if (_errorText != null) ...[
                const SizedBox(height: 16),
                Text(
                  _errorText!,
                  textAlign: TextAlign.center,
                  style: theme.textTheme.bodyMedium?.copyWith(
                    color: AppColors.error,
                  ),
                ),
              ],
              if (_isLoading) ...[
                const SizedBox(height: 24),
                const CircularProgressIndicator(),
              ],
              if (_mode == PinMode.unlock && _biometricReady && !_isLoading) ...[
                const SizedBox(height: 24),
                IconButton.filledTonal(
                  key: const Key('biometricButton'),
                  iconSize: 32,
                  tooltip: 'Biyometriyle aç',
                  onPressed: _tryBiometricUnlock,
                  icon: const Icon(Icons.fingerprint),
                ),
              ],
              if (_mode == PinMode.unlock) ...[
                const Spacer(),
                TextButton(
                  onPressed: () => context.goNamed('login'),
                  child: const Text('Farklı numarayla giriş yap'),
                ),
              ],
            ],
          ),
        ),
      ),
    );
  }
}
