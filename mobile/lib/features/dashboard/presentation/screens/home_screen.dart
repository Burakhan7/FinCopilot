import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:intl/intl.dart';
import 'package:fincopilot/core/theme/app_colors.dart';
import 'package:fincopilot/features/auth/data/auth_repository.dart';
import 'package:fincopilot/features/consent/data/consent_repository.dart';
import 'package:fincopilot/features/dashboard/data/overview_repository.dart';

class HomeScreen extends ConsumerWidget {
  const HomeScreen({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final theme = Theme.of(context);
    final overview = ref.watch(overviewProvider).value;

    // Açılışta bankalar kullanıcı tetikli yenilenir (Worker kapalıyken oluşan boşluklar dahil);
    // bitince ekrandaki veriler tazelenir.
    final refreshing = ref.watch(bankRefreshProvider).isLoading;
    ref.listen(bankRefreshProvider, (_, next) {
      if ((next.value ?? 0) > 0) {
        ref
          ..invalidate(overviewProvider)
          ..invalidate(accountsProvider)
          ..invalidate(cardsProvider);
      }
    });

    // Toplam bakiye: TL büyük; diğer para birimleri ayrı (kur dönüşümü backend'de henüz yok).
    final tl = overview?.cash['TRY'];
    final otherCurrencies = overview == null
        ? ''
        : overview.cash.entries
              .where((e) => e.key != 'TRY')
              .map((e) => formatMoney(e.value, e.key))
              .join(' · ');

    return Scaffold(
      appBar: AppBar(
        title: const Text('FinCopilot'),
        bottom: refreshing
            ? const PreferredSize(
                preferredSize: Size.fromHeight(2),
                child: LinearProgressIndicator(minHeight: 2),
              )
            : null,
        actions: [
          IconButton(
            icon: const Icon(Icons.notifications_outlined),
            onPressed: () {
              // TODO: Bildirimler ekranı
            },
          ),
          const _AccountMenu(),
        ],
      ),
      body: RefreshIndicator(
        onRefresh: () async {
          // Aşağı çekme: bankalardan yeni veri iste, sonra özeti yeniden oku.
          ref.invalidate(bankRefreshProvider);
          try {
            await ref.read(bankRefreshProvider.future);
          } catch (_) {
            // Yenileme hatası özeti göstermeye engel değil.
          }
          ref.invalidate(overviewProvider);
        },
        child: ListView(
          padding: const EdgeInsets.all(16),
          children: [
            // Günlük limit kartı
            _SafeToSpendCard(theme: theme),
            const SizedBox(height: 16),

            // Hızlı bakış kartları
            Row(
              children: [
                Expanded(
                  child: _QuickStatCard(
                    theme: theme,
                    icon: Icons.account_balance_wallet,
                    label: 'Toplam Bakiye',
                    value: tl == null ? '₺ --' : formatMoney(tl, 'TRY'),
                    footnote: [
                      if (otherCurrencies.isNotEmpty) otherCurrencies,
                      if ((overview?.kmhUsed ?? 0) > 0)
                        'KMH: ${formatMoney(overview!.kmhUsed, 'TRY')}',
                    ].join('\n'),
                    color: AppColors.primary,
                  ),
                ),
                const SizedBox(width: 12),
                Expanded(
                  child: _QuickStatCard(
                    theme: theme,
                    icon: Icons.credit_card,
                    label: 'Kart Borcu',
                    value: overview == null || overview.connectedBanks == 0
                        ? '₺ --'
                        : formatMoney(overview.cardDebt, 'TRY'),
                    color: AppColors.expense,
                  ),
                ),
              ],
            ),
            const SizedBox(height: 16),

            // Banka bağla CTA
            _ConnectBankCard(
              theme: theme,
              onTap: () => context.pushNamed('connectBank'),
            ),
            const SizedBox(height: 24),

            // En yakın son ödeme
            _SectionHeader(theme: theme, title: 'Yaklaşan Ödemeler'),
            const SizedBox(height: 8),
            if (overview?.upcomingPayments.isNotEmpty ?? false)
              for (final p in overview!.upcomingPayments)
                Card(
                  child: ListTile(
                    leading: const Icon(Icons.event_note),
                    title: Text('${p.cardName} ••${p.sonNo}'),
                    subtitle: Text(
                      '${p.bankName} · son ödeme ${DateFormat('d MMMM', 'tr').format(p.dueDate)}\n'
                      'Asgari: ${formatMoney(p.minPayment, 'TRY')}',
                    ),
                    isThreeLine: true,
                    trailing: Text(
                      formatMoney(p.periodDebt, 'TRY'),
                      style: theme.textTheme.titleSmall?.copyWith(
                        fontWeight: FontWeight.bold,
                      ),
                    ),
                  ),
                )
            else
              _EmptyStateCard(
                theme: theme,
                icon: Icons.event_note,
                message: (overview?.connectedBanks ?? 0) > 0
                    ? 'Yaklaşan kart ödemen yok.'
                    : 'Banka bağladığında ödemelerin burada görünecek.',
              ),
            const SizedBox(height: 24),

            // Son işlemler
            _SectionHeader(theme: theme, title: 'Son İşlemler'),
            const SizedBox(height: 8),
            if (overview?.recentTransactions.isNotEmpty ?? false)
              Card(
                child: Column(
                  children: [
                    for (final t in overview!.recentTransactions)
                      ListTile(
                        dense: true,
                        leading: Icon(
                          t.isCard
                              ? Icons.credit_card
                              : Icons.account_balance_outlined,
                          color: AppColors.textSecondaryLight,
                        ),
                        title: Text(
                          t.description,
                          maxLines: 1,
                          overflow: TextOverflow.ellipsis,
                        ),
                        subtitle: Text(
                          '${DateFormat('d MMM HH:mm', 'tr').format(t.occurredAt)} · ${t.sourceName}',
                        ),
                        trailing: Text(
                          '${t.isIncome ? '+' : '-'}${formatMoney(t.amount, t.currency)}',
                          style: theme.textTheme.bodyMedium?.copyWith(
                            fontWeight: FontWeight.w600,
                            color: t.isIncome ? AppColors.income : null,
                          ),
                        ),
                      ),
                  ],
                ),
              )
            else
              _EmptyStateCard(
                theme: theme,
                icon: Icons.receipt_long,
                message: 'Henüz işlem yok.',
              ),
          ],
        ),
      ),
    );
  }
}

class _SafeToSpendCard extends StatelessWidget {
  final ThemeData theme;

