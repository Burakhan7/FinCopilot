import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:pin_code_fields/pin_code_fields.dart';
import 'package:fincopilot/core/api/api_exception.dart';
import 'package:fincopilot/core/constants/app_constants.dart';
import 'package:fincopilot/core/theme/app_colors.dart';
import 'package:fincopilot/features/auth/data/auth_repository.dart';

/// PIN ekranının amacı. PIN cihazda saklanmaz; her mod backend'de doğrulanır.
enum PinMode {
  /// Yeni kullanıcı: PIN iki kez girilir, kayıt olunur (SMS bileti ile).
  create,

  /// Kayıtlı kullanıcı, yeni cihaz / oturumu kapanmış cihaz: PIN ile giriş (SMS bileti ile).
  login,

  /// Cihazda oturum var, uygulama kilitli: PIN ile açılır (/auth/unlock).
  unlock,

  /// PIN'imi unuttum: yeni PIN iki kez girilir (SMS bileti ile), diğer oturumlar kapanır.
  reset;

  static PinMode parse(String? v) =>
      values.firstWhere((m) => m.name == v, orElse: () => PinMode.unlock);

  bool get needsConfirmation => this == create || this == reset;
  bool get canForget => this == login || this == unlock;
}

class PinScreen extends ConsumerStatefulWidget {
  const PinScreen({super.key, required this.mode, this.from});

  final PinMode mode;

  /// Kilit açılınca dönülecek ekran (kilit, korumalı bir ekrana girerken araya girdiyse).
  final String? from;

  @override
  ConsumerState<PinScreen> createState() => _PinScreenState();
}

class _PinScreenState extends ConsumerState<PinScreen> {
  final _pinController = TextEditingController();
  String? _firstPin;
  String? _errorText;
  bool _busy = false;

  bool get _isConfirmStep => _firstPin != null;

  @override
  void dispose() {
    _pinController.dispose();
    super.dispose();
  }

  void _fail(String message, {bool restart = false}) {
    setState(() {
      _errorText = message;
      if (restart) _firstPin = null;
    });
    _pinController.clear();
    HapticFeedback.heavyImpact();
  }

  Future<void> _onCompleted(String pin) async {
    if (_busy) return;
    final mode = widget.mode;

    if (mode.needsConfirmation) {
      if (!_isConfirmStep) {
        if (isWeakPin(pin)) {
          _fail('Bu PIN çok kolay tahmin edilir (aynı ya da ardışık rakamlar).');
          return;
        }
        setState(() {
          _firstPin = pin;
          _errorText = null;
        });
        _pinController.clear();
        return;
      }
      if (pin != _firstPin) {
        _fail('PIN eşleşmedi. Tekrar dene.', restart: true);
        return;
      }
    }

    setState(() => _busy = true);
    final auth = ref.read(authRepositoryProvider);
    try {
      await switch (mode) {
        PinMode.create => auth.register(pin),
        PinMode.login => auth.login(pin),
        PinMode.unlock => auth.unlock(pin),
        PinMode.reset => auth.resetPin(pin),
      };
    } on ApiException catch (e) {
      if (!mounted) return;
      setState(() => _busy = false);
      _onError(e);
      return;
    }
    if (mounted) context.go(_target);
  }

  String get _target {
    final from = widget.from;
    // Sadece uygulama içi yollar.
    return from != null && from.startsWith('/') && !from.startsWith('//')
        ? from
        : '/home';
  }

  void _onError(ApiException e) {
    switch (e.code) {
      // SMS bileti yok / süresi doldu: SMS adımından yeniden.
      case 'verification_invalid' || 'flow_incomplete' || 'otp_invalid':
        _snack(e.message);
        context.goNamed('login');
      // Oturum backend'de bitmiş (başka cihazdan PIN sıfırlama, token iptali): yeniden giriş.
      case 'invalid_refresh_token':
        _snack('Oturumun kapandı. Tekrar giriş yap.');
        context.goNamed('login');
      default:
        _fail(e.message, restart: true);
    }
  }

  Future<void> _forgotPin() async {
    final auth = ref.read(authRepositoryProvider);
    final phone = await auth.savedPhone();
    if (!mounted) return;
    if (phone == null) {
      context.goNamed('login');
      return;
    }
    setState(() => _busy = true);
    try {
      await auth.requestOtp(phone, purpose: OtpPurpose.resetPin);
      if (mounted) context.goNamed('otp', extra: phone);
    } on ApiException catch (e) {
      _snack(e.message);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _otherAccount() async {
    await ref.read(authRepositoryProvider).signOutLocally();
    if (mounted) context.goNamed('login');
  }

  void _snack(String message) => ScaffoldMessenger.of(
    context,
  ).showSnackBar(SnackBar(content: Text(message)));

  (String, String) get _texts => switch (widget.mode) {
    PinMode.create when _isConfirmStep => (
      'PIN Onayla',
      'Aynı PIN\'i tekrar gir.',
    ),
    PinMode.create => (
      'PIN Oluştur',
      '${AppConstants.pinLength} haneli bir PIN belirle.',
    ),
    PinMode.reset when _isConfirmStep => (
      'Yeni PIN\'i Onayla',
      'Aynı PIN\'i tekrar gir.',
    ),
    PinMode.reset => (
      'Yeni PIN Belirle',
      'Diğer cihazlardaki oturumların kapanacak.',
    ),
    PinMode.login => ('PIN\'ini Gir', 'Hesabına giriş için PIN\'ini gir.'),
    PinMode.unlock => ('Hoş Geldin', 'Devam etmek için PIN\'ini gir.'),
  };

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final (title, subtitle) = _texts;

    return Scaffold(
      body: SafeArea(
        child: SingleChildScrollView(
          padding: const EdgeInsets.all(24),
          child: Column(
            children: [
              const SizedBox(height: 80),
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
                textAlign: TextAlign.center,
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
                  autoDisposeControllers: false, // controller'ı ekran dispose ediyor
                  length: AppConstants.pinLength,
                  keyboardType: TextInputType.number,
                  obscureText: true,
                  obscuringCharacter: '●',
                  animationType: AnimationType.scale,
                  enabled: !_busy,
                  pinTheme: PinTheme(
                    shape: PinCodeFieldShape.circle,
                    fieldHeight: 20,
                    fieldWidth: 20,
                    activeFillColor: theme.colorScheme.primary,
                    inactiveFillColor: Colors.grey.shade300,
                    selectedFillColor: theme.colorScheme.primary.withValues(
                      alpha: 0.5,
                    ),
                    activeColor: Colors.transparent,
                    inactiveColor: Colors.transparent,
                    selectedColor: Colors.transparent,
                  ),
                  enableActiveFill: true,
                  onCompleted: _onCompleted,
                  // Hata, kullanıcı yeniden yazmaya başlayınca kalkar (alanı temizlemek kaldırmaz).
                  onChanged: (v) {
                    if (v.isNotEmpty && _errorText != null) {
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
              if (_busy) ...[
                const SizedBox(height: 24),
                const CircularProgressIndicator(),
              ],
              const SizedBox(height: 24),
              if (widget.mode.canForget)
                TextButton(
                  onPressed: _busy ? null : _forgotPin,
                  child: const Text('PIN\'imi unuttum'),
                ),
              if (widget.mode == PinMode.unlock)
                TextButton(
                  onPressed: _busy ? null : _otherAccount,
                  child: const Text('Başka numarayla giriş yap'),
                ),
              // TODO(2.2): Android/iOS ile biyometrik kilit açma (kararı alındı).
            ],
          ),
        ),
      ),
    );
  }
}
