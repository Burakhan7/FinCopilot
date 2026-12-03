import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fincopilot/core/theme/app_colors.dart';
import 'package:fincopilot/features/transactions/application/transaction_pager.dart';
import 'package:fincopilot/features/transactions/data/transaction_repository.dart';
import 'package:fincopilot/features/transactions/domain/transaction_models.dart';
import 'package:fincopilot/features/transactions/presentation/transaction_visuals.dart';
import 'package:fincopilot/features/transactions/presentation/widgets/transaction_detail_sheet.dart';
import 'package:fincopilot/features/transactions/presentation/widgets/transaction_tile.dart';

/// Hesap ve kart hareketleri: arama, dönem/kategori/kaynak filtresi,
/// güne göre gruplu sonsuz liste, dokununca ayrıntı + kategori düzeltme.
class TransactionsScreen extends ConsumerStatefulWidget {
  const TransactionsScreen({super.key, this.initialFilter});

  /// Hesap/kart kartından gelince kaynak filtresi.
  final TransactionFilter? initialFilter;

  @override
  ConsumerState<TransactionsScreen> createState() => _TransactionsScreenState();
}

class _TransactionsScreenState extends ConsumerState<TransactionsScreen> {
  late final TransactionPager _pager = TransactionPager(
    ref.read(transactionRepositoryProvider),
  );
  final _search = TextEditingController();
  Timer? _debounce;

  @override
  void initState() {
    super.initState();
    _pager.setFilter(widget.initialFilter ?? const TransactionFilter());
  }

  @override
  void didUpdateWidget(TransactionsScreen old) {
    super.didUpdateWidget(old);
    // Sekme açıkken başka bir yerden (hesap, kart, kategori) filtreyle gelinirse.
    if (!identical(widget.initialFilter, old.initialFilter)) {
      _search.clear();
      _pager.setFilter(widget.initialFilter ?? const TransactionFilter());
    }
  }

  @override
  void dispose() {
    _debounce?.cancel();
    _search.dispose();
    _pager.dispose();
    super.dispose();
  }

  void _onSearchChanged(String q) {
    _debounce?.cancel();
    _debounce = Timer(const Duration(milliseconds: 400), () {
      _pager.setFilter(_pager.filter.copyWith(query: q));
    });
  }

  bool _onScroll(ScrollNotification n) {
    if (n.metrics.extentAfter < 400) _pager.loadMore();
    return false;
  }

  Future<void> _pickCategory() async {
    final picked = await showModalBottomSheet<Object>(
      context: context,
      showDragHandle: true,
      builder: (_) => const _CategoryPicker(),
    );
    if (picked == null) return; // kapatıldı
    _pager.setFilter(
      picked is Category
          ? _pager.filter.copyWith(category: picked)
          : _pager.filter.copyWith(clearCategory: true),
    );
  }

