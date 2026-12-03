import 'package:flutter/foundation.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fincopilot/core/api/api_client.dart';
import 'package:fincopilot/core/api/api_exception.dart';
import 'package:fincopilot/core/constants/api_constants.dart';
import 'package:fincopilot/core/storage/secure_storage.dart';

/// Giriş akışı boyunca ekranlar arasında taşınan bilgi: telefon → SMS kodu → PIN.
/// Backend'de ayrı "kodu doğrula" ucu yok; kod, PIN ile birlikte kayıt/giriş isteğinde doğrulanır.
class PendingSignIn {
  String? phone;
  String? challengeId;
  String? code;
}

final pendingSignInProvider = Provider<PendingSignIn>((ref) => PendingSignIn());

final authRepositoryProvider = Provider<AuthRepository>(
  (ref) => AuthRepository(
    ref.read(apiClientProvider),
    ref.read(secureStorageProvider),
    ref.read(pendingSignInProvider),
  ),
);

class AuthRepository {
  AuthRepository(this._api, this._storage, this._pending);

  final ApiClient _api;
  final SecureStorageService _storage;
  final PendingSignIn _pending;

  /// POST /auth/otp → SMS kodu gönderilir.
  Future<void> requestOtp(String phone) async {
    try {
      final res = await _api.post<Map<String, dynamic>>(
        ApiConstants.otp,
        data: {'phone': phone},
      );
      _pending
        ..phone = phone
        ..challengeId = res.data!['challengeId'] as String
        ..code = null;
    } catch (e) {
      throw ApiException.from(e);
    }
  }

  /// SMS kodu ve PIN ile oturum açar: yeni kullanıcıysa kayıt, telefon kayıtlıysa giriş.
  /// Hata kodları (ApiException.code): otp_invalid, invalid_credentials, account_locked, doğrulama hataları.
  Future<void> completeSignIn(String pin) async {
    final phone = _pending.phone,
        challengeId = _pending.challengeId,
        code = _pending.code;
    if (phone == null || challengeId == null || code == null) {
      throw const ApiException(
        message: 'Oturum adımları eksik. Baştan başla.',
        code: 'flow_incomplete',
      );
    }

    final device = {
      'deviceId': await _storage.getOrCreateDeviceId(),
      'platform': kIsWeb
          ? 'web'
          : (defaultTargetPlatform == TargetPlatform.iOS ? 'ios' : 'android'),
    };

    Map<String, dynamic> tokens;
    try {
      tokens = (await _api.post<Map<String, dynamic>>(
        ApiConstants.register,
        data: {
          'phone': phone,
          'challengeId': challengeId,
          'code': code,
          'pin': pin,
          ...device,
        },
      )).data!;
    } catch (e) {
      final error = ApiException.from(e);
      if (error.code != 'phone_already_registered') throw error;
      // Kayıtlı kullanıcı (yeni cihaz): aynı SMS kodu ve PIN ile giriş.
      try {
        tokens = (await _api.post<Map<String, dynamic>>(
          ApiConstants.login,
          data: {
            'phone': phone,
            'pin': pin,
            'challengeId': challengeId,
            'code': code,
            ...device,
          },
        )).data!;
      } catch (e) {
        throw ApiException.from(e);
      }
    }

    await _storage.setAccessToken(tokens['accessToken'] as String);
    await _storage.setRefreshToken(tokens['refreshToken'] as String);
    await _storage.setPhone(phone);
    _pending
      ..challengeId = null
      ..code = null;
  }
}
