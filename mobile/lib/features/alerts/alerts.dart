import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:fincopilot/core/api/api_call.dart';
import 'package:fincopilot/core/api/api_client.dart';
import 'package:fincopilot/core/constants/api_constants.dart';
import 'package:fincopilot/core/format/formatters.dart';
import 'package:fincopilot/core/theme/app_colors.dart';
import 'package:fincopilot/core/widgets/async_section.dart';

// Bildirimler (`alerts`, `evaluate_alert_rules` çıktısı) — TASLAK sözleşme
// (docs/durum-ve-plan.md §12). Push (FCM) Firebase kararını (⚖ #5) bekliyor.

enum AlertSeverity {
  info,
  warning,
  critical;

  static AlertSeverity of(String? s) => switch (s) {
    'warning' => warning,
    'critical' => critical,
    _ => info,
  };
}

class AppAlert {
  const AppAlert({
    required this.id,
    required this.type,
    required this.severity,
    required this.title,
    required this.createdAt,
    this.body,
    this.readAt,
  });

  factory AppAlert.fromJson(Map<String, dynamic> j) => AppAlert(
    id: j['id'] as String,
    type: j['type'] as String,
    severity: AlertSeverity.of(j['severity'] as String?),
    title: j['title'] as String,
    body: j['body'] as String?,
    createdAt: DateTime.parse(j['createdAt'] as String),
    readAt: j['readAt'] == null ? null : DateTime.parse(j['readAt'] as String),
  );

  final String id;
  final String type;
  final AlertSeverity severity;
  final String title;
  final String? body;
  final DateTime createdAt;
  final DateTime? readAt;

  bool get isRead => readAt != null;
}

class AlertInbox {
  const AlertInbox({required this.unreadCount, required this.items});

  factory AlertInbox.fromJson(Map<String, dynamic> j) => AlertInbox(
    unreadCount: j['unreadCount'] as int,
    items: (j['items'] as List<dynamic>)
        .map((e) => AppAlert.fromJson(e as Map<String, dynamic>))
        .toList(),
  );

  final int unreadCount;
  final List<AppAlert> items;
}

final alertsProvider = FutureProvider.autoDispose<AlertInbox>(
  (ref) => apiCall(() async {
    final res = await ref
        .read(apiClientProvider)
        .get<Map<String, dynamic>>(ApiConstants.alerts);
    return AlertInbox.fromJson(res.data!);
  }),
  retry: (_, _) => null,
);

/// Uygulama çubuğundaki zil: okunmamış sayısı rozeti; dokununca liste.
class AlertsBell extends ConsumerWidget {
  const AlertsBell({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final unread = ref.watch(alertsProvider).value?.unreadCount ?? 0;
    return IconButton(
      key: const Key('alertsBell'),
      tooltip: 'Bildirimler',
      onPressed: () => context.pushNamed('alerts'),
      icon: Badge(
        isLabelVisible: unread > 0,
        label: Text('$unread'),
        child: const Icon(Icons.notifications_outlined),
      ),
    );
  }
}

class AlertsScreen extends ConsumerWidget {
  const AlertsScreen({super.key});

  Future<void> _markRead(WidgetRef ref, AppAlert a) async {
    if (a.isRead) return;
    try {
      await apiCall(
        () => ref
            .read(apiClientProvider)
            .post<void>(ApiConstants.alertRead(a.id)),
      );
    } catch (_) {
      return; // okundu işareti kritik değil
    }
    ref.invalidate(alertsProvider);
  }

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final theme = Theme.of(context);
    return Scaffold(
      appBar: AppBar(title: const Text('Bildirimler')),
      body: ListView(
        padding: const EdgeInsets.all(16),
        children: [
          AsyncSection(
            value: ref.watch(alertsProvider),
            soonText: 'Bildirimler yakında burada.',
            onRetry: () => ref.invalidate(alertsProvider),
            data: (inbox) => inbox.items.isEmpty
                ? const SoonNote('Bildirim yok.')
                : Column(
                    children: [
                      for (final a in inbox.items)
                        Card(
                          child: ListTile(
                            key: Key('alert-${a.id}'),
                            onTap: () => _markRead(ref, a),
                            leading: Icon(
                              switch (a.severity) {
                                AlertSeverity.critical => Icons.error_outline,
                                AlertSeverity.warning => Icons.warning_amber,
                                AlertSeverity.info => Icons.info_outline,
                              },
                              color: switch (a.severity) {
                                AlertSeverity.critical => AppColors.error,
                                AlertSeverity.warning => AppColors.warning,
                                AlertSeverity.info => AppColors.info,
                              },
                            ),
                            title: Text(
                              a.title,
                              style: TextStyle(
                                fontWeight: a.isRead
                                    ? FontWeight.normal
                                    : FontWeight.w700,
                              ),
                            ),
                            subtitle: Text(
                              [
                                if (a.body != null) a.body!,
                                Fmt.dateTimeShort(a.createdAt),
                              ].join('\n'),
                            ),
                            trailing: a.isRead
                                ? null
                                : Icon(
                                    Icons.circle,
                                    size: 10,
                                    color: theme.colorScheme.primary,
                                  ),
                          ),
                        ),
                    ],
                  ),
          ),
        ],
      ),
    );
  }
}
