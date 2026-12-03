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

  /// TASLAK uçlar (§12: /transactions, /categories, /dashboard/overview).
  /// false = gerçek backend gibi gövdesiz 404.
  bool draftEndpoints = false;
  List<Map<String, dynamic>> transactions = [];
  Map<String, dynamic>? overview;
  Map<String, dynamic>? safeToSpend;

  /// "METOT /yol" → (gövde, sorgu) → JSON yanıt. Diğer taslak uçlar için.
  final handlers =
      <
        String,
        Object? Function(Map<String, dynamic> body, Map<String, dynamic> query)
      >{};

  /// Yukarıdaki `switch`'te kendi taklidi olan taslak uçlar.
  static const _builtInDraft = {'transactions', 'categories', 'dashboard'};
  final txQueries = <Map<String, dynamic>>[];
  final categoryUpdates = <Map<String, dynamic>>[];

  static const categoryList = [
    {'id': 1, 'slug': 'market', 'name': 'Market', 'isIncome': false},
    {'id': 2, 'slug': 'yeme-icme', 'name': 'Yeme-İçme', 'isIncome': false},
    {'id': 11, 'slug': 'maas', 'name': 'Maaş', 'isIncome': true},
    {'id': 14, 'slug': 'diger', 'name': 'Diğer', 'isIncome': false},
  ];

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

    final draft =
        parts.isNotEmpty &&
        (const {
              'transactions',
              'categories',
              'dashboard',
              'subscriptions',
              'simulations',
              'alerts',
            }.contains(parts.first) ||
            (parts.first == 'cards' && parts.length > 1));
    if (draft && !draftEndpoints) return ResponseBody.fromString('', 404);

    // Taslak uçlar için test başına yanıt: "METOT /yol" → JSON (null = 204).
    final handler = handlers['${o.method} ${o.path}'];
    if (handler != null) {
      final out = handler(body, o.queryParameters);
      return out == null ? ResponseBody.fromString('', 204) : _json(200, out);
    }
    if (draft && !_builtInDraft.contains(parts.first)) {
      return ResponseBody.fromString('', 404);
    }

    switch ((o.method, parts)) {
      case ('GET', ['transactions']):
        return _listTransactions(o.queryParameters);

      case ('GET', ['categories']):
        return _json(200, categoryList);

      case ('PUT', ['transactions', final id, 'category']):
        final tx = transactions.where((t) => t['id'] == id).firstOrNull;
        if (tx == null) return _problem(404, 'transaction_not_found');
        final cat = categoryList
            .where((c) => c['id'] == body['categoryId'])
            .firstOrNull;
        if (cat == null) return _problem(400, 'category_not_found');
        categoryUpdates.add({'id': id, ...body});
        tx['category'] = {
          'id': cat['id'],
          'slug': cat['slug'],
          'name': cat['name'],
        };
        tx['categorySource'] = 'user';
        return _json(200, tx);

      case ('GET', ['dashboard', 'overview']):
        return overview == null
            ? ResponseBody.fromString('', 404)
            : _json(200, overview!);

      case ('GET', ['dashboard', 'safe-to-spend']):
        return safeToSpend == null
            ? ResponseBody.fromString('', 404)
            : _json(200, safeToSpend!);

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
    // Taklidi olmayan taslak uç = backend'de henüz yok (gövdesiz 404).
    return draft
        ? ResponseBody.fromString('', 404)
        : _problem(404, 'not_found');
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

  /// Filtre + cursor (= başlangıç indeksi) ile sayfalama.
  ResponseBody _listTransactions(Map<String, dynamic> q) {
    txQueries.add(Map.of(q));
    bool keep(Map<String, dynamic> t) {
      final day = (t['occurredAt'] as String).substring(0, 10);
      final text = '${t['description']} ${t['merchantName'] ?? ''}'
          .toLowerCase();
      return (q['sourceId'] == null || t['sourceId'] == q['sourceId']) &&
          (q['categoryId'] == null ||
              (t['category'] as Map?)?['id'] == q['categoryId']) &&
          (q['q'] == null || text.contains((q['q'] as String).toLowerCase())) &&
          (q['from'] == null || day.compareTo(q['from'] as String) >= 0) &&
          (q['to'] == null || day.compareTo(q['to'] as String) <= 0);
    }

    final all = transactions.where(keep).toList();
    final start = int.parse(q['cursor'] as String? ?? '0');
    final limit = q['limit'] as int? ?? 50;
    final end = (start + limit).clamp(0, all.length);
    return _json(200, {
      'items': all.sublist(start, end),
      'nextCursor': end < all.length ? '$end' : null,
    });
  }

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
