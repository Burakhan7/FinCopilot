import 'dart:convert';
import 'dart:typed_data';

import 'package:dio/dio.dart';

/// `/banks`, `/me/tckn`, `/consents*`, `/accounts`, `/cards` davranışının küçük
/// taklidi (CreateConsent.cs, CompleteGkd.cs, ConsentQueries.cs, BankDataQueries.cs).
class FakeConsentBackend implements HttpClientAdapter {
  bool hasTckn = false;

  /// Ayrık GKD (A): bu kadar GET'ten sonra kullanıcı bankada onaylamış olur.
  int decoupledApprovesAfterPolls = 1;

  /// `GET /accounts` / `GET /cards` yanıtları (AccountDto / CardDto JSON'u).
  List<Map<String, dynamic>> accounts = [];
  List<Map<String, dynamic>> cards = [];
  bool accountsError = false;

  final consents = <String, Map<String, dynamic>>{};
  final drmKods = <String, String>{}; // consentId → drmKod
  final calls = <String>[];
  final _polls = <String, int>{};
  int _seq = 0;

  @override
  Future<ResponseBody> fetch(
    RequestOptions o,
    Stream<Uint8List>? requestStream,
    Future<void>? cancelFuture,
  ) async {
    calls.add('${o.method} ${o.path}');
    final body = Map<String, dynamic>.from(o.data as Map? ?? {});
    final parts = o.path.split('/').where((p) => p.isNotEmpty).toList();

    switch ((o.method, parts)) {
      case ('GET', ['accounts']):
        if (accountsError) return _problem(502, 'bank_error');
        return _json(200, accounts);

      case ('GET', ['cards']):
        return _json(200, cards);

      case ('GET', ['banks']):
        return _json(200, [
          {'hhsKod': '9001', 'name': 'Anadolu Bank', 'logoUrl': null},
          {'hhsKod': '9002', 'name': 'Ege Bank', 'logoUrl': null},
        ]);

      case ('PUT', ['me', 'tckn']):
        if (hasTckn) return _problem(409, 'tckn_already_set');
        hasTckn = true;
        return ResponseBody.fromString('', 204);

      case ('POST', ['consents']):
        if (!hasTckn) return _problem(409, 'tckn_required');
        final n = ++_seq;
        final id = 'c-$n';
        final yontem = body['gkdYontem'] as String;
        consents[id] = {
          'id': id,
          'hhsKod': body['hhsKod'],
          'bankName': body['hhsKod'] == '9001' ? 'Anadolu Bank' : 'Ege Bank',
          'rizaNo': 'R-$n',
          'rizaDrm': 'B',
          'durum': 'Banka onayı bekleniyor',
          'gkdYontem': yontem,
          'rizaIptDtyKod': null,
          'iptalNedeni': null,
          'izinTurleri': ['01', '02'],
          'erisimIzniSonTrh': '2027-06-01T00:00:00Z',
          'createdAt': '2026-12-03T10:00:00Z',
          'updatedAt': '2026-12-03T10:00:00Z',
          'lastSync': null,
        };
        if (yontem == 'A') {
          return _json(201, {
            'consentId': id,
            'gkdYontem': 'A',
            'gkdUrl': null,
          });
        }
        drmKods[id] = 'D-$n';
        return _json(201, {
          'consentId': id,
          'gkdYontem': 'Y',
          'gkdUrl': 'http://localhost:8090/gkd/R-$n?drmKod=D-$n',
        });

      case ('POST', ['consents', final id, 'callback']):
        final c = consents[id];
        if (c == null) return _problem(404, 'consent_not_found');
        if (c['rizaDrm'] != 'B' || !drmKods.containsKey(id)) {
          return _problem(409, 'consent_not_pending');
        }
        if (body['rizaNo'] != c['rizaNo'] || body['drmKod'] != drmKods[id]) {
          return _problem(400, 'drm_kod_invalid');
        }
        drmKods.remove(id);
        if (body['yetKod'] == null) {
          _end(c, '08', 'Bankaya girilen TCKN uyuşmadı');
        } else {
          _connect(c);
        }
        return _json(200, _dto(c));

      case ('GET', ['consents', final id]):
        final c = consents[id];
        if (c == null) return _problem(404, 'consent_not_found');
        final polls = _polls[id] = (_polls[id] ?? 0) + 1;
        _advance(c, polls);
        return _json(200, _dto(c));

      case ('GET', ['consents']):
        return _json(200, consents.values.map(_dto).toList().reversed.toList());

      case ('DELETE', ['consents', final id]):
        final c = consents[id];
        if (c == null) return _problem(404, 'consent_not_found');
        _end(c, '03', 'Uygulama üzerinden iptal edildi');
        return ResponseBody.fromString('', 204);
    }
    return _problem(404, 'not_found');
  }

  /// Ayrık GKD onayı ve ilk yüklemenin bitişi.
  void _advance(Map<String, dynamic> c, int polls) {
    if (c['rizaDrm'] == 'B' &&
        c['gkdYontem'] == 'A' &&
        polls > decoupledApprovesAfterPolls) {
      _connect(c);
    } else if (c['rizaDrm'] == 'K' &&
        (c['lastSync'] as Map?)?['status'] == 'running') {
      c['lastSync'] = {
        'kind': 'backfill',
        'status': 'succeeded',
        'startedAt': '2026-12-03T10:01:00Z',
        'finishedAt': '2026-12-03T10:02:00Z',
      };
    }
  }

  void _connect(Map<String, dynamic> c) {
    c['rizaDrm'] = 'K';
    c['durum'] = 'Bağlı';
    c['lastSync'] = {
      'kind': 'backfill',
      'status': 'running',
      'startedAt': '2026-12-03T10:01:00Z',
      'finishedAt': null,
    };
  }

  void _end(Map<String, dynamic> c, String kod, String neden) {
    c['rizaDrm'] = 'I';
    c['durum'] = 'İptal edildi';
    c['rizaIptDtyKod'] = kod;
    c['iptalNedeni'] = neden;
  }

  Map<String, dynamic> _dto(Map<String, dynamic> c) =>
      Map.of(c)..remove('rizaNo');

  int count(String call) => calls.where((c) => c == call).length;

  static ResponseBody _problem(int status, String code) => _json(status, {
    'status': status,
    'title': 'backend: $code',
    'code': code,
  });

  static ResponseBody _json(int status, Object body) => ResponseBody.fromString(
    jsonEncode(body),
    status,
    headers: {
      Headers.contentTypeHeader: [Headers.jsonContentType],
    },
  );

  @override
  void close({bool force = false}) {}
}
