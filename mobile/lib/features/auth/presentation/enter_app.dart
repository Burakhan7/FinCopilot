import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:fincopilot/core/device/biometric_auth.dart';
import 'package:fincopilot/core/storage/secure_storage.dart';
import 'package:fincopilot/features/auth/application/app_lock.dart';

/// Başarılı kayıt/girişten sonra ana ekrana geçer. Cihazda biyometri varsa ve
/// kullanıcıya daha önce sorulmadıysa, bir kez kilidi biyometriyle açmayı önerir.
Future<void> enterApp(BuildContext context, WidgetRef ref) async {
  ref.read(appUnlockedProvider.notifier).unlock();
  final storage = ref.read(secureStorageProvider);
  final biometric = ref.read(biometricAuthProvider);

  if (await storage.getBiometricUnlock() == null &&
      await biometric.isAvailable() &&
      context.mounted) {
    final wants = await showDialog<bool>(
      context: context,
      barrierDismissible: false,
      builder: (context) => AlertDialog(
        icon: const Icon(Icons.fingerprint),
        title: const Text('Biyometrik kilit'),
        content: const Text(
          'Uygulamayı açarken PIN yerine parmak izi veya yüz tanıma '
          'kullanmak ister misin?',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(context, false),
            child: const Text('Şimdi değil'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(context, true),
            child: const Text('Kullan'),
          ),
        ],
      ),
    );
    // Açmadan önce bir kez doğrulat: kayıtlı biyometri gerçekten çalışıyor mu.
    final enabled = wants == true &&
        await biometric.authenticate('Biyometrik kilidi açmak için doğrula');
    await storage.setBiometricUnlock(enabled);
  }

  if (context.mounted) context.goNamed('home');
}