  const _SafeToSpendCard({required this.theme});

  @override
  Widget build(BuildContext context) {
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(20),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              'Günlük Harcama Limiti',
              style: theme.textTheme.bodyMedium?.copyWith(
                color: AppColors.textSecondaryLight,
              ),
            ),
            const SizedBox(height: 8),
            Text(
              '₺ --',
              style: theme.textTheme.headlineLarge?.copyWith(
                fontWeight: FontWeight.bold,
                color: AppColors.primary,
              ),
            ),
            const SizedBox(height: 4),
            Text(
              'Maaş gününe kalan: -- gün',
              style: theme.textTheme.bodySmall?.copyWith(
                color: AppColors.textSecondaryLight,
              ),
            ),
          ],
        ),
      ),
    );
  }
}

class _QuickStatCard extends StatelessWidget {
  final ThemeData theme;
  final IconData icon;
  final String label;
  final String value;
  final Color color;
  final String footnote;

  const _QuickStatCard({
    required this.theme,
    required this.icon,
    required this.label,
    required this.value,
    required this.color,
    this.footnote = '',
  });

  @override
  Widget build(BuildContext context) {
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Icon(icon, color: color, size: 24),
            const SizedBox(height: 12),
            Text(
              label,
              style: theme.textTheme.bodySmall?.copyWith(
                color: AppColors.textSecondaryLight,
              ),
            ),
            const SizedBox(height: 4),
            Text(
              value,
              style: theme.textTheme.titleLarge?.copyWith(
                fontWeight: FontWeight.bold,
              ),
            ),
            if (footnote.isNotEmpty) ...[
              const SizedBox(height: 4),
              Text(
                footnote,
                style: theme.textTheme.bodySmall?.copyWith(
                  color: AppColors.textSecondaryLight,
                ),
              ),
            ],
          ],
        ),
      ),
    );
  }
}

