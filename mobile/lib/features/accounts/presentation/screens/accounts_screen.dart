import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:fincopilot/features/consent/presentation/widgets/connections_list.dart';

/// Şimdilik bağlı bankalar. Hesap/kart listesi (`GET /accounts`, `GET /cards`)
/// Hafta 3'te bu ekrana eklenecek.
class AccountsScreen extends ConsumerWidget {
  const AccountsScreen({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    return Scaffold(
      appBar: AppBar(
        title: const Text('Hesaplar'),
        actions: [
          IconButton(
            icon: const Icon(Icons.add),
            onPressed: () => context.pushNamed('connectBank'),
            tooltip: 'Banka Bağla',
          ),
        ],
      ),
      body: const ConnectionsList(),
    );
  }
}
