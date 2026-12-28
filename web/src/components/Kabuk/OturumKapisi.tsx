"use client";
import { useEffect, useRef, useState } from "react";
import { etkinlikBildirimiAc, oturumDurumuSor } from "@/lib/api/istemci";
import { dinle, kilitle, oturumBitti } from "@/lib/oturumOlaylari";
import { Dugme } from "../Dugme";
import s from "../Giris/Giris.module.css";

/** Uyanınca iki saat bu kadar ayrışıyorsa ya da süre bitmeye bu kadar yakınsa belirsiz: sunucuya sorulur. */
const PAY_MS = 2_000;
const AG_TEKRAR_MS = 15_000;

type Hal = "acik" | "belirsiz" | "baglanti";

/**
 * Oturum açık sayfaların koruyucusu (istemci). Sunucu kapısı (proxy + yerleşim) sayfayı oturumsuz/kilitliyken hiç
 * göndermez; bu bileşen sayfa açıkken olanları izler:
 *  - 5 dk hareketsizlik: kilide kalan süre dolunca BFF'ye sorulur (bu sekmede etkileşim olduysa bildirilir). Başka
 *    sekmedeki etkinlik çerezi uzattıysa bu sekme kilitlenmez; kilitliyse 423 beklenmeden kilit ekranına geçilir.
 *  - Uyku/arka plan: zamanlayıcılar durabilir, `performance.now()` ilerlemeyebilir. Sekme görünür olunca, pencere odak
 *    alınca ve sayfa geri/ileri önbellekten dönünce süre belirsizse içerik gizlenir, BFF'ye sorulur; yanıt yoksa
 *    içerik kapalı kalır ("Tekrar dene").
 *  - Sayfa geri/ileri önbelleğine girerken içerik gizlenir (anlık görüntüde finans verisi kalmaz).
 *  - Başka sekmede kilit/çıkış: bu sekme de izler.
 */
export function OturumKapisi({ kalanMs, kilitMs, children }: { kalanMs: number; kilitMs: number; children: React.ReactNode }) {
  const [hal, setHal] = useState<Hal>("acik");
  const tekrar = useRef<() => void>(() => {});

  useEffect(() => {
    let plan = { perf: 0, saat: 0, kalan: kalanMs };
    let zaman: ReturnType<typeof setTimeout> | null = null;
    let soruluyor = false;
    let bitti = false;

    const kur = (ms: number) => {
      if (zaman) clearTimeout(zaman);
      plan = { perf: performance.now(), saat: Date.now(), kalan: ms };
      // Sunucuda kilit "süre geçti" (>) ile: biraz sonra sorulur.
      zaman = setTimeout(() => void sor(false), ms + 500);
    };

    async function sor(gizle: boolean) {
      if (soruluyor || bitti) return;
      soruluyor = true;
      if (gizle) setHal("belirsiz");
      try {
        const d = await oturumDurumuSor();
        if (bitti) return;
        if (!d.oturum) {
          bitti = true;
          return void oturumBitti();
        }
        if (d.kilitli) {
          bitti = true;
          return kilitle();
        }
        setHal("acik");
        kur(d.kalanMs);
      } catch {
        // Sunucuya ulaşılamadı: kilit durumu bilinmiyor, içerik kapalı; zamanlayıcıyla kısa süre sonra yeniden.
        setHal("baglanti");
        if (!gizle) kur(AG_TEKRAR_MS);
      } finally {
        soruluyor = false;
      }
    }

    const uyan = (geriOnbellek = false) => {
      const gecenPerf = performance.now() - plan.perf;
      const gecenSaat = Date.now() - plan.saat;
      const kesin =
        !geriOnbellek &&
        gecenPerf >= 0 &&
        gecenSaat >= 0 &&
        Math.abs(gecenPerf - gecenSaat) < PAY_MS &&
        Math.max(gecenPerf, gecenSaat) < plan.kalan - PAY_MS;
      if (!kesin) void sor(true);
    };
    const gorunur = () => {
      if (document.visibilityState === "visible") uyan();
    };
    const odak = () => uyan();
    const goster = (e: PageTransitionEvent) => uyan(e.persisted);
    const gizle = () => setHal("belirsiz");

    tekrar.current = () => void sor(true);
    // Ekran testleri olay göndermeden önce dinleyicilerin kurulduğunu buradan anlar.
    document.documentElement.dataset.oturumKapisi = "hazir";
    etkinlikBildirimiAc(true, kilitMs);
    kur(kalanMs);
    document.addEventListener("visibilitychange", gorunur);
    window.addEventListener("focus", odak);
    window.addEventListener("pageshow", goster);
    window.addEventListener("pagehide", gizle);
    const birak = dinle((m) => {
      if (m.tur === "kilit") {
        bitti = true;
        kilitle(false);
      } else if (m.tur === "cikis") {
        bitti = true;
        void oturumBitti(false);
      }
    });
    return () => {
      bitti = true;
      delete document.documentElement.dataset.oturumKapisi;
      etkinlikBildirimiAc(false);
      if (zaman) clearTimeout(zaman);
      document.removeEventListener("visibilitychange", gorunur);
      window.removeEventListener("focus", odak);
      window.removeEventListener("pageshow", goster);
      window.removeEventListener("pagehide", gizle);
      birak();
    };
  }, [kalanMs, kilitMs]);

  return (
    <>
      {hal !== "acik" && (
        <div className={s.perde} role="status" data-testid="oturum-perdesi">
          {hal === "belirsiz" ? (
            <p>Oturum denetleniyor…</p>
          ) : (
            <div>
              <p>Oturumun denetlenemedi: sunucuya ulaşılamıyor.</p>
              <Dugme onClick={() => tekrar.current()}>Tekrar dene</Dugme>
            </div>
          )}
        </div>
      )}
      <div hidden={hal !== "acik"}>{children}</div>
    </>
  );
}
