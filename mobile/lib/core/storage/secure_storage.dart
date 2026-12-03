import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:fincopilot/core/api/auth_tokens.dart';

final secureStorageProvider = Provider<SecureStorageService>((ref) {
  return SecureStorageService();
});

/// Cihazda tutulanlar: token'lar, cihaz kimliği, giriş yapılan telefon.
/// PIN cihazda TUTULMAZ — backend'de hash'li; her doğrulama `/auth/login` ile.
class SecureStorageService {
  static const _storage = FlutterSecureStorage(
    aOptions: AndroidOptions(),
  );

  static const _keyAccessToken = 'access_token';
  static const _keyRefreshToken = 'refresh_token';
  static const _keyDeviceId = 'device_id';
  static const _keyPhone = 'phone';
  static const _keyOnboardingDone = 'onboarding_done';
  static const _keyBiometric = 'biometric_unlock'; // 'on' | 'off' | yok = sorulmadı
  static const _keyPendingConsent = 'pending_consent_id';

  /// Banka sayfasına (GKD) gidilen bağlantının id'si. Uygulama tarayıcıdayken
  /// kapanabilir; deep link dönüşünde hangi rızaya ait olduğunu buradan biliriz.
  Future<String?> getPendingConsent() =>
      _storage.read(key: _keyPendingConsent);
  Future<void> setPendingConsent(String? consentId) => consentId == null
      ? _storage.delete(key: _keyPendingConsent)
      : _storage.write(key: _keyPendingConsent, value: consentId);

  // Access Token
  Future<String?> getAccessToken() => _storage.read(key: _keyAccessToken);
  Future<void> setAccessToken(String token) =>
      _storage.write(key: _keyAccessToken, value: token);

  // Refresh Token
  Future<String?> getRefreshToken() => _storage.read(key: _keyRefreshToken);
  Future<void> setRefreshToken(String token) =>
      _storage.write(key: _keyRefreshToken, value: token);

  Future<void> saveTokens(AuthTokens tokens) async {
    await setAccessToken(tokens.accessToken);
    await setRefreshToken(tokens.refreshToken);
  }

  // Cihaz kimliği — backend kayıtlı cihazı bununla tanır (yeni cihaz = SMS).
  Future<String?> getDeviceId() => _storage.read(key: _keyDeviceId);
  Future<void> setDeviceId(String id) =>
      _storage.write(key: _keyDeviceId, value: id);

  // Biyometrik kilit tercihi. null = kullanıcıya henüz sorulmadı.
  Future<bool?> getBiometricUnlock() async =>
      switch (await _storage.read(key: _keyBiometric)) {
        'on' => true,
        'off' => false,
        _ => null,
      };
  Future<void> setBiometricUnlock(bool? enabled) => enabled == null
      ? _storage.delete(key: _keyBiometric)
      : _storage.write(key: _keyBiometric, value: enabled ? 'on' : 'off');

  // Son giriş yapılan telefon (E.164) — kilit ekranında PIN ile login için.
  Future<String?> getPhone() => _storage.read(key: _keyPhone);
  Future<void> setPhone(String phone) =>
      _storage.write(key: _keyPhone, value: phone);

  // Onboarding
  Future<bool> isOnboardingDone() async =>
      await _storage.read(key: _keyOnboardingDone) == 'true';
  Future<void> setOnboardingDone() =>
      _storage.write(key: _keyOnboardingDone, value: 'true');

  /// Oturumu kapatır. Cihaz kimliği ve telefon kalır: aynı cihazda tekrar
  /// girişte SMS gerekmez.
  Future<void> clearAuth() async {
    await _storage.delete(key: _keyAccessToken);
    await _storage.delete(key: _keyRefreshToken);
  }

  Future<void> clearAll() => _storage.deleteAll();
}
