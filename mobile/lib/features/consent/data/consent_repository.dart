import 'package:flutter/foundation.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fincopilot/core/api/api_client.dart';
import 'package:fincopilot/core/api/api_exception.dart';
import 'package:fincopilot/core/constants/api_constants.dart';
import 'package:fincopilot/core/constants/app_constants.dart';

class Bank {
  const Bank({required this.hhsKod, required this.name});

  factory Bank.fromJson(Map<String, dynamic> j) =>
      Bank(hhsKod: j['hhsKod'] as String, name: j['name'] as String);

  final String hhsKod;
  final String name;
}

/// Backend ConsentDto'nun mobilde kullanılan alanları.
class Consent {
  const Consent({
    required this.id,
    required this.bankName,
    required this.rizaDrm,
    required this.durum,
    this.iptalNedeni,
    this.iptalKodu,
    this.lastSyncKind,
    this.lastSyncStatus,
  });

  factory Consent.fromJson(Map<String, dynamic> j) {
    final sync = j['lastSync'] as Map<String, dynamic>?;
    return Consent(
      id: j['id'] as String,
      bankName: j['bankName'] as String,
      rizaDrm: j['rizaDrm'] as String,
      durum: j['durum'] as String,
      iptalNedeni: j['iptalNedeni'] as String?,
      iptalKodu: j['rizaIptDtyKod'] as String?,
      lastSyncKind: sync?['kind'] as String?,
      lastSyncStatus: sync?['status'] as String?,
    );
  }

  final String id;
  final String bankName;

  /// ÖHVPS rıza durumu: B bekliyor, Y onaylandı, K bağlı, S süresi doldu, I iptal.
  final String rizaDrm;
  final String durum;
  final String? iptalNedeni;

  /// ÖHVPS iptal detay kodu; 08 = bankadaki kimlik numarası rızadakiyle uyuşmadı.
  final String? iptalKodu;
  final String? lastSyncKind;
  final String? lastSyncStatus;

  bool get isConnected => rizaDrm == 'K';

  /// Banka, girilen TCKN'yi rızadakiyle eşleştiremedi: kullanıcı numarasını düzeltmeli.
  bool get tcknMismatch => rizaDrm == 'I' && iptalKodu == '08';

  /// İlk yükleme bitti mi (başarılı veya değil).
  bool get initialLoadFinished =>
      lastSyncKind == 'backfill' &&
      (lastSyncStatus == 'succeeded' || lastSyncStatus == 'failed');

  /// Kullanıcı yenilemesi (POST /sync) bitti mi (sonucu ne olursa olsun).
  bool get refreshFinished =>
      lastSyncKind == 'user_refresh' && lastSyncStatus != 'running';
}

class Account {
  const Account({
    required this.bankName,
    required this.name,
    required this.hspNoMasked,
    required this.paraBirimi,
    this.bakiye,
    this.kmhKullanilan,
  });

  factory Account.fromJson(Map<String, dynamic> j) {
    final b = j['balance'] as Map<String, dynamic>?;
    return Account(
      bankName: j['bankName'] as String,
      name: j['name'] as String? ?? 'Hesap',
      hspNoMasked: j['hspNoMasked'] as String? ?? '',
      paraBirimi: j['paraBirimi'] as String,
      bakiye: (b?['bkyTtr'] as num?)?.toDouble(),
      kmhKullanilan: (b?['kulKrdTtr'] as num?)?.toDouble(),
    );
  }

  final String bankName;
  final String name;
  final String hspNoMasked;
  final String paraBirimi;
  final double? bakiye;
  final double? kmhKullanilan;
}

class BankCard {
  const BankCard({
    required this.bankName,
    required this.name,
    required this.sonNo,
    required this.isCredit,
    this.donemBorcu,
    this.sonOdemeTarihi,
  });

  factory BankCard.fromJson(Map<String, dynamic> j) {
    final s = j['lastStatement'] as Map<String, dynamic>?;
    return BankCard(
      bankName: j['bankName'] as String,
      name: j['name'] as String? ?? 'Kart',
      sonNo: j['sonNo'] as String? ?? '',
      isCredit: j['kartTipi'] == 'K',
      donemBorcu: (s?['periodDebt'] as num?)?.toDouble(),
      sonOdemeTarihi: s?['dueDate'] as String?,
    );
  }

  final String bankName;
  final String name;
  final String sonNo;
  final bool isCredit;
  final double? donemBorcu;
  final String? sonOdemeTarihi;
}

/// GET /me'nin banka bağlamada kullanılan alanları.
class Me {
  const Me({required this.hasTckn, this.tcknMasked});

  factory Me.fromJson(Map<String, dynamic> j) =>
      Me(hasTckn: j['hasTckn'] as bool, tcknMasked: j['tcknMasked'] as String?);

  final bool hasTckn;

  /// İlk 3 ve son 2 hane: 100******14.
  final String? tcknMasked;
}

final meProvider = FutureProvider.autoDispose<Me>(
  (ref) => ref.read(consentRepositoryProvider).me(),
);

final consentRepositoryProvider = Provider<ConsentRepository>(
  (ref) => ConsentRepository(ref.read(apiClientProvider)),
);

final banksProvider = FutureProvider.autoDispose<List<Bank>>(
  (ref) => ref.read(consentRepositoryProvider).banks(),
);

