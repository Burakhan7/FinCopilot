import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fincopilot/core/links/links.dart';
import 'package:fincopilot/core/theme/app_theme.dart';
import 'package:fincopilot/router/app_router.dart';

void main() {
  WidgetsFlutterBinding.ensureInitialized();
  runApp(const ProviderScope(child: FinCopilotApp()));
}

class FinCopilotApp extends ConsumerWidget {
  const FinCopilotApp({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final router = ref.watch(routerProvider);

    // Bankadan dönüş (GKD): fincopilot://gkd-donus?... → /gkd-donus?...
    ref.listen(incomingLinkProvider, (_, next) {
      final uri = next.value;
      if (uri != null && GkdLinks.matches(uri)) {
        router.go(GkdLinks.toLocation(uri));
      }
    });

    return MaterialApp.router(
      title: 'FinCopilot',
      debugShowCheckedModeBanner: false,
      theme: AppTheme.light,
      darkTheme: AppTheme.dark,
      themeMode: ThemeMode.system,
      routerConfig: router,
    );
  }
}
