import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:fincopilot/core/api/api_exception.dart';
import 'package:fincopilot/core/constants/app_constants.dart';
import 'package:fincopilot/core/theme/app_colors.dart';
import 'package:fincopilot/core/utils/tckn.dart';
import 'package:fincopilot/features/auth/data/auth_repository.dart';
import 'package:fincopilot/features/consent/data/consent_repository.dart';

/// Kayıtlı T.C. kimlik numarasını düzeltme (bankada kimlik uyuşmazlığı, iptal kodu 08).
/// Kimlik bilgisi olduğu için SMS kodu + PIN istenir; onaylı banka bağlantısı varken backend reddeder.
class TcknEditScreen extends ConsumerStatefulWidget {
  const TcknEditScreen({super.key});

  @override
  ConsumerState<TcknEditScreen> createState() => _TcknEditScreenState();
}

class _TcknEditScreenState extends ConsumerState<TcknEditScreen> {
  final _formKey = GlobalKey<FormState>();
  final _tckn = TextEditingController();
  final _code = TextEditingController();
  final _pin = TextEditingController();

  bool _codeSent = false;
  bool _busy = false;
  String? _error;

  /// Kod doğrulanınca alınan bilet; yanlış PIN'de harcanmaz, tekrar kullanılır.
  String? _ticket;

  @override
  void dispose() {
    _tckn.dispose();
    _code.dispose();
    _pin.dispose();
    super.dispose();
  }

  Future<void> _sendCode() async {
    if (!_formKey.currentState!.validate()) return;
    await _run(() async {
      final auth = ref.read(authRepositoryProvider);
      final phone = await auth.savedPhone();
      if (phone == null) {
        throw const ApiException(
          message: 'Telefon numaran bulunamadı. Çıkış yapıp tekrar gir.',
          code: 'flow_incomplete',
        );
      }
      await auth.requestOtp(phone, purpose: OtpPurpose.changeTckn);
      _ticket = null;
      _code.clear();
      setState(() => _codeSent = true);
    });
  }

  Future<void> _save() async {
    if (!_formKey.currentState!.validate()) return;
    await _run(() async {
      _ticket ??= await ref
          .read(authRepositoryProvider)
          .verifyOtpForTicket(_code.text);
      await ref
          .read(consentRepositoryProvider)
          .changeTckn(_tckn.text, pin: _pin.text, verificationToken: _ticket!);
      ref.invalidate(meProvider);
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text(
            'Kimlik numaran güncellendi. Bankayı yeniden bağlayabilirsin.',
          ),
        ),
      );
      context.goNamed('connectBank');
    });
  }

  Future<void> _run(Future<void> Function() action) async {
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      await action();
    } on ApiException catch (e) {
      if (!mounted) return;
      setState(() => _error = e.message);
      switch (e.code) {
        case 'invalid_pin' || 'account_locked':
          _pin.clear();
        case 'otp_invalid':
          _code.clear();
        // Bilet süresi doldu / kullanıldı: yeni kod gerekir.
        case 'verification_invalid':
          _ticket = null;
          _code.clear();
          setState(() => _codeSent = false);
      }
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final current = ref.watch(meProvider).value?.tcknMasked;

    return Scaffold(
      appBar: AppBar(
        title: const Text('Kimlik Numarası'),
        leading: BackButton(onPressed: () => context.goNamed('connectBank')),
      ),
      body: SafeArea(
        child: SingleChildScrollView(
          padding: const EdgeInsets.all(24),
          child: Form(
            key: _formKey,
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                if (current != null)
                  Text(
                    'Kayıtlı numara: $current',
                    style: theme.textTheme.titleSmall,
                  ),
                const SizedBox(height: 8),
                Text(
                  'Banka bağlantıları bu numarayla açılır. Bağlı bir bankan varken değiştirilemez; '
                  'onay bekleyen bağlantıların iptal edilir.',
                  style: theme.textTheme.bodyMedium?.copyWith(
                    color: AppColors.textSecondaryLight,
                  ),
                ),
                const SizedBox(height: 24),
                TextFormField(
                  controller: _tckn,
                  enabled: !_codeSent && !_busy,
                  keyboardType: TextInputType.number,
                  maxLength: 11,
                  inputFormatters: [FilteringTextInputFormatter.digitsOnly],
                  decoration: const InputDecoration(
                    labelText: 'Yeni T.C. kimlik numarası',
                  ),
                  validator: (v) => isValidTckn(v ?? '')
                      ? null
                      : 'Geçerli bir T.C. kimlik numarası gir.',
                ),
                if (!_codeSent) ...[
                  const SizedBox(height: 16),
                  ElevatedButton(
                    onPressed: _busy ? null : _sendCode,
                    child: const Text('SMS kodu gönder'),
                  ),
                ] else ...[
                  const SizedBox(height: 8),
                  TextFormField(
                    controller: _code,
                    enabled: !_busy && _ticket == null,
                    keyboardType: TextInputType.number,
                    maxLength: AppConstants.otpLength,
                    inputFormatters: [FilteringTextInputFormatter.digitsOnly],
                    decoration: const InputDecoration(labelText: 'SMS kodu'),
                    validator: (v) =>
                        _ticket != null ||
                            (v?.length ?? 0) == AppConstants.otpLength
                        ? null
                        : 'Telefonuna gelen ${AppConstants.otpLength} haneli kodu gir.',
                  ),
                  const SizedBox(height: 8),
                  TextFormField(
                    controller: _pin,
                    enabled: !_busy,
                    obscureText: true,
                    keyboardType: TextInputType.number,
                    maxLength: AppConstants.pinLength,
                    inputFormatters: [FilteringTextInputFormatter.digitsOnly],
                    decoration: const InputDecoration(labelText: 'PIN'),
                    validator: (v) => (v?.length ?? 0) == AppConstants.pinLength
                        ? null
                        : 'PIN\'ini gir.',
                  ),
                  const SizedBox(height: 16),
                  ElevatedButton(
                    onPressed: _busy ? null : _save,
                    child: const Text('Kaydet'),
                  ),
                  TextButton(
                    onPressed: _busy
                        ? null
                        : () => setState(() {
                            _codeSent = false;
                            _ticket = null;
                          }),
                    child: const Text('Numarayı değiştir / yeni kod iste'),
                  ),
                ],
                if (_busy) ...[
                  const SizedBox(height: 16),
                  const Center(child: CircularProgressIndicator()),
                ],
                if (_error != null) ...[
                  const SizedBox(height: 16),
                  Text(
                    _error!,
                    textAlign: TextAlign.center,
                    style: theme.textTheme.bodyMedium?.copyWith(
                      color: AppColors.error,
                    ),
                  ),
                ],
              ],
            ),
          ),
        ),
      ),
    );
  }
}
