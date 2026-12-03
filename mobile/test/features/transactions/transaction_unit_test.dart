import 'dart:async';

import 'package:dio/dio.dart';
import 'package:fincopilot/core/api/api_client.dart';
import 'package:fincopilot/core/api/api_exception.dart';
import 'package:fincopilot/features/transactions/application/transaction_pager.dart';
import 'package:fincopilot/features/transactions/data/transaction_repository.dart';
import 'package:fincopilot/features/transactions/domain/transaction_models.dart';
import 'package:fincopilot/features/transactions/presentation/transaction_visuals.dart';
import 'package:flutter_test/flutter_test.dart';

TransactionItem item(String id) => TransactionItem.fromJson({
  'id': id,
  'source': 'account',
  'sourceId': 'a',
  'bankName': 'X',
  'sourceName': 'Hesap',
  'occurredAt': '2026-12-03T10:00:00Z',
  'amount': 10,
  'currency': 'TRY',
  'direction': 'out',
  'description': 'd',
});

/// Her `list` çağrısı dışarıdan tamamlanır: yanıt sırasını test belirler.
class ControlledRepo extends TransactionRepository {
  ControlledRepo() : super(ApiClient(Dio()));

  final pending = <(TransactionFilter, Completer<TransactionPage>)>[];

  @override
  Future<TransactionPage> list(
    TransactionFilter filter, {
    String? cursor,
    int limit = 50,
  }) {
    final c = Completer<TransactionPage>();
    pending.add((filter, c));
    return c.future;
  }
}

void main() {
  test('eski filtrenin geç gelen yanıtı yeni listeyi bozmaz', () async {
    final repo = ControlledRepo();
    final pager = TransactionPager(repo);

    final first = pager.setFilter(const TransactionFilter(query: 'eski'));
    final second = pager.setFilter(const TransactionFilter(query: 'yeni'));

    repo.pending[1].$2.complete(TransactionPage(items: [item('yeni')]));
    await second;
    repo.pending[0].$2.complete(TransactionPage(items: [item('eski')]));
    await first;

    expect(pager.items.map((t) => t.id), ['yeni']);
    expect(pager.isLoading, isFalse);
  });

  test('son sayfadan sonra istek atılmaz; replace öğeyi günceller', () async {
    final repo = ControlledRepo();
    final pager = TransactionPager(repo);

    final load = pager.setFilter(const TransactionFilter());
    repo.pending.single.$2.complete(
      TransactionPage(items: [item('a'), item('b')]),
    );
    await load;
    await pager.loadMore();

    expect(repo.pending, hasLength(1));
    expect(pager.hasMore, isFalse);

    pager.replace(
      TransactionItem.fromJson({
        'id': 'b',
        'source': 'account',
        'sourceId': 'a',
        'bankName': 'X',
        'occurredAt': '2026-12-03T10:00:00Z',
        'amount': 10,
        'currency': 'TRY',
        'direction': 'in',
        'description': 'güncel',
      }),
    );
    expect(pager.items.last.isOutflow, isFalse);
  });

  test('PeriodPreset aralıkları ay sınırında doğru', () {
    final today = DateTime(2026, 1, 15);
    expect(PeriodPreset.thisMonth.range(today), (
      DateTime(2026, 1),
      DateTime(2026, 1, 31),
    ));
    expect(PeriodPreset.lastMonth.range(today), (
      DateTime(2025, 12),
      DateTime(2025, 12, 31),
    ));
    expect(PeriodPreset.last3Months.range(today), (
      DateTime(2025, 11),
      DateTime(2026, 1, 31),
    ));
    expect(PeriodPreset.all.range(today), isNull);
  });

  test('filtre sorgusu', () {
    const f = TransactionFilter(
      source: TransactionSource.card,
      sourceId: 'k-1',
      period: PeriodPreset.thisMonth,
      category: Category(id: 2, slug: 'yeme-icme', name: 'Yeme-İçme'),
      query: '  star ',
    );
    expect(f.toQuery(DateTime(2026, 2, 10)), {
      'source': 'card',
      'sourceId': 'k-1',
      'from': '2026-02-01',
      'to': '2026-02-28',
      'categoryId': 2,
      'q': 'star',
    });
    expect(const TransactionFilter().toQuery(DateTime(2026)), isEmpty);
  });

  test('gün başlığı', () {
    final today = DateTime(2026, 12, 3, 15);
    expect(dayHeader(DateTime(2026, 12, 3, 1), today: today), 'Bugün');
    expect(dayHeader(DateTime(2026, 12, 2, 23), today: today), 'Dün');
    expect(dayHeader(DateTime(2026, 11, 28), today: today), '28 Kasım');
    expect(dayHeader(DateTime(2025, 2, 1), today: today), '1 Şubat 2025');
  });

  test('isNotYetAvailable: kodsuz 404 = uç yok; kodlu 404 = gerçek hata', () {
    expect(
      isNotYetAvailable(const ApiException(message: '', statusCode: 404)),
      isTrue,
    );
    expect(
      isNotYetAvailable(
        const ApiException(
          message: '',
          statusCode: 404,
          code: 'transaction_not_found',
        ),
      ),
      isFalse,
    );
    expect(
      isNotYetAvailable(const ApiException(message: '', statusCode: 500)),
      isFalse,
    );
    expect(isNotYetAvailable(Exception('x')), isFalse);
  });
}
