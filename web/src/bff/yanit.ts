import "server-only";
import type { BffKodu, ProblemDetails } from "@/lib/hata";
import type { ArkaYanit, Tokenlar } from "./arka";
import type { Ayarlar } from "./ayarlar";
import { CEREZ, cerezSil, cerezYaz } from "./cerezler";
import { etkinlikDegeri } from "./kilit";
import { enGuncel, iptalMi } from "./oturum";

/** BFF'nin kendi hata gövdesi; backend'in ProblemDetails biçimiyle aynı ("code" alanı). */
export function problem(durum: number, kod: BffKodu, baslik: string): ArkaYanit {
  const govde: ProblemDetails = { status: durum, title: baslik, code: kod };
  return {
    durum,
    govde: JSON.stringify(govde),
    icerik: "application/problem+json; charset=utf-8",
  };
}

export const OTURUM_BITTI = () => problem(401, "session_expired", "Oturumun süresi doldu. Tekrar giriş yap.");
export const KILITLI = () => problem(423, "locked", "Uygulama kilitli. Devam etmek için PIN'ini gir.");
export const ULASILAMADI = () => problem(502, "backend_unavailable", "Sunucuya şu an ulaşılamıyor. Biraz sonra tekrar dene.");
export const BULUNAMADI = () => problem(404, "not_found", "Bulunamadı.");
export const KOKEN_RED = () => problem(403, "origin_rejected", "İstek reddedildi.");
export const AKIS_BITTI = () =>
  problem(400, "flow_expired", "Doğrulamanın süresi doldu. Telefon numaranı yeniden girip yeni kod iste.");

/** Yanıta eklenecek çerezleri toplar. */
export class Cerezler {
  private readonly satirlar: string[] = [];
  constructor(private readonly a: Ayarlar) {}

  yaz(ad: string, deger: string, omurSn?: number) {
    this.satirlar.push(cerezYaz(ad, deger, { guvenli: this.a.guvenli, omurSn }));
  }

  sil(ad: string) {
    this.satirlar.push(cerezSil(ad, this.a.guvenli));
  }

  /**
   * Yeni token'lar. Zincir iptal edildiyse (çıkış/yeniden giriş) hiçbir şey yazılmaz. Yazılan her zaman
   * zincirin en günceli: yanıtlar sıra dışı gelse de tarayıcıda eski token kalmasın.
   */
  tokenlar(t: Tokenlar) {
    if (iptalMi(t.yenileme)) return;
    const son = enGuncel(t.yenileme) ?? t;
    const simdi = Date.now();
    this.yaz(CEREZ.erisim, son.erisim, (son.erisimBitis - simdi) / 1000 - 10);
    this.yaz(CEREZ.yenileme, son.yenileme, (son.yenilemeBitis - simdi) / 1000);
  }

  etkin(ms: number) {
    this.yaz(CEREZ.etkin, etkinlikDegeri(ms, this.a.anahtar.etkinlik));
  }

  oturumuTemizle() {
    this.sil(CEREZ.erisim);
    this.sil(CEREZ.yenileme);
    this.sil(CEREZ.etkin);
    this.sil(CEREZ.bilet);
    this.sil(CEREZ.ad);
  }

  yanit(r: ArkaYanit): Response {
    const basliklar = new Headers({ "cache-control": "no-store" });
    if (r.icerik) basliklar.set("content-type", r.icerik);
    for (const s of this.satirlar) basliklar.append("set-cookie", s);
    const govdesiz = r.durum === 204 || r.durum === 304;
    return new Response(govdesiz ? null : r.govde, { status: r.durum, headers: basliklar });
  }
}

export function guvenliYontem(yontem: string) {
  return yontem === "GET" || yontem === "HEAD";
}

/** Durum değiştiren isteklerde Origin izin listesinde olmalı (yoksa da red). */
export function kokenUygun(istek: Request, a: Ayarlar): boolean {
  const koken = istek.headers.get("origin");
  return koken !== null && a.kokenler.includes(koken);
}
