import "server-only";
import { createHmac, timingSafeEqual } from "node:crypto";

/**
 * Kilit (plan §4): son etkinlik zamanı imzalı bir oturum çerezinde durur. Çerez yoksa, imzası tutmuyorsa ya da
 * son etkinlikten bu yana süre geçtiyse kilitli. Süre istemcinin bildirdiği son kullanıcı etkileşimiyle uzar
 * (arka plan yenilemeleri uzatmaz).
 */
export const ETKINLIK_BASLIGI = "x-fc-son-etkinlik";

function imza(ms: number, gizli: Buffer): string {
  return createHmac("sha256", gizli).update(`etkin:${ms}`).digest("base64url");
}

export function etkinlikDegeri(ms: number, gizli: Buffer): string {
  return `${ms}.${imza(ms, gizli)}`;
}

export function sonEtkinlik(deger: string | undefined, gizli: Buffer): number | null {
  if (!deger) return null;
  const [ms, gelen] = deger.split(".");
  const sayi = Number(ms);
  if (!Number.isSafeInteger(sayi) || !gelen) return null;
  const beklenen = Buffer.from(imza(sayi, gizli));
  const verilen = Buffer.from(gelen);
  if (beklenen.length !== verilen.length || !timingSafeEqual(beklenen, verilen)) return null;
  return sayi;
}

export function kilitliMi(son: number | null, simdi: number, kilitMs: number): boolean {
  return son === null || simdi - son > kilitMs || son > simdi + 60_000;
}

/** İstemcinin bildirdiği son etkileşim; çerezdekinden yeniyse (en çok şimdi) yeni değer, değilse null. */
export function kaydir(son: number, baslik: string | null, simdi: number): number | null {
  if (!baslik) return null;
  const bildirilen = Number(baslik);
  if (!Number.isFinite(bildirilen)) return null;
  const yeni = Math.min(simdi, Math.floor(bildirilen));
  return yeni > son ? yeni : null;
}
