import { etkinlikKaydet } from "./api/istemci";
import { type ApiHatasi, agHatasi, yanittanHata } from "./hata";

/**
 * Giriş ekranlarının BFF çağrıları (/api/auth/*). Numara yalnız ilk istekte gider; sonrası BFF'deki şifreli akış
 * çerezinden. PIN isteği hiçbir zaman otomatik tekrarlanmaz: ağ hatasında çağıran "Tekrar dene" gösterir.
 */
export type KimlikSonucu<T> = { tamam: true; veri: T } | { tamam: false; hata: ApiHatasi };

export async function kimlikIste<T = Record<string, unknown>>(islem: string, govde: object = {}): Promise<KimlikSonucu<T>> {
  let r: Response;
  try {
    r = await fetch(`/api/auth/${islem}`, {
      method: "POST",
      headers: { "content-type": "application/json" },
      body: JSON.stringify(govde),
      credentials: "same-origin",
      cache: "no-store",
    });
  } catch {
    return { tamam: false, hata: agHatasi() };
  }
  if (!r.ok) return { tamam: false, hata: await yanittanHata(r) };
  // Kimlik işlemi kullanıcının kendi eylemi: kilit sayacı buradan başlar.
  etkinlikKaydet();
  const metin = await r.text();
  return { tamam: true, veri: (metin ? JSON.parse(metin) : {}) as T };
}

/** Ekranın ne yapacağı: hata kodundan (durumdan değil). */
export type HataEylemi =
  | { tur: "mesaj"; metin: string; alan?: string; pinTemizle?: boolean; kodTemizle?: boolean }
  /** Ağ ya da sunucuya ulaşılamadı: girilenler korunur, "Tekrar dene". */
  | { tur: "tekrar"; metin: string }
  /** Hesap 15 dk kilitli: tuşlar kapanır, PIN sıfırlama bağlantısı. */
  | { tur: "hesap-kilitli"; metin: string }
  /** Kod yeniden istenemez (saatlik sınır). */
  | { tur: "kod-siniri"; metin: string }
  /** Başka adıma git (adres; numara/bilet içermez). */
  | { tur: "git"; yol: string; metin?: string }
  /** Oturum bitti ya da kilitlendi (oturumOlaylari). */
  | { tur: "oturum-bitti" }
  | { tur: "kilitli" };

export type Ekran = "telefon" | "kod" | "kayit" | "pin" | "yeni-pin" | "kilit";

const ULASILAMADI = "Sunucuya şu an ulaşılamıyor. Girdiklerin duruyor; biraz sonra tekrar dene.";

/** Doğrulama hatasının alanı (backend alan adı → ekrandaki alan). */
function alanAdi(h: ApiHatasi): string | undefined {
  const k = Object.keys(h.alanlar)[0]?.toLowerCase();
  if (!k) return undefined;
  if (k.includes("pin")) return "pin";
  if (k.includes("name")) return "ad";
  if (k.includes("phone")) return "telefon";
  if (k.includes("code")) return "kod";
  return undefined;
}

/**
 * Kod → eylem. Backend'in mesajı (title) varsa aynen gösterilir; kalan deneme hakkı invalid_pin mesajında backend'den
 * gelir (girişte invalid_credentials kalan hak söylemez, sabit metin).
 * `telefonYolu`: akışın telefon adımı (/giris/telefon ya da /pin-sifirla).
 */
export function hataEylemi(h: ApiHatasi, ekran: Ekran, telefonYolu: string): HataEylemi {
  switch (h.kod) {
    case "network":
    case "backend_unavailable":
      return { tur: "tekrar", metin: h.kod === "network" ? h.baslik : ULASILAMADI };
    case "locked":
      return { tur: "kilitli" };
    case "session_expired":
    case "invalid_refresh_token":
      return { tur: "oturum-bitti" };
    case "user_not_found":
      // PIN sıfırlamada (404): numara kayıtlı değil → kayıt. Oturumdayken (401): kullanıcı silinmiş.
      return ekran === "yeni-pin" || h.durum === 404
        ? { tur: "git", yol: "/giris/kayit?neden=kayitsiz" }
        : { tur: "oturum-bitti" };
    case "account_locked":
      return { tur: "hesap-kilitli", metin: h.baslik };
    case "invalid_pin":
      return { tur: "mesaj", metin: h.baslik, pinTemizle: true };
    case "invalid_credentials":
      return { tur: "mesaj", metin: "Telefon numarası veya PIN hatalı.", pinTemizle: true };
    case "otp_invalid":
      return { tur: "mesaj", metin: h.baslik, kodTemizle: true, alan: "kod" };
    case "otp_cooldown":
      return { tur: "mesaj", metin: h.baslik };
    case "otp_rate_limited":
      return { tur: "kod-siniri", metin: h.baslik };
    case "verification_invalid":
    case "verification_required":
    case "flow_expired":
      return { tur: "git", yol: `${telefonYolu}?neden=bilet` };
    case "device_verification_required":
      return { tur: "git", yol: `${telefonYolu}?neden=cihaz` };
    case "phone_already_registered":
      return { tur: "git", yol: "/giris/pin?neden=kayitli" };
    case "validation":
      return { tur: "mesaj", metin: h.baslik, alan: alanAdi(h), pinTemizle: alanAdi(h) === "pin" };
    default:
      if (h.durum >= 500) return { tur: "tekrar", metin: h.baslik || ULASILAMADI };
      return { tur: "mesaj", metin: h.baslik };
  }
}

/** Telefon adımına dönüş nedeni (adreste yalnız bu anahtar). */
export const NEDEN_METNI: Record<string, string> = {
  kod: "Kodun süresi doldu. Numaranı kontrol edip yeni kod iste.",
  bilet: "SMS doğrulamasının süresi doldu. Yeni kod iste.",
  cihaz: "Bu tarayıcıdan ilk kez giriyorsun; SMS ile doğrulaman gerekiyor. Yeni kod iste.",
  oturum: "Oturumun sona erdi. Yeniden giriş yap.",
};
