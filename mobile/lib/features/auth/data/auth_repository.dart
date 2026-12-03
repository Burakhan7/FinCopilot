import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fincopilot/core/api/api_client.dart';
import 'package:fincopilot/core/api/api_exception.dart';
import 'package:fincopilot/core/api/auth_tokens.dart';
import 'package:fincopilot/core/constants/api_constants.dart';
import 'package:fincopilot/core/device/device_identity.dart';
import 'package:fincopilot/core/storage/secure_storage.dart';

final authRepositoryProvider = Provider<AuthRepository>((ref) {
  return AuthRepository(
    ref.read(apiClientProvider),
    ref.read(secureStorageProvider),
    ref.read(deviceIdentityProvider),
  );
});

class OtpChallenge {
  const OtpChallenge({required this.challengeId, required this.expiresAt});

  factory OtpChallenge.fromJson(Map<String, dynamic> json) => OtpChallenge(
        challengeId: json['challengeId'] as String,
        expiresAt: DateTime.parse(json['expiresAt'] as String),
      );

  final String challengeId;
  final DateTime expiresAt;
}

/// `/auth/*` uçları. Hatalar [ApiException] olarak fırlar; `code` alanına bak.
/// Başarılı kayıt/girişte token'lar ve telefon saklanır.
class AuthRepository {
  AuthRepository(this._api, this._storage, this._device);

  final ApiClient _api;
  final SecureStorageService _storage;
  final DeviceIdentity _device;

  /// [phone] E.164 (`+905…`).
  Future<OtpChallenge> requestOtp(String phone) => _call(() async {
        final res = await _api.post<Map<String, dynamic>>(
          ApiConstants.otp,
          data: {'phone': phone},
        );
        return OtpChallenge.fromJson(res.data!);
      });

  Future<void> register({
    required String phone,
    required String challengeId,
    required String code,
    required String fullName,
    required String pin,
  }) =>
      _call(() async {
        final res = await _api.post<Map<String, dynamic>>(
          ApiConstants.register,
          data: {
            'phone': phone,
            'challengeId': challengeId,
            'code': code,
            'fullName': fullName.trim(),
            'pin': pin,
            'deviceId': await _device.deviceId(),
            'platform': _device.platform,
          },
        );
        await _saveSession(phone, res.data!);
      });

  /// Kayıtlı cihazda [challengeId]/[code] gerekmez. Yeni cihazda kodsuz istek
  /// `device_verification_required` ile reddedilir.
  Future<void> login({
    required String phone,
    required String pin,
    String? challengeId,
    String? code,
  }) =>
      _call(() async {
        final res = await _api.post<Map<String, dynamic>>(
          ApiConstants.login,
          data: {
            'phone': phone,
            'pin': pin,
            'deviceId': await _device.deviceId(),
            'platform': _device.platform,
            if (challengeId != null && code != null) ...{
              'challengeId': challengeId,
              'code': code,
            },
          },
        );
        await _saveSession(phone, res.data!);
      });

  /// Sunucudaki oturumu kapatmayı dener; başarısız olsa da yereldeki token'lar silinir.
  Future<void> logout() async {
    try {
      await _api.post<void>(ApiConstants.logout);
    } on DioException {
      // Ağ yoksa ya da token zaten geçersizse yine de çıkış yap.
    }
    await _storage.clearAuth();
  }

  Future<void> _saveSession(String phone, Map<String, dynamic> json) async {
    await _storage.saveTokens(AuthTokens.fromJson(json));
    if (await _storage.getPhone() != phone) {
      // Başka hesap: önceki kullanıcının biyometrik tercihi taşınmasın.
      await _storage.setBiometricUnlock(null);
    }
    await _storage.setPhone(phone);
  }

  Future<T> _call<T>(Future<T> Function() body) async {
    try {
      return await body();
    } on DioException catch (e) {
      throw ApiException.fromDioException(e);
    }
  }
}
