import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:fincopilot/core/storage/secure_storage.dart';
import 'package:fincopilot/core/theme/app_colors.dart';
import 'package:fincopilot/features/auth/application/auth_flow.dart';
import 'package:fincopilot/features/auth/presentation/screens/pin_screen.dart';

class SplashScreen extends ConsumerStatefulWidget {
  const SplashScreen({super.key});

  @override
  ConsumerState<SplashScreen> createState() => _SplashScreenState();
}

class _SplashScreenState extends ConsumerState<SplashScreen> {
  @override
  void initState() {
    super.initState();
    _navigate();
  }

  Future<void> _navigate() async {
    await Future.delayed(const Duration(milliseconds: 1500));
    if (!mounted) return;

    final storage = ref.read(secureStorageProvider);
    final onboardingDone = await storage.isOnboardingDone();
    final hasSession = await storage.getRefreshToken() != null;
    final phone = await storage.getPhone();

    if (!mounted) return;

    if (!onboardingDone) {
      context.goNamed('onboarding');
    } else if (!hasSession || phone == null) {
      context.goNamed('login');
    } else {
      // Kilit: kayıtlı telefon + PIN ile login (PIN cihazda tutulmuyor).
      ref.read(authFlowProvider.notifier).startLogin(phone);
      context.goNamed('pin', extra: PinMode.unlock);
    }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: AppColors.primary,
      body: Center(
        child: Column(
          mainAxisAlignment: MainAxisAlignment.center,
          children: [
            // Logo placeholder
            Container(
              width: 100,
              height: 100,
              decoration: BoxDecoration(
                color: Colors.white,
                borderRadius: BorderRadius.circular(24),
              ),
              child: const Icon(
                Icons.account_balance_wallet,
                size: 56,
                color: AppColors.primary,
              ),
            ),
            const SizedBox(height: 24),
            const Text(
              'FinCopilot',
              style: TextStyle(
                color: Colors.white,
                fontSize: 32,
                fontWeight: FontWeight.bold,
                letterSpacing: -0.5,
              ),
            ),
            const SizedBox(height: 8),
            Text(
              'Akıllı Finans Koçun',
              style: TextStyle(
                color: Colors.white.withValues(alpha: 0.8),
                fontSize: 16,
              ),
            ),
          ],
        ),
      ),
    );
  }
}
