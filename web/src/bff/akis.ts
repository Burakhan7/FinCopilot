import "server-only";
import { coz, sifrele } from "./sifreli";

/**
 * Giriş/PIN sıfırlama akışının durumu: şifreli httpOnly çerezde (`fc_akis`, AES-256-GCM, anahtar HKDF ile ayrı amaçla
 * türetilir: ayarlar.ts). Telefon numarası ve challengeId tarayıcı JavaScript'ine, adres çubuğuna, localStorage'a ve
 * loglara hiç inmez; sayfa yenilenince akış sunucuda bu çerezden sürer. SMS bileti ayrı çerezde (`fc_bilet`).
 */
export type AkisAmaci = "giris" | "sifirla" | "tckn";

export interface Akis {
  amac: AkisAmaci;
  /** E.164 (+905XXXXXXXXX). */
  telefon: string;
  /** /auth/otp yanıtı. */
  challengeId: string;
  /** Kodun geçerlilik sonu (ms). */
  kodBitis: number;
  /** Son kod gönderimi (ms); yeniden gönderme 60 sn sonra. */
  gonderim: number;
  /** SMS kodu doğrulandı: numara kayıtlı mı, biletin sonu (ms). */
  dogrulama?: { kayitli: boolean; biletBitis: number };
  /** Girişten sonra dönülecek kendi yolumuz (guvenliDonus'tan geçmiş). */
  donus?: string;
}

export const AKIS_OMRU_SN = 15 * 60;
export const YENIDEN_GONDERME_MS = 60_000;
const SURUM = 1;

export function akisSifrele(a: Akis, anahtar: Buffer): string {
  return sifrele(a, SURUM, anahtar);
}

function akisMi(j: unknown): j is Akis {
  const a = j as Partial<Akis> | null;
  return (
    !!a &&
    (a.amac === "giris" || a.amac === "sifirla" || a.amac === "tckn") &&
    typeof a.telefon === "string" &&
    typeof a.challengeId === "string" &&
    typeof a.kodBitis === "number" &&
    typeof a.gonderim === "number" &&
    (a.donus === undefined || typeof a.donus === "string") &&
    (a.dogrulama === undefined ||
      (typeof a.dogrulama === "object" && typeof a.dogrulama.kayitli === "boolean" && typeof a.dogrulama.biletBitis === "number"))
  );
}

/** Bozuk, başka anahtarla şifrelenmiş ya da eski sürüm çerez: null (akış baştan). */
export function akisCoz(deger: string | undefined, anahtar: Buffer): Akis | null {
  return coz(deger, SURUM, anahtar, akisMi);
}

/** Giriş ve PIN sıfırlama ekranları için akış: kimlik düzeltmenin (oturum açıkken) akışı orada yok sayılır. */
export function girisAkisi(a: Akis | null): (Akis & { amac: "giris" | "sifirla" }) | null {
  return a && a.amac !== "tckn" ? (a as Akis & { amac: "giris" | "sifirla" }) : null;
}

export type Adim = "telefon" | "kod" | "kayit" | "pin" | "yeni-pin";

/**
 * Akışın şu anki adımı. Kodun süresi geçtiyse ya da doğrulandıktan sonra bilet yoksa/süresi geçtiyse "telefon" ve neden.
 */
export function adim(a: Akis | null, biletVar: boolean, simdi: number): { adim: Adim; neden: Neden | null } {
  if (!a) return { adim: "telefon", neden: null };
  if (!a.dogrulama) return a.kodBitis > simdi ? { adim: "kod", neden: null } : { adim: "telefon", neden: "kod" };
  if (!biletVar || a.dogrulama.biletBitis <= simdi) return { adim: "telefon", neden: "bilet" };
  if (a.amac === "sifirla") return { adim: a.dogrulama.kayitli ? "yeni-pin" : "kayit", neden: null };
  if (a.amac === "tckn") return { adim: "pin", neden: null };
  return { adim: a.dogrulama.kayitli ? "pin" : "kayit", neden: null };
}

/** Telefon adımına dönüş nedenleri (adreste yalnız bu anahtar; numara ya da kod değil). */
export type Neden = "kod" | "bilet" | "cihaz";

export const KIMLIK_DUZELT = "/banka/kimlik-duzelt";

export const ADIM_YOLU: Record<AkisAmaci, Record<Adim, string>> = {
  giris: { telefon: "/giris/telefon", kod: "/giris/kod", kayit: "/giris/kayit", pin: "/giris/pin", "yeni-pin": "/pin-sifirla/yeni" },
  sifirla: { telefon: "/pin-sifirla", kod: "/pin-sifirla/kod", kayit: "/giris/kayit", pin: "/giris/pin", "yeni-pin": "/pin-sifirla/yeni" },
  // Kimlik numarası düzeltme tek sayfada (adımlar sayfanın içinde; oturum açık).
  // Sorgu yalnız sayfanın yeniden yüklenmesi için (adım çerezden okunur).
  tckn: {
    telefon: KIMLIK_DUZELT,
    kod: `${KIMLIK_DUZELT}?adim=kod`,
    kayit: KIMLIK_DUZELT,
    pin: `${KIMLIK_DUZELT}?adim=numara`,
    "yeni-pin": KIMLIK_DUZELT,
  },
};
