import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:fincopilot/core/links/links.dart';
import 'package:fincopilot/features/consent/presentation/screens/consent_progress_screen.dart';
import 'package:fincopilot/features/consent/presentation/screens/gkd_return_screen.dart';
import 'package:fincopilot/features/consent/presentation/screens/tckn_screen.dart';
import 'package:fincopilot/features/splash/splash_screen.dart';
import 'package:fincopilot/features/onboarding/onboarding_screen.dart';
import 'package:fincopilot/features/auth/presentation/screens/login_screen.dart';
import 'package:fincopilot/features/auth/presentation/screens/otp_screen.dart';
import 'package:fincopilot/features/auth/presentation/screens/pin_screen.dart';
import 'package:fincopilot/features/auth/presentation/screens/register_name_screen.dart';
import 'package:fincopilot/features/dashboard/presentation/screens/home_screen.dart';
import 'package:fincopilot/features/accounts/presentation/screens/accounts_screen.dart';
import 'package:fincopilot/features/consent/presentation/screens/bank_connect_screen.dart';
import 'package:fincopilot/features/chat/presentation/screens/chat_screen.dart';
import 'package:fincopilot/router/shell_screen.dart';

final routerProvider = Provider<GoRouter>((ref) {
  return GoRouter(
    initialLocation: '/',
    debugLogDiagnostics: true,
    routes: [
      // Splash
      GoRoute(
        path: '/',
        name: 'splash',
        builder: (context, state) => const SplashScreen(),
      ),

      // Onboarding
      GoRoute(
        path: '/onboarding',
        name: 'onboarding',
        builder: (context, state) => const OnboardingScreen(),
      ),

      // Auth
      GoRoute(
        path: '/login',
        name: 'login',
        builder: (context, state) => const LoginScreen(),
      ),
      GoRoute(
        path: '/otp',
        name: 'otp',
        builder: (context, state) => const OtpScreen(),
      ),
      GoRoute(
        path: '/register/name',
        name: 'registerName',
        builder: (context, state) => const RegisterNameScreen(),
      ),
      GoRoute(
        path: '/pin',
        name: 'pin',
        builder: (context, state) =>
            PinScreen(mode: state.extra as PinMode? ?? PinMode.login),
      ),

      // Main app — bottom nav shell
      ShellRoute(
        builder: (context, state, child) => ShellScreen(child: child),
        routes: [
          GoRoute(
            path: '/home',
            name: 'home',
            builder: (context, state) => const HomeScreen(),
          ),
          GoRoute(
            path: '/accounts',
            name: 'accounts',
            builder: (context, state) => const AccountsScreen(),
          ),
          GoRoute(
            path: '/chat',
            name: 'chat',
            builder: (context, state) => const ChatScreen(),
          ),
        ],
      ),

      // Banka bağlama
      GoRoute(
        path: '/connect-bank',
        name: 'connectBank',
        builder: (context, state) => const BankConnectScreen(),
      ),
      GoRoute(
        path: '/tckn',
        name: 'tckn',
        builder: (context, state) => const TcknScreen(),
      ),
      GoRoute(
        path: '/consents/:id',
        name: 'consentProgress',
        builder: (context, state) => ConsentProgressScreen(
          consentId: state.pathParameters['id']!,
          gkdUrl: state.extra as String?,
        ),
      ),
      // Bankadan dönüş: fincopilot://gkd-donus?... (aşağıdaki redirect çevirir)
      GoRoute(
        path: GkdLinks.routePath,
        name: 'gkdReturn',
        builder: (context, state) =>
            GkdReturnScreen(params: state.uri.queryParameters),
      ),
    ],

    // Platform deep link'i router'a da iletebilir (Flutter deep linking açıksa);
    // app_links dinleyicisiyle aynı rotaya düşer, GkdReturnHandler tekrarı eler.
    redirect: (context, state) =>
        GkdLinks.matches(state.uri) ? GkdLinks.toLocation(state.uri) : null,
  );
});
