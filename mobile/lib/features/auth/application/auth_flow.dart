import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fincopilot/core/api/api_exception.dart';
import 'package:fincopilot/features/auth/data/auth_repository.dart';

/// Kayıt / giriş akışı ekranlar arasında bu durumu paylaşır.
///
/// Kayıt:  telefon → `/auth/otp` → kod → ad → PIN (2 kez) → `/auth/register`
///         `phone_already_registered` → aynı kodla giriş moduna geçilir
///         (backend bu durumda kodu tüketmiyor).
/// Giriş:  telefon → PIN → `/auth/login`
///         `device_verification_required` → `/auth/otp` → kod → `/auth/login` (kodlu)
final authFlowProvider =
    NotifierProvider<AuthFlow, AuthFlowState>(AuthFlow.new);

enum AuthFlowMode { register, login, verifyDevice }

enum LoginResult { success, needsSmsCode }

class AuthFlowState {
  const AuthFlowState({
    this.mode = AuthFlowMode.login,
    this.phone,
    this.challengeId,
    this.code,
    this.fullName,
    this.pendingPin,
  });

  final AuthFlowMode mode;

  /// E.164
  final String? phone;
  final String? challengeId;
  final String? code;
  final String? fullName;

  /// Sadece yeni cihaz doğrulaması sırasında, SMS kodu gelene kadar bellekte.
  final String? pendingPin;
}

class AuthFlow extends Notifier<AuthFlowState> {
  @override
  AuthFlowState build() => const AuthFlowState();

  AuthRepository get _repo => ref.read(authRepositoryProvider);

  Future<void> startRegister(String phone) async {
    final otp = await _repo.requestOtp(phone);
    state = AuthFlowState(
      mode: AuthFlowMode.register,
      phone: phone,
      challengeId: otp.challengeId,
    );
  }

  void startLogin(String phone) {
    state = AuthFlowState(phone: phone);
  }

  /// Aynı amaçla yeni kod ister; eski kod geçersiz sayılır.
  Future<void> resendOtp() async {
    final s = state;
    final otp = await _repo.requestOtp(s.phone!);
    state = AuthFlowState(
      mode: s.mode,
      phone: s.phone,
      challengeId: otp.challengeId,
      fullName: s.fullName,
      pendingPin: s.pendingPin,
    );
  }

  void setCode(String code) {
    final s = state;
    state = AuthFlowState(
      mode: s.mode,
      phone: s.phone,
      challengeId: s.challengeId,
      code: code,
      fullName: s.fullName,
    );
  }

  void setFullName(String fullName) {
    final s = state;
    state = AuthFlowState(
      mode: s.mode,
      phone: s.phone,
      challengeId: s.challengeId,
      code: s.code,
      fullName: fullName.trim(),
    );
  }

  /// Hata: [ApiException]. `phone_already_registered` gelirse durum giriş
  /// moduna geçer (kod korunur); ekran PIN girişine yönlendirmeli.
  Future<void> register(String pin) async {
    final s = state;
    try {
      await _repo.register(
        phone: s.phone!,
        challengeId: s.challengeId!,
        code: s.code!,
        fullName: s.fullName!,
        pin: pin,
      );
    } on ApiException catch (e) {
      if (e.code == 'phone_already_registered') {
        state = AuthFlowState(
          phone: s.phone,
          challengeId: s.challengeId,
          code: s.code,
        );
      }
      rethrow;
    }
    state = const AuthFlowState();
  }

  Future<LoginResult> login(String pin) async {
    final s = state;
    try {
      await _repo.login(
        phone: s.phone!,
        pin: pin,
        challengeId: s.challengeId,
        code: s.code,
      );
    } on ApiException catch (e) {
      if (e.code != 'device_verification_required') rethrow;
      final otp = await _repo.requestOtp(s.phone!);
      state = AuthFlowState(
        mode: AuthFlowMode.verifyDevice,
        phone: s.phone,
        challengeId: otp.challengeId,
        pendingPin: pin,
      );
      return LoginResult.needsSmsCode;
    }
    state = const AuthFlowState();
    return LoginResult.success;
  }

  Future<void> verifyDevice(String code) async {
    final s = state;
    await _repo.login(
      phone: s.phone!,
      pin: s.pendingPin!,
      challengeId: s.challengeId,
      code: code,
    );
    state = const AuthFlowState();
  }
}
