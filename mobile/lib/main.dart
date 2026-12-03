import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/date_symbol_data_local.dart';
import 'package:fincopilot/core/theme/app_theme.dart';
import 'package:fincopilot/router/app_router.dart';

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();
  await initLocale();
  runApp(const ProviderScope(child: FinCopilotApp()));
}

/// Türkçe tarih biçimleri (DateFormat(..., 'tr')) bu yükleme olmadan istisna fırlatır.
Future<void> initLocale() => initializeDateFormatting('tr');

class FinCopilotApp extends ConsumerWidget {
  const FinCopilotApp({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final router = ref.watch(routerProvider);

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
