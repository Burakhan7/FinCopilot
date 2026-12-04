import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:fincopilot/core/api/auth_interceptor.dart';
import 'package:fincopilot/core/constants/app_constants.dart';
import 'package:fincopilot/core/storage/secure_storage.dart';
import 'package:fincopilot/features/splash/splash_screen.dart';
import 'package:fincopilot/features/onboarding/onboarding_screen.dart';
import 'package:fincopilot/features/auth/presentation/screens/login_screen.dart';
import 'package:fincopilot/features/auth/presentation/screens/otp_screen.dart';
import 'package:fincopilot/features/auth/presentation/screens/pin_screen.dart';
import 'package:fincopilot/features/dashboard/presentation/screens/home_screen.dart';
import 'package:fincopilot/features/accounts/presentation/screens/accounts_screen.dart';
import 'package:fincopilot/features/consent/presentation/screens/bank_connect_screen.dart';
import 'package:fincopilot/features/consent/presentation/screens/gkd_return_screen.dart';
import 'package:fincopilot/features/consent/presentation/screens/tckn_edit_screen.dart';
import 'package:fincopilot/features/chat/presentation/screens/chat_screen.dart';
import 'package:fincopilot/router/shell_screen.dart';

final routerProvider = Provider<GoRouter>((ref) {
  final session = ref.read(sessionEventsProvider);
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
        builder: (context, state) {
          final phone = state.extra as String? ?? '';
          return OtpScreen(phone: phone);
        },
      ),
      GoRoute(
        path: '/pin',
        name: 'pin',
        // /pin?mode=create|login|unlock|reset&from=/hedef (web'de yeniden yüklemeye dayanıklı).
        builder: (context, state) {
          final q = state.uri.queryParameters;
          return PinScreen(mode: PinMode.parse(q['mode']), from: q['from']);
        },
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

      // Banka bağlama (modal)
      GoRoute(
        path: '/connect-bank',
        name: 'connectBank',
        builder: (context, state) => const BankConnectScreen(),
      ),

      // Kimlik numarası düzeltme (bankada TCKN uyuşmazlığı)
      GoRoute(
        path: '/tckn',
        name: 'tcknEdit',
        builder: (context, state) => const TcknEditScreen(),
      ),

      // Bankadan dönüş (GKD). Web: /#/gkd-donus?rizaNo=..&drmKod=..&yetKod=..
      GoRoute(
        path: '/${AppConstants.deepLinkHost}',
        name: 'gkdReturn',
        builder: (context, state) =>
            GkdReturnScreen(bankParams: state.uri.queryParameters),
      ),
    ],

    // Oturum bitince / kilitlenince yönlendirme yeniden değerlendirilir.
    refreshListenable: session,

    redirect: (context, state) {
      final uri = state.uri;
      // Mobil deep link: fincopilot://gkd-donus?rizaNo=...&drmKod=...&yetKod=...
      if (uri.scheme == AppConstants.deepLinkScheme &&
          uri.host == AppConstants.deepLinkHost) {
        return Uri(
          path: '/${AppConstants.deepLinkHost}',
          queryParameters: uri.queryParameters,
        ).toString();
      }

      // Oturum gerektiren ekranlar bu çalıştırmada PIN girilmeden açılmaz:
      // cihazda oturum varsa kilit ekranı (sonra geri dönülür), yoksa giriş.
      if (!_protectedPaths.contains(uri.path) || session.isUnlocked) {
        return null;
      }
      return ref
          .read(secureStorageProvider)
          .getRefreshToken()
          .then(
            (token) => token == null
                ? '/login'
                : Uri(
                    path: '/pin',
                    queryParameters: {
                      'mode': PinMode.unlock.name,
                      'from': uri.toString(),
                    },
                  ).toString(),
          );
    },
  );
});

const _protectedPaths = {
  '/home',
  '/accounts',
  '/chat',
  '/connect-bank',
  '/tckn',
  '/${AppConstants.deepLinkHost}',
};
