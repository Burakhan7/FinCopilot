import 'dart:math';

import 'package:flutter/foundation.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fincopilot/core/storage/secure_storage.dart';

final deviceIdentityProvider = Provider<DeviceIdentity>((ref) {
  return DeviceIdentity(ref.read(secureStorageProvider));
});

/// Backend'in `deviceId` + `platform` alanları.
/// `deviceId` ilk ihtiyaçta rastgele üretilir (UUID v4 biçimi) ve secure
/// storage'da saklanır; uygulama silinene kadar değişmez.
class DeviceIdentity {
  DeviceIdentity(this._storage, {Random? random})
      : _random = random ?? Random.secure();

  final SecureStorageService _storage;
  final Random _random;
  Future<String>? _pending;

  Future<String> deviceId() => _pending ??= _loadOrCreate();

  /// Backend sadece `android` / `ios` kabul ediyor.
  String get platform =>
      defaultTargetPlatform == TargetPlatform.iOS ? 'ios' : 'android';

  Future<String> _loadOrCreate() async {
    final existing = await _storage.getDeviceId();
    if (existing != null) return existing;
    final id = _uuidV4();
    await _storage.setDeviceId(id);
    return id;
  }

  String _uuidV4() {
    final b = List<int>.generate(16, (_) => _random.nextInt(256));
    b[6] = (b[6] & 0x0f) | 0x40; // sürüm 4
    b[8] = (b[8] & 0x3f) | 0x80; // RFC 4122 varyantı
    final h = b.map((x) => x.toRadixString(16).padLeft(2, '0')).join();
    return '${h.substring(0, 8)}-${h.substring(8, 12)}-${h.substring(12, 16)}-'
        '${h.substring(16, 20)}-${h.substring(20)}';
  }
}
