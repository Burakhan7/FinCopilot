import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fincopilot/core/api/api_call.dart';
import 'package:fincopilot/core/api/api_client.dart';
import 'package:fincopilot/core/api/api_exception.dart';
import 'package:fincopilot/core/constants/api_constants.dart';
import 'package:fincopilot/features/transactions/domain/transaction_models.dart';

final transactionRepositoryProvider = Provider<TransactionRepository>((ref) {
  return TransactionRepository(ref.read(apiClientProvider));
});

final categoriesProvider = FutureProvider.autoDispose<List<Category>>(
  (ref) => ref.read(transactionRepositoryProvider).listCategories(),
  retry: (_, _) => null,
);

/// Ana ekrandaki "Son işlemler".
final recentTransactionsProvider =
    FutureProvider.autoDispose<List<TransactionItem>>(
      (ref) async =>
          (await ref
                  .read(transactionRepositoryProvider)
                  .list(const TransactionFilter(), limit: 5))
              .items,
      retry: (_, _) => null,
    );

/// Uç backend'de henüz yok (taslak sözleşme): kod içermeyen 404.
bool isNotYetAvailable(Object error) =>
    error is ApiException && error.statusCode == 404 && error.code == null;

/// TASLAK sözleşme: docs/durum-ve-plan.md §12.
class TransactionRepository {
  TransactionRepository(this._api, {DateTime Function()? clock})
    : _clock = clock ?? DateTime.now;

  final ApiClient _api;
  final DateTime Function() _clock;

  Future<TransactionPage> list(
    TransactionFilter filter, {
    String? cursor,
    int limit = 50,
  }) => apiCall(() async {
    final res = await _api.get<Map<String, dynamic>>(
      ApiConstants.transactions,
      queryParameters: {
        ...filter.toQuery(_clock()),
        'cursor': ?cursor,
        'limit': limit,
      },
    );
    return TransactionPage.fromJson(res.data!);
  });

  Future<List<Category>> listCategories() => apiCall(() async {
    final res = await _api.get<List<dynamic>>(ApiConstants.categories);
    return res.data!
        .map((e) => Category.fromJson(e as Map<String, dynamic>))
        .toList();
  });

  /// Kullanıcı düzeltmesi. [applyToMerchant]: aynı işyerinin tüm işlemleri.
  Future<TransactionItem> setCategory(
    String transactionId,
    int categoryId, {
    bool applyToMerchant = false,
  }) => apiCall(() async {
    final res = await _api.put<Map<String, dynamic>>(
      ApiConstants.transactionCategory(transactionId),
      data: {'categoryId': categoryId, 'applyToMerchant': applyToMerchant},
    );
    return TransactionItem.fromJson(res.data!);
  });
}
