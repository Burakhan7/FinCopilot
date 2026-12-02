/// Backend ProblemDetails `code` → kullanıcıya gösterilecek mesaj.
/// Listede olmayan kodda backend'in `title`'ı gösterilir.
/// Kodlar: `docs/durum-ve-plan.md` §6.
const Map<String, String> problemCodeMessages = {
  // Kimlik
  'otp_invalid': 'Doğrulama kodu hatalı veya süresi dolmuş.',
  'otp_cooldown': 'Yeni kod istemeden önce biraz bekle.',
  'otp_rate_limited': 'Çok fazla kod istendi. Bir süre sonra tekrar dene.',
  'phone_already_registered': 'Bu numara zaten kayıtlı. PIN\'inle giriş yap.',
  'invalid_credentials': 'Telefon numarası veya PIN hatalı.',
  // 'account_locked': backend title'ı kilit süresini içeriyor, o gösterilir.
  'device_verification_required':
      'Bu cihazdan ilk kez giriş yapıyorsun; SMS ile doğrulama gerekiyor.',
  'invalid_refresh_token': 'Oturumun sona erdi. Tekrar giriş yap.',

  // Banka bağlama
  'tckn_already_set': 'T.C. kimlik numaran zaten kayıtlı.',
  'tckn_in_use': 'Bu T.C. kimlik numarası başka bir hesapta kullanılıyor.',
  'tckn_required': 'Banka bağlamadan önce T.C. kimlik numaranı girmelisin.',
  'bank_not_found': 'Banka bulunamadı.',
  'consent_already_active': 'Bu banka zaten bağlı.',
  'consent_not_found': 'Banka bağlantısı bulunamadı.',
  'consent_not_pending': 'Bu bağlantı artık onay beklemiyor.',
  'drm_kod_invalid': 'Banka onayı tamamlanamadı.',
  'consent_not_active': 'Banka bağlantısı aktif değil.',
  'decoupled_not_supported': 'Bu banka uygulama üzerinden onayı desteklemiyor.',
  'bank_error': 'Banka şu an yanıt vermiyor. Biraz sonra tekrar dene.',
};
