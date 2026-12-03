import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:local_auth/local_auth.dart';

final biometricAuthProvider = Provider<BiometricAuth>((ref) {
  return LocalBiometricAuth(LocalAuthentication());
});

/// Parmak izi / yüz tanıma. Sadece uygulama kilidini açar; backend'e bir şey
/// göndermez (oturum zaten cihazdaki refresh token'la sürüyor).
abstract interface class BiometricAuth {
  /// Cihaz destekliyor ve en az bir biyometri kayıtlı mı.
  Future<bool> isAvailable();

  /// Başarılıysa true. İptal, hata, desteklenmeyen cihaz → false (fırlatmaz).
  Future<bool> authenticate(String reason);
}

class LocalBiometricAuth implements BiometricAuth {
  LocalBiometricAuth(this._auth);

  final LocalAuthentication _auth;

  @override
  Future<bool> isAvailable() async {
    try {
      if (!await _auth.canCheckBiometrics) return false;
      return (await _auth.getAvailableBiometrics()).isNotEmpty;
    } catch (_) {
      // Eklenti yok (test, web) veya platform hatası.
      return false;
    }
  }

  @override
  Future<bool> authenticate(String reason) async {
    try {
      return await _auth.authenticate(
        localizedReason: reason,
        biometricOnly: true,
        persistAcrossBackgrounding: true,
      );
    } catch (_) {
      // LocalAuthException: kilitlendi, kayıtlı biyometri yok, vb. → PIN'e düş.
      return false;
    }
  }
}
