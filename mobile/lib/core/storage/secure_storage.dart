import 'dart:math';

import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';

final secureStorageProvider = Provider<SecureStorageService>((ref) {
  return SecureStorageService();
});

class SecureStorageService {
  static const _storage = FlutterSecureStorage(aOptions: AndroidOptions());

  static const _keyAccessToken = 'access_token';
  static const _keyRefreshToken = 'refresh_token';
  /// Eski sürümler PIN'i cihazda düz metin tutuyordu; artık PIN sadece backend'de (özet) doğrulanır.
  static const _keyLegacyPin = 'pin_hash';
  static const _keyOnboardingDone = 'onboarding_done';
  static const _keyPhone = 'phone';
  static const _keyDeviceId = 'device_id';
  static const _keyPendingConsent = 'pending_consent_id';

  // Access Token
  Future<String?> getAccessToken() => _storage.read(key: _keyAccessToken);
  Future<void> setAccessToken(String token) =>
      _storage.write(key: _keyAccessToken, value: token);

  // Refresh Token
  Future<String?> getRefreshToken() => _storage.read(key: _keyRefreshToken);
  Future<void> setRefreshToken(String token) =>
      _storage.write(key: _keyRefreshToken, value: token);

  /// Eski sürümden kalan yerel PIN kopyasını siler.
  Future<void> removeLegacyPin() => _storage.delete(key: _keyLegacyPin);

  // Onboarding
  Future<bool> isOnboardingDone() async =>
      await _storage.read(key: _keyOnboardingDone) == 'true';
  Future<void> setOnboardingDone() =>
      _storage.write(key: _keyOnboardingDone, value: 'true');

  // Telefon (giriş için)
  Future<String?> getPhone() => _storage.read(key: _keyPhone);
  Future<void> setPhone(String phone) =>
      _storage.write(key: _keyPhone, value: phone);

  /// Bu kurulumun kalıcı cihaz kimliği (backend cihazı tanır; yeni cihazda SMS ister).
  Future<String> getOrCreateDeviceId() async {
    final existing = await _storage.read(key: _keyDeviceId);
    if (existing != null) return existing;
    final rnd = Random.secure();
    final id = List.generate(
      16,
      (_) => rnd.nextInt(256).toRadixString(16).padLeft(2, '0'),
    ).join();
    await _storage.write(key: _keyDeviceId, value: id);
    return id;
  }

  /// Bankaya giderken açılan rıza; dönüşte (web'de sayfa yeniden yüklenir) callback için gerekir.
  Future<String?> getPendingConsentId() =>
      _storage.read(key: _keyPendingConsent);
  Future<void> setPendingConsentId(String id) =>
      _storage.write(key: _keyPendingConsent, value: id);
  Future<void> clearPendingConsentId() =>
      _storage.delete(key: _keyPendingConsent);

  // Logout
  Future<void> clearAuth() async {
    await _storage.delete(key: _keyAccessToken);
    await _storage.delete(key: _keyRefreshToken);
  }

  /// Çıkış: oturum, telefon ve yarım kalan banka bağlantısı silinir. Cihaz kimliği kalır (backend'deki
  /// kayıtlı cihaz eşleşmesi için); karşılama ekranı tekrar gösterilmez.
  Future<void> clearUser() async {
    await clearAuth();
    await _storage.delete(key: _keyPhone);
    await clearPendingConsentId();
  }

  Future<void> clearAll() => _storage.deleteAll();
}
