import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fincopilot/core/api/api_call.dart';
import 'package:fincopilot/core/api/api_client.dart';
import 'package:fincopilot/core/constants/api_constants.dart';
import 'package:fincopilot/features/consent/domain/consent_models.dart';

final consentRepositoryProvider = Provider<ConsentRepository>((ref) {
  return ConsentRepository(ref.read(apiClientProvider));
});

/// Bağlanabilir bankalar. Hata durumunda otomatik yeniden deneme yok;
/// ekran hata + "Tekrar dene" gösterir.
final banksProvider = FutureProvider.autoDispose<List<Bank>>(
  (ref) => ref.read(consentRepositoryProvider).listBanks(),
  retry: (_, _) => null,
);

/// Kullanıcının banka bağlantıları (en yeni önce).
final consentsProvider = FutureProvider.autoDispose<List<Consent>>(
  (ref) => ref.read(consentRepositoryProvider).listConsents(),
  retry: (_, _) => null,
);

/// `/banks`, `/me/tckn`, `/consents*`. Hatalar `ApiException` (bkz. `code`).
class ConsentRepository {
  ConsentRepository(this._api);

  final ApiClient _api;

  Future<List<Bank>> listBanks() => apiCall(() async {
    final res = await _api.get<List<dynamic>>(ApiConstants.banks);
    return res.data!
        .map((e) => Bank.fromJson(e as Map<String, dynamic>))
        .toList();
  });

  /// Bir kez; ilk banka bağlamadan önce. `tckn_already_set`, `tckn_in_use`.
  Future<void> setTckn(String tckn) => apiCall(() async {
    await _api.put<void>(ApiConstants.meTckn, data: {'tckn': tckn});
  });

  /// `tckn_required`, `bank_not_found`, `consent_already_active`,
  /// `decoupled_not_supported`, `bank_error`.
  Future<ConsentStart> createConsent(String hhsKod, GkdMethod method) =>
      apiCall(() async {
        final res = await _api.post<Map<String, dynamic>>(
          ApiConstants.consents,
          data: {'hhsKod': hhsKod, 'gkdYontem': method.code},
        );
        return ConsentStart.fromJson(res.data!);
      });

  /// Bankadan deep link ile dönen parametreleri aynen iletir.
  /// `consent_not_pending`, `drm_kod_invalid`.
  Future<Consent> completeGkd(
    String consentId, {
    required String rizaNo,
    required String drmKod,
    String? yetKod,
  }) => apiCall(() async {
    final res = await _api.post<Map<String, dynamic>>(
      ApiConstants.consentCallback(consentId),
      data: {
        'rizaNo': rizaNo,
        'drmKod': drmKod,
        if (yetKod != null && yetKod.isNotEmpty) 'yetKod': yetKod,
      },
    );
    return Consent.fromJson(res.data!);
  });

  /// Durum HHS'den tazelenir; ayrık GKD burada da tamamlanır.
  Future<Consent> getConsent(String consentId) => apiCall(() async {
    final res = await _api.get<Map<String, dynamic>>(
      ApiConstants.consent(consentId),
    );
    return Consent.fromJson(res.data!);
  });

  Future<List<Consent>> listConsents() => apiCall(() async {
    final res = await _api.get<List<dynamic>>(ApiConstants.consents);
    return res.data!
        .map((e) => Consent.fromJson(e as Map<String, dynamic>))
        .toList();
  });

  Future<void> revoke(String consentId) => apiCall(() async {
    await _api.delete<void>(ApiConstants.consent(consentId));
  });
}
