import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fincopilot/core/api/api_exception.dart';
import 'package:fincopilot/core/storage/secure_storage.dart';
import 'package:fincopilot/features/consent/data/consent_repository.dart';

final gkdReturnHandlerProvider = Provider<GkdReturnHandler>((ref) {
  return GkdReturnHandler(
    ref.read(consentRepositoryProvider),
    ref.read(secureStorageProvider),
  );
});

sealed class GkdReturnResult {
  const GkdReturnResult();
}

/// Callback işlendi (ya da daha önce işlenmişti); ilerleme ekranına geç.
class GkdReturnDone extends GkdReturnResult {
  const GkdReturnDone(this.consentId);
  final String consentId;
}

/// Bu dönüşü bekleyen bir bağlantı yok ya da parametreler eksik.
class GkdReturnUnknown extends GkdReturnResult {
  const GkdReturnUnknown();
}

class GkdReturnFailed extends GkdReturnResult {
  const GkdReturnFailed(this.message, {required this.canRetry});
  final String message;

  /// Ağ hatası gibi geçici durumlar: `drmKod` henüz tüketilmedi.
  final bool canRetry;
}

/// Banka dönüşünü (`rizaNo`, `drmKod`, `yetKod?`) `POST /consents/{id}/callback`'e
/// iletir. Dönüş hem `app_links` hem router üzerinden gelebilir; `drmKod` tek
/// kullanımlık olduğu için aynı dönüş bir kez işlenir.
class GkdReturnHandler {
  GkdReturnHandler(this._repo, this._storage);

  final ConsentRepository _repo;
  final SecureStorageService _storage;
  final _byDrmKod = <String, Future<GkdReturnResult>>{};

  Future<GkdReturnResult> handle(Map<String, String> params) {
    final drmKod = params['drmKod'];
    if (drmKod == null || drmKod.isEmpty) {
      return Future.value(const GkdReturnUnknown());
    }
    return _byDrmKod[drmKod] ??= _process(params, drmKod).then((result) {
      if (result is GkdReturnFailed && result.canRetry) {
        _byDrmKod.remove(drmKod);
      }
      return result;
    });
  }

  Future<GkdReturnResult> _process(
    Map<String, String> params,
    String drmKod,
  ) async {
    final rizaNo = params['rizaNo'];
    final consentId = await _storage.getPendingConsent();
    if (rizaNo == null || consentId == null) return const GkdReturnUnknown();

    try {
      await _repo.completeGkd(
        consentId,
        rizaNo: rizaNo,
        drmKod: drmKod,
        yetKod: params['yetKod'],
      );
    } on ApiException catch (e) {
      switch (e.code) {
        case 'consent_not_pending':
          break; // zaten işlenmiş: durumu ilerleme ekranı gösterir
        case 'drm_kod_invalid' || 'consent_not_found':
          await _storage.setPendingConsent(null);
          return GkdReturnFailed(e.message, canRetry: false);
        default:
          return GkdReturnFailed(
            e.message,
            canRetry: e.statusCode == null || e.statusCode! >= 500,
          );
      }
    }
    await _storage.setPendingConsent(null);
    return GkdReturnDone(consentId);
  }
}
