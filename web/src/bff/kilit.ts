import "server-only";
import { createHmac, timingSafeEqual } from "node:crypto";

/**
 * Kilit (plan §4): son etkinlik zamanı imzalı bir oturum çerezinde durur. Çerez yoksa, imzası tutmuyorsa ya da
 * son etkinlikten bu yana süre geçtiyse kilitli. Süre istemcinin bildirdiği son kullanıcı etkileşimiyle uzar
 * (arka plan yenilemeleri uzatmaz).
 *
 * Başlık mutlak zaman değil, "son etkileşimden beri geçen ms" taşır (istemcide saat değişiminden etkilenmeyen sayaçla
 * ölçülür): bilgisayar saati geri ya da ileri olan kullanıcı da doğru uzatır. Sunucu kendi saatinden çıkarır.
 */
export const ETKINLIK_BASLIGI = "x-fc-etkinlik-once";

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

/**
 * İstemcinin bildirdiği son etkileşim (şimdi − geçen süre); çerezdekinden yeniyse yeni değer, değilse null.
 * Yalnız 0…kilitMs arası tam sayı kabul edilir: eksi, ondalık, bilimsel gösterim ya da kilit süresinden uzunu yok sayılır.
 */
export function kaydir(son: number, baslik: string | null, simdi: number, kilitMs: number): number | null {
  if (!baslik || !/^\d{1,10}$/.test(baslik.trim())) return null;
  const gecen = Number(baslik.trim());
  if (!Number.isSafeInteger(gecen) || gecen > kilitMs) return null;
  const yeni = simdi - gecen;
  return yeni > son ? yeni : null;
}
