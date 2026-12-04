import 'package:flutter/foundation.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fincopilot/core/api/api_client.dart';
import 'package:fincopilot/core/api/api_exception.dart';
import 'package:fincopilot/core/api/auth_interceptor.dart';
import 'package:fincopilot/core/constants/api_constants.dart';
import 'package:fincopilot/core/storage/secure_storage.dart';

/// SMS kodu neden istendi.
enum OtpPurpose { signIn, resetPin, changeTckn }

/// Giriş akışı boyunca ekranlar arasında taşınan bilgi: telefon → SMS kodu (bilet) → PIN.
class PendingSignIn {
  String? phone;
  String? challengeId;
  OtpPurpose purpose = OtpPurpose.signIn;

  /// SMS kodu doğrulanınca backend'in verdiği tek kullanımlık bilet (10 dk).
  String? verificationToken;

  /// Telefon kayıtlı mı (bilet ile birlikte öğrenilir).
  bool registered = false;

  void clear() {
    challengeId = null;
    verificationToken = null;
    registered = false;
    purpose = OtpPurpose.signIn;
  }
}

final pendingSignInProvider = Provider<PendingSignIn>((ref) => PendingSignIn());

final authRepositoryProvider = Provider<AuthRepository>(
  (ref) => AuthRepository(
    ref.read(apiClientProvider),
    ref.read(secureStorageProvider),
    ref.read(pendingSignInProvider),
    ref.read(sessionEventsProvider),
  ),
);

/// 111111, 123456, 654321 gibi kolay PIN'ler (backend AuthValidationRules.IsWeakPin ile aynı).
bool isWeakPin(String pin) {
  if (pin.length < 2) return false;
  var allSame = true, ascending = true, descending = true;
  for (var i = 1; i < pin.length; i++) {
    final diff = pin.codeUnitAt(i) - pin.codeUnitAt(i - 1);
    allSame &= diff == 0;
    ascending &= diff == 1;
    descending &= diff == -1;
  }
  return allSame || ascending || descending;
}

/// Hata kodları (ApiException.code): otp_invalid, verification_invalid, invalid_credentials, invalid_pin,
/// account_locked, invalid_refresh_token, device_verification_required, user_not_found, flow_incomplete.
class AuthRepository {
  AuthRepository(this._api, this._storage, this._pending, this._session);

  final ApiClient _api;
  final SecureStorageService _storage;
  final PendingSignIn _pending;
  final SessionEvents _session;

  /// POST /auth/otp → SMS kodu gönderilir.
  Future<void> requestOtp(
    String phone, {
    OtpPurpose purpose = OtpPurpose.signIn,
  }) async {
    final data = await _post(ApiConstants.otp, {'phone': phone});
    _pending
      ..clear()
      ..phone = phone
      ..purpose = purpose
      ..challengeId = data['challengeId'] as String;
  }

  /// POST /auth/otp/verify → kod doğruysa bilet alınır. Telefonun kayıtlı olup olmadığını döndürür.
  Future<bool> verifyOtp(String code) async {
    final phone = _pending.phone, challengeId = _pending.challengeId;
    if (phone == null || challengeId == null) throw _incomplete;

    final data = await _post(ApiConstants.otpVerify, {
      'phone': phone,
      'challengeId': challengeId,
      'code': code,
    });
    _pending
      ..challengeId = null
      ..verificationToken = data['verificationToken'] as String
      ..registered = data['registered'] as bool;
    return _pending.registered;
  }

  /// Oturum içi hassas işlemler (TCKN değişikliği) için: kodu doğrular, bileti döndürür.
  Future<String> verifyOtpForTicket(String code) async {
    await verifyOtp(code);
    final ticket = _pending.verificationToken!;
    _pending.clear();
    return ticket;
  }

  /// Yeni kullanıcı: bilet + PIN ile kayıt.
  Future<void> register(String pin) => _withTicket(
    (phone, ticket) async => _post(ApiConstants.register, {
      'phone': phone,
      'verificationToken': ticket,
      'pin': pin,
      ...await _device(),
    }),
  );

