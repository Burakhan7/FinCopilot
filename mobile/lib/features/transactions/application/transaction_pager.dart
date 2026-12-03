import 'package:flutter/foundation.dart';
import 'package:fincopilot/core/api/api_exception.dart';
import 'package:fincopilot/features/transactions/data/transaction_repository.dart';
import 'package:fincopilot/features/transactions/domain/transaction_models.dart';

/// Sonsuz kaydırma: filtre değişince baştan, sona yaklaşınca sıradaki sayfa.
/// Eski bir filtrenin geç gelen yanıtı yeni listeyi bozmasın diye her yükleme
/// bir "nesil" numarası taşır.
class TransactionPager extends ChangeNotifier {
  TransactionPager(this._repo, {this.pageSize = 50});

  final TransactionRepository _repo;
  final int pageSize;

  TransactionFilter _filter = const TransactionFilter();
  final List<TransactionItem> _items = [];
  String? _cursor;
  bool _hasMore = true;
  bool _loading = false;
  Object? _error;
  int _generation = 0;
  bool _disposed = false;

  TransactionFilter get filter => _filter;
  List<TransactionItem> get items => List.unmodifiable(_items);
  bool get hasMore => _hasMore;
  bool get isLoading => _loading;
  String? get errorMessage => _error == null ? null : userMessageOf(_error!);

  /// Backend'de uç yok (taslak sözleşme) → ekran "yakında" gösterir.
  bool get notYetAvailable => _error != null && isNotYetAvailable(_error!);

  /// İlk yükleme bitmedi ve henüz öğe yok.
  bool get isInitialLoading => _loading && _items.isEmpty;

  Future<void> setFilter(TransactionFilter filter) {
    _filter = filter;
    return refresh();
  }

  Future<void> refresh() {
    _generation++;
    _items.clear();
    _cursor = null;
    _hasMore = true;
    _error = null;
    _loading = false;
    return loadMore();
  }

  Future<void> loadMore() async {
    if (_loading || !_hasMore) return;
    final generation = _generation;
    _loading = true;
    _error = null;
    _notify();
    try {
      final page = await _repo.list(_filter, cursor: _cursor, limit: pageSize);
      if (generation != _generation) return;
      _items.addAll(page.items);
      _cursor = page.nextCursor;
      _hasMore = page.nextCursor != null;
    } catch (e) {
      if (generation != _generation) return;
      _error = e;
    } finally {
      if (generation == _generation) {
        _loading = false;
        _notify();
      }
    }
  }

  /// Kategori düzeltmesinden dönen güncel öğeyi yerine koyar.
  void replace(TransactionItem updated) {
    final i = _items.indexWhere((t) => t.id == updated.id);
    if (i < 0) return;
    _items[i] = updated;
    _notify();
  }

  void _notify() {
    if (!_disposed) notifyListeners();
  }

  @override
  void dispose() {
    _disposed = true;
    super.dispose();
  }
}
