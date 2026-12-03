import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:fincopilot/features/auth/application/app_lock.dart';
import 'package:fincopilot/features/consent/application/gkd_return.dart';

/// `fincopilot://gkd-donus?rizaNo=…&drmKod=…[&yetKod=…]` buraya düşer.
/// Callback'i gönderir ve ilerleme ekranına geçer.
class GkdReturnScreen extends ConsumerStatefulWidget {
  const GkdReturnScreen({super.key, required this.params});

  final Map<String, String> params;

  @override
  ConsumerState<GkdReturnScreen> createState() => _GkdReturnScreenState();
}

class _GkdReturnScreenState extends ConsumerState<GkdReturnScreen> {
  String? _error;
  bool _canRetry = false;

  @override
  void initState() {
    super.initState();
    _process();
  }

  Future<void> _process() async {
    setState(() => _error = null);
    final result = await ref
        .read(gkdReturnHandlerProvider)
        .handle(widget.params);
    if (!mounted) return;

    switch (result) {
      case GkdReturnDone(:final consentId):
        if (ref.read(appUnlockedProvider)) {
          context.goNamed('consentProgress', pathParameters: {'id': consentId});
        } else {
          // Uygulama bu bağlantıyla soğuk açıldı: önce kilit ekranı.
          // Bağlantı sonucu Hesaplar sekmesinde görünür.
          context.go('/');
        }
      case GkdReturnUnknown():
        setState(() {
          _error = 'Bu banka dönüşü için bekleyen bir bağlantı bulunamadı.';
          _canRetry = false;
        });
      case GkdReturnFailed(:final message, :final canRetry):
        setState(() {
          _error = message;
          _canRetry = canRetry;
        });
    }
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Scaffold(
      body: SafeArea(
        child: Padding(
          padding: const EdgeInsets.all(24),
          child: Center(
            child: _error == null
                ? const Column(
                    mainAxisSize: MainAxisSize.min,
                    children: [
                      CircularProgressIndicator(),
                      SizedBox(height: 16),
                      Text('Banka onayı işleniyor…'),
                    ],
                  )
                : Column(
                    mainAxisSize: MainAxisSize.min,
                    children: [
                      Icon(
                        Icons.error_outline,
                        size: 64,
                        color: theme.colorScheme.error,
                      ),
                      const SizedBox(height: 16),
                      Text(_error!, textAlign: TextAlign.center),
                      const SizedBox(height: 24),
                      if (_canRetry)
                        ElevatedButton(
                          onPressed: _process,
                          child: const Text('Tekrar dene'),
                        ),
                      TextButton(
                        onPressed: () => context.go(
                          ref.read(appUnlockedProvider) ? '/accounts' : '/',
                        ),
                        child: const Text('Hesaplara dön'),
                      ),
                    ],
                  ),
          ),
        ),
      ),
    );
  }
}
