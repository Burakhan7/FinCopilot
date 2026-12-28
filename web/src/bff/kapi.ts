import "server-only";
import { guvenliDonus } from "@/lib/donus";
import type { Ayarlar } from "./ayarlar";
import { CEREZ } from "./cerezler";
import { kilitliMi, sonEtkinlik } from "./kilit";
import { iptalMi, oluMu } from "./oturum";

/**
 * Sayfa kapısı (proxy.ts ve (uygulama) yerleşimi): yalnız çerezlere ve BFF'nin bellekteki iptal listesine bakar;
 * token yenilemez, backend'e gitmez. Token'ın backend'de hâlâ geçerli olduğunu veri isteği gösterir (vekil).
 */
export type OturumHali = "yok" | "kilitli" | "acik";

export interface CerezOkuyucu {
  get(ad: string): { value: string } | undefined;
}

/** Kilide kalan süre (ms); oturum yoksa ya da kilitliyse 0. */
export function kilideKalan(c: CerezOkuyucu, a: Ayarlar, simdi = Date.now()): number {
  if (oturumHali(c, a, simdi).hal !== "acik") return 0;
  const son = sonEtkinlik(c.get(CEREZ.etkin)?.value, a.anahtar.etkinlik)!;
  return Math.max(0, a.kilitMs - (simdi - son));
}

export function oturumHali(c: CerezOkuyucu, a: Ayarlar, simdi = Date.now()): { hal: OturumHali; olu: boolean } {
  const rt = c.get(CEREZ.yenileme)?.value;
  if (!rt) return { hal: "yok", olu: false };
  // Çıkış/yeni giriş ya da backend'in reddettiği zincir: silme yanıtı kaybolmuş olsa da oturum sayılmaz.
  if (iptalMi(rt) || oluMu(rt)) return { hal: "yok", olu: true };
  const son = sonEtkinlik(c.get(CEREZ.etkin)?.value, a.anahtar.etkinlik);
  return { hal: kilitliMi(son, simdi, a.kilitMs) ? "kilitli" : "acik", olu: false };
}

export type SayfaTuru = "uygulama" | "giris" | "kilit" | "serbest";

/** /pin-sifirla kilitliyken de oturum açıkken de açık (yarım bırakılan sıfırlama oturumu bozmaz). */
export function sayfaTuru(yol: string): SayfaTuru {
  if (/^\/giris(?:\/|$)/.test(yol)) return "giris";
  if (yol === "/kilit") return "kilit";
  if (/^\/(?:pin-sifirla|stil)(?:\/|$)/.test(yol)) return "serbest";
  return "uygulama";
}

/** Yönlendirme hedefi ya da null (sayfa açılır). `donus` sorgudaki ham değer. */
export function kapiKarari(yol: string, hal: OturumHali, donus: string | null): string | null {
  const tur = sayfaTuru(yol);
  const geri = guvenliDonus(donus);
  const ile = (hedef: string, d: string | null) => (d && d !== "/" ? `${hedef}?donus=${encodeURIComponent(d)}` : hedef);
  switch (tur) {
    case "uygulama":
      if (hal === "yok") return ile("/giris", guvenliDonus(yol));
      if (hal === "kilitli") return ile("/kilit", guvenliDonus(yol));
      return null;
    case "giris":
      if (hal === "acik") return geri ?? "/";
      if (hal === "kilitli") return ile("/kilit", geri);
      return null;
    case "kilit":
      if (hal === "yok") return ile("/giris", geri);
      if (hal === "acik") return geri ?? "/";
      return null;
    case "serbest":
      return null;
  }
}
