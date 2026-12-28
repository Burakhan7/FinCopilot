import "server-only";
import { createCipheriv, createDecipheriv, randomBytes } from "node:crypto";

/**
 * Şifreli httpOnly çerez değeri: AES-256-GCM (iv | etiket | metin, base64url). Anahtar her çerez için HKDF ile ayrı
 * amaçla türetilir (ayarlar.ts): bir çerezin anahtarıyla başkası çözülemez. Sürüm alanı (v) biçim değişince eski
 * çerezleri geçersiz kılar.
 */
export function sifrele(deger: object, surum: number, anahtar: Buffer): string {
  const iv = randomBytes(12);
  const c = createCipheriv("aes-256-gcm", anahtar, iv);
  const metin = Buffer.concat([c.update(JSON.stringify({ v: surum, ...deger }), "utf8"), c.final()]);
  return Buffer.concat([iv, c.getAuthTag(), metin]).toString("base64url");
}

/** Bozuk, başka anahtarla şifrelenmiş, başka sürüm ya da biçimi tutmayan değer: null. */
export function coz<T>(deger: string | undefined, surum: number, anahtar: Buffer, bicim: (j: unknown) => j is T): T | null {
  if (!deger) return null;
  try {
    const ham = Buffer.from(deger, "base64url");
    if (ham.length < 29) return null;
    const d = createDecipheriv("aes-256-gcm", anahtar, ham.subarray(0, 12));
    d.setAuthTag(ham.subarray(12, 28));
    const j = JSON.parse(Buffer.concat([d.update(ham.subarray(28)), d.final()]).toString("utf8")) as { v?: unknown } | null;
    if (!j || typeof j !== "object" || j.v !== surum) return null;
    const { v: _v, ...geri } = j;
    void _v;
    return bicim(geri) ? geri : null;
  } catch {
    return null;
  }
}
