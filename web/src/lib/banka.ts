import type { components } from "./api/sema";
import type { ApiHatasi } from "./hata";

/** Banka bağlama (W2): tipler, metinler ve hata kodu → ekranın eylemi. */
export type ConsentDto = components["schemas"]["ConsentDto"];
export type BankDto = components["schemas"]["BankDto"];
export type MeDto = components["schemas"]["MeDto"];
export type AccountDto = components["schemas"]["AccountDto"];
export type CardDto = components["schemas"]["CardDto"];
export type RecurringItemDto = components["schemas"]["RecurringItemDto"];

/** Backend'in rıza süresi (HhsOptions.ConsentDurationDays; eşlik testi: tests/birim/banka.test.ts). */
export const IZIN_GUN = 180;

/** Bu tarayıcıda başlatılmış, onayı bekleyen bağlantı (BFF çerezinden; kodlar yok). */
export interface BekleyenBaglanti {
  hhsKod: string;
  yontem: "A" | "Y";
  /** D23: bağlı bankanın izni yenileniyor; dönüş Hesap ekranına. */
  yenile: boolean;
}

/**
 * Bir bankanın gösterilen bağlantısı: bağlıysa (K) o, yoksa en yeni (backend her yeni istekte eski B/Y'yi iptal eder).
 * D23: izin yenilenirken aynı bankada K ile birlikte yeni bir bekleyen (B/Y) olur; banka bağlı kalır.
 */
export function bankaBaglantilari(rizalar: readonly ConsentDto[]): Map<string, ConsentDto> {
  const m = new Map<string, ConsentDto>();
  for (const r of rizalar) {
    const v = m.get(r.hhsKod);
    const kOnce = v && (v.rizaDrm === "K") !== (r.rizaDrm === "K");
    if (!v || (kOnce ? r.rizaDrm === "K" : Date.parse(r.createdAt) > Date.parse(v.createdAt))) m.set(r.hhsKod, r);
  }
  return m;
}

/** İzin yenilemenin sonucu Hesap'ta bankanın ayrıntısında gösterilir (`yenileme`: tamam | iptal). */
export type YenilemeSonucu = "tamam" | "iptal";
export const yenilemeAdresi = (hhsKod: string, sonuc?: YenilemeSonucu) =>
  `/hesap?banka=${encodeURIComponent(hhsKod)}${sonuc ? `&yenileme=${sonuc}` : ""}`;

export type BankaDurumu = "bagli" | "bekliyor" | "bagla";

export function bankaDurumu(r: ConsentDto | undefined): BankaDurumu {
  if (!r) return "bagla";
  if (r.rizaDrm === "K") return "bagli";
  if (r.rizaDrm === "B" || r.rizaDrm === "Y") return "bekliyor";
  return "bagla";
}

/** İptal/son durum açıklaması (backend'in iptalNedeni'si; 08 için düzeltme önerisi ekranda ayrı). */
export function iptalMetni(r: ConsentDto): string {
  if (r.rizaDrm === "S") return "Bu bağlantının süresi dolmuş. Yeniden bağlayabilirsin.";
  switch (r.rizaIptDtyKod) {
    case "03":
      return "Bağlantıyı sen kaldırdın. Yeniden bağlayınca geçmişin geri gelir.";
    case "01":
      return "Yerine yeni bir izin istendi.";
    case "08":
      return "Bankaya kayıtlı kimlik numaran bizdekiyle uyuşmadı.";
    case "13":
      return "Bankada onayı vermekten vazgeçtin.";
    case "09":
      return "Bu bankada görebileceğimiz bir hesap ya da kart bulunamadı.";
    case "04":
    case "05":
    case "06":
      return "Onay süresi doldu.";
    default:
      return r.iptalNedeni ? `Banka bağlantıyı kapattı: ${r.iptalNedeni}.` : "Banka bağlantıyı kapattı.";
  }
}

export type BankaEylemi =
  | { tur: "mesaj"; metin: string }
  /** Kimlik numarası adımına (yeniden) git. */
  | { tur: "kimlik"; metin?: string }
  /** Bağlantıyı listeden yeniden başlat. */
  | { tur: "yeniden"; metin: string }
  /** Ağ ya da sunucu: girilenler durur. */
  | { tur: "tekrar"; metin: string }
  | { tur: "oturum" };

const ULASILAMADI = "Sunucuya şu an ulaşılamıyor. Biraz sonra tekrar dene.";

/** Hata kodu → eylem (durumdan değil). Backend'in metni yerine ekranın diliyle, kod bazında. */
export function bankaHataEylemi(h: ApiHatasi): BankaEylemi {
  switch (h.kod) {
    case "session_expired":
    case "locked":
    case "user_not_found":
      return { tur: "oturum" };
    case "network":
      return { tur: "tekrar", metin: h.baslik };
    case "backend_unavailable":
      return { tur: "tekrar", metin: ULASILAMADI };
    case "tckn_required":
      return { tur: "kimlik" };
    case "tckn_in_use":
      return { tur: "mesaj", metin: "Bu kimlik numarası başka bir hesapta kayıtlı. Numaranı kontrol et." };
    case "tckn_already_set":
      return { tur: "mesaj", metin: "Kimlik numaran zaten kayıtlı. Değiştirmek için SMS kodu ve PIN gerekiyor." };
    case "tckn_change_blocked":
      return { tur: "mesaj", metin: "Bağlı bankan varken kimlik numarası değiştirilemez. Önce banka bağlantılarını kaldırman gerekiyor." };
    case "bank_not_found":
      return { tur: "yeniden", metin: "Bu banka şu an listede yok. Listeyi yenileyip tekrar seç." };
    case "redirect_uri_not_allowed":
      return { tur: "mesaj", metin: "Bu adresten banka bağlantısı başlatılamıyor (dönüş adresi izinli değil). Uygulamayı kendi adresinden aç." };
    case "decoupled_not_supported":
      return { tur: "mesaj", metin: "Bu banka uygulamadan onayı desteklemiyor; bağlantıyla devam et." };
    case "consent_already_active":
      return { tur: "mesaj", metin: "Bu banka zaten bağlı." };
    case "consent_not_pending":
      return { tur: "yeniden", metin: "Bu bağlantı isteği artık beklemede değil. Yeniden başlat." };
    case "consent_not_found":
    case "bank_flow_missing":
      return { tur: "yeniden", metin: "Bağlantı isteği bulunamadı ya da süresi doldu. Yeniden başlat." };
    case "drm_kod_invalid":
      return { tur: "yeniden", metin: "Bankadan dönüş doğrulanamadı. Güvenliğin için bağlantıyı yeniden başlat." };
    case "bank_error":
      return {
        tur: "yeniden",
        metin: `Banka isteği reddetti${h.bankaKodu ? ` (kod ${h.bankaKodu})` : ""}. Onayın süresi geçmiş olabilir; yeniden başlat.`,
      };
    case "invalid_pin":
      return { tur: "mesaj", metin: h.baslik };
    case "account_locked":
      return { tur: "mesaj", metin: h.baslik };
    case "validation":
      return { tur: "mesaj", metin: h.baslik };
    default:
      if (h.durum >= 500) return { tur: "tekrar", metin: ULASILAMADI };
      return { tur: "mesaj", metin: h.baslik };
  }
}
