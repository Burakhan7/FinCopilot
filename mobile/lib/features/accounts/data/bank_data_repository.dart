import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fincopilot/core/api/api_call.dart';
import 'package:fincopilot/core/api/api_client.dart';
import 'package:fincopilot/core/constants/api_constants.dart';
import 'package:fincopilot/features/accounts/domain/bank_data_models.dart';

final bankDataRepositoryProvider = Provider<BankDataRepository>((ref) {
  return BankDataRepository(ref.read(apiClientProvider));
});

final accountsProvider = FutureProvider.autoDispose<List<Account>>(
  (ref) => ref.read(bankDataRepositoryProvider).listAccounts(),
  retry: (_, _) => null,
);

final cardsProvider = FutureProvider.autoDispose<List<PaymentCard>>(
  (ref) => ref.read(bankDataRepositoryProvider).listCards(),
  retry: (_, _) => null,
);

/// `GET /accounts`, `GET /cards` — yerel veritabanından, bankaya gitmeden.
class BankDataRepository {
  BankDataRepository(this._api);

  final ApiClient _api;

  Future<List<Account>> listAccounts() => apiCall(() async {
    final res = await _api.get<List<dynamic>>(ApiConstants.accounts);
    return res.data!
        .map((e) => Account.fromJson(e as Map<String, dynamic>))
        .toList();
  });

  Future<List<PaymentCard>> listCards() => apiCall(() async {
    final res = await _api.get<List<dynamic>>(ApiConstants.cards);
    return res.data!
        .map((e) => PaymentCard.fromJson(e as Map<String, dynamic>))
        .toList();
  });
}
