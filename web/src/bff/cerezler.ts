import "server-only";

/** BFF çerezleri. Hepsi httpOnly; tarayıcı JavaScript'i okuyamaz. */
export const CEREZ = {
  /** Access token (15 dk). */
  erisim: "fc_at",
  /** Refresh token (30 gün, her kullanımda döner). */
  yenileme: "fc_rt",
  /** Cihaz kimliği (kalıcı; çıkışta silinmez). */
  cihaz: "fc_cihaz",
  /** İmzalı son etkinlik zamanı; oturum çerezi (kilit). */
  etkin: "fc_etkin",
  /** SMS doğrulama bileti (10 dk). */
  bilet: "fc_bilet",
  /** Şifreli giriş/PIN sıfırlama akışı (15 dk; akis.ts). */
  akis: "fc_akis",
  /** Kilit ekranı için yalnız ilk ad (kilitliyken /me kapalı); çıkışta silinir. */
  ad: "fc_ad",
  /** Şifreli bekleyen banka bağlantısı (30 dk; banka.ts): consentId, banka, yöntem, banka sayfası. */
  riza: "fc_riza",
  /** Şifreli bankadan dönüş parametreleri (10 dk; banka.ts). Oturum bitince silinmez: girişten sonra sürer. */
  gkd: "fc_gkd",
} as const;

export const CIHAZ_OMRU_SN = 365 * 24 * 3600;

export function cerezleriOku(istek: Request): Record<string, string> {
  const sonuc: Record<string, string> = {};
  const baslik = istek.headers.get("cookie");
  if (!baslik) return sonuc;
  for (const parca of baslik.split(";")) {
    const i = parca.indexOf("=");
    if (i < 1) continue;
    const ad = parca.slice(0, i).trim();
    const deger = parca.slice(i + 1).trim();
    if (!(ad in sonuc)) {
      try {
        sonuc[ad] = decodeURIComponent(deger);
      } catch {
        // bozuk değer: yok sayılır
      }
    }
  }
  return sonuc;
}

export interface CerezSecenek {
  guvenli: boolean;
  /** Yoksa oturum çerezi (tarayıcı kapanınca silinir). */
  omurSn?: number;
}

export function cerezYaz(ad: string, deger: string, s: CerezSecenek): string {
  const parcalar = [`${ad}=${encodeURIComponent(deger)}`, "Path=/", "HttpOnly", "SameSite=Lax"];
  if (s.omurSn !== undefined) parcalar.push(`Max-Age=${Math.max(0, Math.floor(s.omurSn))}`);
  if (s.guvenli) parcalar.push("Secure");
  return parcalar.join("; ");
}

export function cerezSil(ad: string, guvenli: boolean): string {
  return cerezYaz(ad, "", { guvenli, omurSn: 0 });
}