  /// Kayıtlı kullanıcı (yeni cihaz ya da oturumu kapanmış cihaz): bilet + PIN ile giriş.
  Future<void> login(String pin) => _withTicket(
    (phone, ticket) async => _post(ApiConstants.login, {
      'phone': phone,
      'pin': pin,
      'verificationToken': ticket,
      ...await _device(),
    }),
  );

  /// PIN'imi unuttum: bilet + yeni PIN. Diğer cihazlardaki oturumlar kapanır.
  Future<void> resetPin(String newPin) => _withTicket(
    (phone, ticket) async => _post(ApiConstants.pinReset, {
      'phone': phone,
      'verificationToken': ticket,
      'newPin': newPin,
      ...await _device(),
    }),
  );

  /// Uygulama kilidi: cihazdaki oturum + PIN. Oturum backend'de bitmişse token'lar silinir.
  Future<void> unlock(String pin) async {
    final refreshToken = await _storage.getRefreshToken();
    if (refreshToken == null) throw _incomplete;
    try {
      await _saveSession(
        await _post(ApiConstants.unlock, {
          'refreshToken': refreshToken,
          'pin': pin,
          'deviceId': await _storage.getOrCreateDeviceId(),
        }),
      );
    } on ApiException catch (e) {
      if (e.code == 'invalid_refresh_token') await signOutLocally();
      rethrow;
    }
  }

  /// Kayıtlı telefon (PIN'imi unuttum, kilit ekranı için).
  Future<String?> savedPhone() async =>
      _pending.phone ?? await _storage.getPhone();

  /// Çıkış yap: POST /auth/logout ile bu oturum sunucuda kapanır, cihazdan oturum ve telefon silinir.
  /// Sunucuya ulaşılamasa da cihazdaki çıkış yapılır (refresh token zaten silinir, 30 günde kendiliğinden düşer).
  Future<void> signOut() async {
    try {
      await _api.post<void>(ApiConstants.logout);
    } catch (e) {
      debugPrint('Çıkış sunucuya iletilemedi: $e');
    }
    await _storage.clearUser();
    _pending
      ..clear()
      ..phone = null;
    _session.expired();
  }

  /// Bu cihazdaki oturumu siler (başka numarayla giriş, oturum bitişi).
  Future<void> signOutLocally() async {
    await _storage.clearAuth();
    _session.expired();
  }

  /// Backend bileti sadece işlem başarılı olursa harcar; yanlış PIN vb. hatalarda kullanıcı tekrar deneyebilir.
  Future<void> _withTicket(
    Future<Map<String, dynamic>> Function(String phone, String ticket) call,
  ) async {
    final phone = _pending.phone, ticket = _pending.verificationToken;
    if (phone == null || ticket == null) throw _incomplete;
    try {
      await _saveSession(await call(phone, ticket));
    } on ApiException catch (e) {
      if (e.code == 'verification_invalid') _pending.verificationToken = null;
      rethrow;
    }
    await _storage.setPhone(phone);
    _pending.clear();
  }

  Future<void> _saveSession(Map<String, dynamic> tokens) async {
    await _storage.setAccessToken(tokens['accessToken'] as String);
    await _storage.setRefreshToken(tokens['refreshToken'] as String);
    _session.unlocked();
  }

  Future<Map<String, String>> _device() async => {
    'deviceId': await _storage.getOrCreateDeviceId(),
    'platform': kIsWeb
        ? 'web'
        : (defaultTargetPlatform == TargetPlatform.iOS ? 'ios' : 'android'),
  };

  Future<Map<String, dynamic>> _post(
    String path,
    Map<String, dynamic> body,
  ) async {
    try {
      return (await _api.post<Map<String, dynamic>>(path, data: body)).data!;
    } catch (e) {
      throw ApiException.from(e);
    }
  }

  static const _incomplete = ApiException(
    message: 'Oturum adımları eksik. Baştan başla.',
    code: 'flow_incomplete',
  );
}