  Future<void> _openDetail(TransactionItem t) async {
    final updated = await showTransactionDetail(context, t);
    if (updated != null) _pager.replace(updated);
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('İşlemler')),
      body: ListenableBuilder(
        listenable: _pager,
        builder: (context, _) {
          final f = _pager.filter;
          return Column(
            children: [
              Padding(
                padding: const EdgeInsets.fromLTRB(16, 8, 16, 0),
                child: TextField(
                  key: const Key('txSearch'),
                  controller: _search,
                  onChanged: _onSearchChanged,
                  textInputAction: TextInputAction.search,
                  decoration: const InputDecoration(
                    hintText: 'İşyeri veya açıklama ara',
                    prefixIcon: Icon(Icons.search),
                    isDense: true,
                  ),
                ),
              ),
              SizedBox(
                height: 56,
                child: ListView(
                  scrollDirection: Axis.horizontal,
                  padding: const EdgeInsets.symmetric(
                    horizontal: 16,
                    vertical: 8,
                  ),
                  children: [
                    if (f.sourceId != null) ...[
                      InputChip(
                        avatar: const Icon(
                          Icons.account_balance_wallet,
                          size: 18,
                        ),
                        label: Text(f.sourceLabel ?? 'Hesap'),
                        deleteButtonTooltipMessage: 'Filtreyi kaldır',
                        onDeleted: () =>
                            _pager.setFilter(f.copyWith(clearSource: true)),
                      ),
                      const SizedBox(width: 8),
                    ],
                    PopupMenuButton<PeriodPreset>(
                      tooltip: 'Dönem',
                      onSelected: (p) =>
                          _pager.setFilter(f.copyWith(period: p)),
                      itemBuilder: (_) => [
                        for (final p in PeriodPreset.values)
                          CheckedPopupMenuItem(
                            value: p,
                            checked: p == f.period,
                            child: Text(p.label),
                          ),
                      ],
                      child: Chip(
                        avatar: const Icon(Icons.date_range, size: 18),
                        label: Text(f.period.label),
                      ),
                    ),
                    const SizedBox(width: 8),
                    ActionChip(
                      avatar: Icon(categoryIcon(f.category), size: 18),
                      label: Text(f.category?.name ?? 'Tüm kategoriler'),
                      onPressed: _pickCategory,
                    ),
                  ],
                ),
              ),
              Expanded(child: _body()),
            ],
          );
        },
      ),
    );
  }

  Widget _body() {
    if (_pager.notYetAvailable) {
      return const _Message(
        icon: Icons.construction,
        text: 'İşlem listesi yakında.\nBackend ucu hazırlanıyor.',
      );
    }
    if (_pager.isInitialLoading) {
      return const Center(child: CircularProgressIndicator());
    }
    final items = _pager.items;
    if (items.isEmpty) {
      if (_pager.errorMessage != null) {
        return _Message(
          icon: Icons.error_outline,
          text: _pager.errorMessage!,
          action: TextButton(
            onPressed: _pager.refresh,
            child: const Text('Tekrar dene'),
          ),
        );
      }
      return _Message(
        icon: Icons.receipt_long,
        text: _pager.filter.isEmpty
            ? 'Henüz işlem yok.'
            : 'Bu filtreyle işlem bulunamadı.',
      );
    }

    // Gün başlıklarıyla düz liste.
    final rows = <Object>[];
    String? lastDay;
    for (final t in items) {
      final day = dayHeader(t.occurredAt);
      if (day != lastDay) rows.add(day);
      rows.add(t);
      lastDay = day;
    }
    final footer = _pager.isLoading
        ? const Padding(
            padding: EdgeInsets.all(16),
            child: Center(child: CircularProgressIndicator()),
          )
        : _pager.errorMessage != null
        ? Center(
            child: TextButton(
              onPressed: _pager.loadMore,
              child: Text('${_pager.errorMessage} · Tekrar dene'),
            ),
          )
        : const SizedBox(height: 24);

    return RefreshIndicator(
      onRefresh: _pager.refresh,
      child: NotificationListener<ScrollNotification>(
        onNotification: _onScroll,
        child: ListView.builder(
          physics: const AlwaysScrollableScrollPhysics(),
          itemCount: rows.length + 1,
          itemBuilder: (context, i) {
            if (i == rows.length) return footer;
            final row = rows[i];
            if (row is String) return _DayHeader(row);
            final t = row as TransactionItem;
            return TransactionTile(transaction: t, onTap: () => _openDetail(t));
          },
        ),
      ),
    );
  }
}

class _DayHeader extends StatelessWidget {
  const _DayHeader(this.text);

  final String text;

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.fromLTRB(16, 16, 16, 4),
    child: Text(
      text,
      style: Theme.of(
        context,
      ).textTheme.labelLarge?.copyWith(color: AppColors.textSecondaryLight),
    ),
  );
}

class _Message extends StatelessWidget {
  const _Message({required this.icon, required this.text, this.action});

  final IconData icon;
  final String text;
  final Widget? action;

  @override
  Widget build(BuildContext context) => Center(
    child: Padding(
      padding: const EdgeInsets.all(32),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          Icon(icon, size: 56, color: Colors.grey.shade400),
          const SizedBox(height: 12),
          Text(text, textAlign: TextAlign.center),
          ?action,
        ],
      ),
    ),
  );
}

/// Kategori seçimi: `Category` ya da "tümü" için `false` döner.
class _CategoryPicker extends ConsumerWidget {
  const _CategoryPicker();

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    return SafeArea(
      child: ref
          .watch(categoriesProvider)
          .when(
            loading: () => const Padding(
              padding: EdgeInsets.all(32),
              child: Center(child: CircularProgressIndicator()),
            ),
            error: (e, _) => const Padding(
              padding: EdgeInsets.all(32),
              child: Text('Kategoriler alınamadı.'),
            ),
            data: (list) => ListView(
              shrinkWrap: true,
              children: [
                ListTile(
                  leading: const Icon(Icons.all_inclusive),
                  title: const Text('Tüm kategoriler'),
                  onTap: () => Navigator.pop(context, false),
                ),
                for (final c in list)
                  ListTile(
                    leading: Icon(categoryIcon(c)),
                    title: Text(c.name),
                    onTap: () => Navigator.pop(context, c),
                  ),
              ],
            ),
          ),
    );
  }
}
