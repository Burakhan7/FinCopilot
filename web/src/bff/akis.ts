import "server-only";
import { createCipheriv, createDecipheriv, randomBytes } from "node:crypto";

/**
 * Giriş/PIN sıfırlama akışının durumu: şifreli httpOnly çerezde (`fc_akis`, AES-256-GCM, anahtar HKDF ile ayrı amaçla
 * türetilir: ayarlar.ts). Telefon numarası ve challengeId tarayıcı JavaScript'ine, adres çubuğuna, localStorage'a ve
 * loglara hiç inmez; sayfa yenilenince akış sunucuda bu çerezden sürer. SMS bileti ayrı çerezde (`fc_bilet`).
 */
export type AkisAmaci = "giris" | "sifirla";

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
  const iv = randomBytes(12);
  const c = createCipheriv("aes-256-gcm", anahtar, iv);
  const metin = Buffer.concat([c.update(JSON.stringify({ v: SURUM, ...a }), "utf8"), c.final()]);
  return Buffer.concat([iv, c.getAuthTag(), metin]).toString("base64url");
}

function akisMi(j: unknown): j is Akis & { v: number } {
  const a = j as Partial<Akis & { v: number }> | null;
  return (
    !!a &&
    a.v === SURUM &&
    (a.amac === "giris" || a.amac === "sifirla") &&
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
  if (!deger) return null;
  try {
    const ham = Buffer.from(deger, "base64url");
    if (ham.length < 29) return null;
    const d = createDecipheriv("aes-256-gcm", anahtar, ham.subarray(0, 12));
    d.setAuthTag(ham.subarray(12, 28));
    const j: unknown = JSON.parse(Buffer.concat([d.update(ham.subarray(28)), d.final()]).toString("utf8"));
    if (!akisMi(j)) return null;
    const { v: _v, ...a } = j;
    void _v;
    return a;
  } catch {
    return null;
  }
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
  return { adim: a.dogrulama.kayitli ? "pin" : "kayit", neden: null };
}

/** Telefon adımına dönüş nedenleri (adreste yalnız bu anahtar; numara ya da kod değil). */
export type Neden = "kod" | "bilet" | "cihaz";

export const ADIM_YOLU: Record<AkisAmaci, Record<Adim, string>> = {
  giris: { telefon: "/giris/telefon", kod: "/giris/kod", kayit: "/giris/kayit", pin: "/giris/pin", "yeni-pin": "/pin-sifirla/yeni" },
  sifirla: { telefon: "/pin-sifirla", kod: "/pin-sifirla/kod", kayit: "/giris/kayit", pin: "/giris/pin", "yeni-pin": "/pin-sifirla/yeni" },
};