final accountsProvider = FutureProvider.autoDispose<List<Account>>(
  (ref) => ref.read(consentRepositoryProvider).accounts(),
);

final cardsProvider = FutureProvider.autoDispose<List<BankCard>>(
  (ref) => ref.read(consentRepositoryProvider).cards(),
);

/// Ana sayfa açılınca / aşağı çekilince: bankaları kullanıcı tetikli yeniler, bitince ekran verilerini tazeler.
/// Kaç bankanın yenilendiğini döndürür. Worker kapalıyken oluşan veri boşluklarını da bu kapatır (backend: POST /sync).
final bankRefreshProvider = FutureProvider.autoDispose<int>((ref) async {
  final repo = ref.read(consentRepositoryProvider);
  final queued = await repo.requestRefresh();
  if (queued.isEmpty) return 0;
  await repo.waitForRefresh(queued);
  return queued.length;
});

class ConsentRepository {
  ConsentRepository(this._api);

  final ApiClient _api;

  /// Web'de banka, kullanıcıyı bu uygulamanın /gkd-donus sayfasına döndürür (backend izin listesinde olmalı).
  /// Mobilde backend varsayılanı (fincopilot://gkd-donus deep link) kullanılır.
  static String? get redirectUri =>
      kIsWeb ? '${Uri.base.origin}/#/${AppConstants.deepLinkHost}' : null;

  Future<List<Bank>> banks() => _list(ApiConstants.banks, Bank.fromJson);

  Future<List<Account>> accounts() =>
      _list(ApiConstants.accounts, Account.fromJson);

  Future<List<BankCard>> cards() =>
      _list(ApiConstants.cards, BankCard.fromJson);

  Future<Me> me() => _call(
    () async => Me.fromJson(
      (await _api.get<Map<String, dynamic>>(ApiConstants.me)).data!,
    ),
  );

  Future<bool> hasTckn() async => (await me()).hasTckn;

  Future<void> setTckn(String tckn) =>
      _call(() => _api.put<void>(ApiConstants.tckn, data: {'tckn': tckn}));

  /// Kayıtlı TCKN'yi düzeltir: SMS bileti + PIN; onaylı banka bağlantısı varken backend reddeder
  /// (tckn_change_blocked). Bekleyen bağlantılar bankada iptal edilir.
  Future<void> changeTckn(
    String tckn, {
    required String pin,
    required String verificationToken,
  }) => _call(
    () => _api.put<void>(
      ApiConstants.tckn,
      data: {'tckn': tckn, 'pin': pin, 'verificationToken': verificationToken},
    ),
  );

  /// Rıza açar; dönen gkdUrl'ye (banka sayfası) gidilir.
  Future<({String consentId, String gkdUrl})> create(String hhsKod) =>
      _call(() async {
        final data = (await _api.post<Map<String, dynamic>>(
          ApiConstants.consents,
          data: {
            'hhsKod': hhsKod,
            if (redirectUri != null) 'redirectUri': redirectUri,
          },
        )).data!;
        return (
          consentId: data['consentId'] as String,
          gkdUrl: data['gkdUrl'] as String,
        );
      });

  /// Bankanın dönüş parametrelerini backend'e iletir (yetKod varsa token alınır, durum K).
  Future<Consent> complete(String consentId, Map<String, String> bankParams) =>
      _call(
        () async => Consent.fromJson(
          (await _api.post<Map<String, dynamic>>(
            ApiConstants.consentCallback(consentId),
            data: {
              'rizaNo': bankParams['rizaNo'],
              'drmKod': bankParams['drmKod'],
              'yetKod': bankParams['yetKod'],
            },
          )).data!,
        ),
      );

  Future<Consent> get(String consentId) => _call(
    () async => Consent.fromJson(
      (await _api.get<Map<String, dynamic>>(
        ApiConstants.consent(consentId),
      )).data!,
    ),
  );

  /// Kullanıcı yenilemesi (POST /sync): bağlı bankalar son senkrondan bugüne arka planda güncellenir.
  /// Kuyruğa atılan bağlantıların kimliklerini döndürür (yakın zamanda yenilenmiş olanlar atlanır).
  Future<List<String>> requestRefresh() => _call(() async {
    final data = (await _api.post<Map<String, dynamic>>(
      ApiConstants.sync,
    )).data!;
    return (data['queued'] as List).cast<String>();
  });

  /// Kuyruğa atılan yenilemeler bitene kadar bekler (en fazla [timeout]); bitmese de döner, veri sonra gelir.
  Future<void> waitForRefresh(
    List<String> consentIds, {
    Duration timeout = const Duration(seconds: 45),
    Duration interval = const Duration(seconds: 2),
  }) async {
    final deadline = DateTime.now().add(timeout);
    final pending = {...consentIds};
    while (pending.isNotEmpty && DateTime.now().isBefore(deadline)) {
      await Future<void>.delayed(interval);
      for (final id in [...pending]) {
        final c = await get(id);
        if (!c.isConnected || c.refreshFinished) pending.remove(id);
      }
    }
  }

  Future<List<T>> _list<T>(String path, T Function(Map<String, dynamic>) map) =>
      _call(
        () async => ((await _api.get<List<dynamic>>(
          path,
        )).data!).cast<Map<String, dynamic>>().map(map).toList(),
      );

  static Future<T> _call<T>(Future<T> Function() f) async {
    try {
      return await f();
    } catch (e) {
      throw ApiException.from(e);
    }
  }
}