class _ConnectBankCard extends StatelessWidget {
  final ThemeData theme;
  final VoidCallback onTap;

  const _ConnectBankCard({required this.theme, required this.onTap});

  @override
  Widget build(BuildContext context) {
    return Card(
      color: AppColors.primary.withOpacity(0.05),
      child: InkWell(
        onTap: onTap,
        borderRadius: BorderRadius.circular(16),
        child: Padding(
          padding: const EdgeInsets.all(20),
          child: Row(
            children: [
              Container(
                width: 48,
                height: 48,
                decoration: BoxDecoration(
                  color: AppColors.primary.withOpacity(0.1),
                  borderRadius: BorderRadius.circular(12),
                ),
                child: const Icon(Icons.add_card, color: AppColors.primary),
              ),
              const SizedBox(width: 16),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      'Banka Bağla',
                      style: theme.textTheme.titleMedium?.copyWith(
                        fontWeight: FontWeight.w600,
                      ),
                    ),
                    const SizedBox(height: 4),
                    Text(
                      'Hesap ve kartlarını görüntülemek için banka bağla.',
                      style: theme.textTheme.bodySmall?.copyWith(
                        color: AppColors.textSecondaryLight,
                      ),
                    ),
                  ],
                ),
              ),
              const Icon(Icons.chevron_right, color: AppColors.primary),
            ],
          ),
        ),
      ),
    );
  }
}

class _SectionHeader extends StatelessWidget {
  final ThemeData theme;
  final String title;

  const _SectionHeader({required this.theme, required this.title});

  @override
  Widget build(BuildContext context) {
    return Text(
      title,
      style: theme.textTheme.titleMedium?.copyWith(fontWeight: FontWeight.bold),
    );
  }
}

class _EmptyStateCard extends StatelessWidget {
  final ThemeData theme;
  final IconData icon;
  final String message;

  const _EmptyStateCard({
    required this.theme,
    required this.icon,
    required this.message,
  });

  @override
  Widget build(BuildContext context) {
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(32),
        child: Column(
          children: [
            Icon(icon, size: 40, color: Colors.grey.shade400),
            const SizedBox(height: 12),
            Text(
              message,
              style: theme.textTheme.bodyMedium?.copyWith(
                color: AppColors.textSecondaryLight,
              ),
              textAlign: TextAlign.center,
            ),
          ],
        ),
      ),
    );
  }
}

/// Hesap menüsü: şimdilik sadece çıkış (profil/ayarlar ekranı gelince oraya taşınır).
class _AccountMenu extends ConsumerWidget {
  const _AccountMenu();

  Future<void> _signOut(BuildContext context, WidgetRef ref) async {
    final ok = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: const Text('Çıkış yap'),
        content: const Text(
          'Bu cihazdaki oturumun kapanacak. Tekrar girmek için telefon numaran, SMS kodu ve PIN gerekir. '
          'Banka bağlantıların silinmez.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.of(context).pop(false),
            child: const Text('Vazgeç'),
          ),
          TextButton(
            onPressed: () => Navigator.of(context).pop(true),
            child: const Text('Çıkış yap'),
          ),
        ],
      ),
    );
    if (ok != true || !context.mounted) return;
    await ref.read(authRepositoryProvider).signOut();
    if (context.mounted) context.goNamed('login');
  }

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    return PopupMenuButton<String>(
      icon: const Icon(Icons.account_circle_outlined),
      tooltip: 'Hesap',
      onSelected: (value) {
        if (value == 'signOut') _signOut(context, ref);
      },
      itemBuilder: (_) => const [
        PopupMenuItem(
          value: 'signOut',
          child: ListTile(
            leading: Icon(Icons.logout),
            title: Text('Çıkış yap'),
            contentPadding: EdgeInsets.zero,
          ),
        ),
      ],
    );
  }
}
