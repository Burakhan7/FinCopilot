/// Backend `BankDto`, `ConsentDto`, `LastSyncDto`, `CreateConsentResult`.
library;

class Bank {
  const Bank({required this.hhsKod, required this.name, this.logoUrl});

  factory Bank.fromJson(Map<String, dynamic> json) => Bank(
    hhsKod: json['hhsKod'] as String,
    name: json['name'] as String,
    logoUrl: json['logoUrl'] as String?,
  );

  final String hhsKod;
  final String name;
  final String? logoUrl;
}

/// GKD (güçlü kimlik doğrulama) yöntemi.
enum GkdMethod {
  /// Y: banka sayfası açılır, banka deep link ile uygulamaya döner.
  redirect('Y'),

  /// A (ayrık): kullanıcı bankanın kendi uygulamasında onaylar.
  decoupled('A');

  const GkdMethod(this.code);
  final String code;
}

/// Bir bağlantının son senkron işi. `kind`: backfill | scheduled | event,
/// `status`: running | succeeded | failed | quota | revoked.
class LastSync {
  const LastSync({
    required this.kind,
    required this.status,
    required this.startedAt,
    this.finishedAt,
  });

  factory LastSync.fromJson(Map<String, dynamic> json) => LastSync(
    kind: json['kind'] as String,
    status: json['status'] as String,
    startedAt: DateTime.parse(json['startedAt'] as String),
    finishedAt: json['finishedAt'] == null
        ? null
        : DateTime.parse(json['finishedAt'] as String),
  );

  final String kind;
  final String status;
  final DateTime startedAt;
  final DateTime? finishedAt;
}

/// Kullanıcıya gösterilecek bağlantı aşaması.
enum ConsentPhase {
  /// Rıza B (yetki bekleniyor) veya Y (bankada onaylandı, token alınmadı).
  awaitingBank,

  /// Bağlandı (K), ilk yükleme sürüyor ya da henüz başlamadı.
  loadingData,

  /// Bağlandı ve son senkron başarılı.
  ready,

  /// Bağlandı ama son senkron başarısız/kotaya takıldı; Worker tekrar deneyecek.
  dataDelayed,

  /// İptal (I) veya süresi doldu (S).
  ended,
}

class Consent {
  const Consent({
    required this.id,
    required this.hhsKod,
    required this.bankName,
    required this.rizaDrm,
    required this.durum,
    required this.gkdYontem,
    this.iptalNedeni,
    this.erisimIzniSonTrh,
    this.lastSync,
  });

  factory Consent.fromJson(Map<String, dynamic> json) => Consent(
    id: json['id'] as String,
    hhsKod: json['hhsKod'] as String,
    bankName: json['bankName'] as String,
    rizaDrm: json['rizaDrm'] as String,
    durum: json['durum'] as String,
    gkdYontem: json['gkdYontem'] as String,
    iptalNedeni: json['iptalNedeni'] as String?,
    erisimIzniSonTrh: json['erisimIzniSonTrh'] == null
        ? null
        : DateTime.parse(json['erisimIzniSonTrh'] as String),
    lastSync: json['lastSync'] == null
        ? null
        : LastSync.fromJson(json['lastSync'] as Map<String, dynamic>),
  );

  final String id;
  final String hhsKod;
  final String bankName;

  /// B, Y, K, S, I
  final String rizaDrm;

  /// Backend'in Türkçe açıklaması ("Bağlı", "Banka onayı bekleniyor"…).
  final String durum;
  final String gkdYontem;
  final String? iptalNedeni;
  final DateTime? erisimIzniSonTrh;
  final LastSync? lastSync;

  bool get isDecoupled => gkdYontem == GkdMethod.decoupled.code;

  ConsentPhase get phase => switch (rizaDrm) {
    'B' || 'Y' => ConsentPhase.awaitingBank,
    'K' => switch (lastSync?.status) {
      null || 'running' => ConsentPhase.loadingData,
      'succeeded' => ConsentPhase.ready,
      _ => ConsentPhase.dataDelayed,
    },
    _ => ConsentPhase.ended,
  };
}

/// `POST /consents` yanıtı. [gkdUrl] sadece yönlendirmeli (Y) akışta dolu.
class ConsentStart {
  const ConsentStart({
    required this.consentId,
    required this.gkdYontem,
    this.gkdUrl,
  });

  factory ConsentStart.fromJson(Map<String, dynamic> json) => ConsentStart(
    consentId: json['consentId'] as String,
    gkdYontem: json['gkdYontem'] as String,
    gkdUrl: json['gkdUrl'] as String?,
  );

  final String consentId;
  final String gkdYontem;
  final String? gkdUrl;
}
