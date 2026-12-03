import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:intl/intl.dart';
import 'package:fincopilot/core/api/api_exception.dart';
import 'package:fincopilot/core/theme/app_colors.dart';
import 'package:fincopilot/features/consent/data/consent_repository.dart';

class AccountsScreen extends ConsumerWidget {
  const AccountsScreen({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final theme = Theme.of(context);
    final accounts = ref.watch(accountsProvider);
    final cards = ref.watch(cardsProvider);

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
      body: switch ((accounts, cards)) {
        (AsyncData(value: final a), AsyncData(value: final c))
            when a.isNotEmpty || c.isNotEmpty =>
          RefreshIndicator(
            onRefresh: () async {
              ref
                ..invalidate(accountsProvider)
                ..invalidate(cardsProvider);
            },
            child: _BankDataList(accounts: a, cards: c),
          ),
        (AsyncError(:final error), _) || (_, AsyncError(:final error)) =>
          Center(child: Text(ApiException.from(error).message)),
        (AsyncLoading(), _) ||
        (_, AsyncLoading()) => const Center(child: CircularProgressIndicator()),
        _ => Center(
          child: Padding(
            padding: const EdgeInsets.all(32),
            child: Column(
              mainAxisAlignment: MainAxisAlignment.center,
              children: [
                Icon(
                  Icons.account_balance_outlined,
                  size: 80,
                  color: Colors.grey.shade400,
                ),
                const SizedBox(height: 24),
                Text(
                  'Henüz banka bağlanmadı',
                  style: theme.textTheme.titleLarge?.copyWith(
                    fontWeight: FontWeight.bold,
                  ),
                ),
                const SizedBox(height: 8),
                Text(
                  'Hesap ve kartlarını görmek için bir banka bağla.',
                  style: theme.textTheme.bodyLarge?.copyWith(
                    color: AppColors.textSecondaryLight,
                  ),
                  textAlign: TextAlign.center,
                ),
                const SizedBox(height: 32),
                ElevatedButton.icon(
                  onPressed: () => context.pushNamed('connectBank'),
                  icon: const Icon(Icons.add),
                  label: const Text('Banka Bağla'),
                ),
              ],
            ),
          ),
        ),
      },
    );
  }
}

class _BankDataList extends StatelessWidget {
  const _BankDataList({required this.accounts, required this.cards});

  final List<Account> accounts;
  final List<BankCard> cards;

  static String _money(double? v, String currency) => v == null
      ? '-'
      : NumberFormat.currency(
          locale: 'tr_TR',
          symbol: currency == 'TRY' ? '₺' : '$currency ',
        ).format(v);

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final header = theme.textTheme.titleMedium?.copyWith(
      fontWeight: FontWeight.bold,
    );

    return ListView(
      padding: const EdgeInsets.all(16),
      children: [
        if (accounts.isNotEmpty) ...[
          Text('Hesaplar', style: header),
          const SizedBox(height: 8),
          for (final a in accounts)
            Card(
              child: ListTile(
                leading: const Icon(Icons.account_balance_outlined),
                title: Text(a.name),
                subtitle: Text(
                  [
                    '${a.bankName} · ${a.hspNoMasked}',
                    if ((a.kmhKullanilan ?? 0) > 0)
                      'KMH kullanılan: ${_money(a.kmhKullanilan, a.paraBirimi)}',
                  ].join('\n'),
                ),
                isThreeLine: (a.kmhKullanilan ?? 0) > 0,
                trailing: Text(
                  _money(a.bakiye, a.paraBirimi),
                  style: theme.textTheme.titleSmall?.copyWith(
                    fontWeight: FontWeight.bold,
                    color: (a.bakiye ?? 0) < 0 ? theme.colorScheme.error : null,
                  ),
                ),
              ),
            ),
          const SizedBox(height: 16),
        ],
        if (cards.isNotEmpty) ...[
          Text('Kartlar', style: header),
          const SizedBox(height: 8),
          for (final c in cards)
            Card(
              child: ListTile(
                leading: Icon(c.isCredit ? Icons.credit_card : Icons.payment),
                title: Text('${c.name} ••${c.sonNo}'),
                subtitle: Text(
                  c.isCredit && c.sonOdemeTarihi != null
                      ? '${c.bankName} · son ödeme ${c.sonOdemeTarihi}'
                      : '${c.bankName} · ${c.isCredit ? 'kredi kartı' : 'banka kartı'}',
                ),
                trailing: c.isCredit
                    ? Text(
                        _money(c.donemBorcu, 'TRY'),
                        style: theme.textTheme.titleSmall?.copyWith(
                          fontWeight: FontWeight.bold,
                        ),
                      )
                    : null,
              ),
            ),
        ],
      ],
    );
  }
}
