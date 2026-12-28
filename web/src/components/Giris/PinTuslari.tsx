"use client";
import { useCallback, useEffect, useRef, useState } from "react";
import { PIN_UZUNLUGU } from "@/lib/kimlikKurallari";
import { Ikon } from "../Ikon";
import s from "./Giris.module.css";

/** Gönderimin sonucu: haneler silinsin mi (yanlış PIN) yoksa kalsın mı (ağ hatası: "Tekrar dene"). */
export type PinSonucu = "temizle" | "koru";

/**
 * Ekran tuş takımı (giriş ve kilit). Klavyeden rakam, Backspace ve yapıştırma da çalışır. 6. hanede bir kez gönderilir;
 * istek sürerken ikinci gönderim yok. Ekran okuyucu yalnız hane sayısını duyurur ("3 / 6 hane girildi"), haneyi değil:
 * girilen değer hiçbir giriş alanında durmaz (parola yöneticisi de görmez).
 */
export function PinTuslari({
  gonder,
  kapali,
  tekrarGoster,
}: {
  gonder: (pin: string) => Promise<PinSonucu>;
  /** Hesap kilitli ya da yönlendirme sürüyor. */
  kapali?: boolean;
  /** Ağ hatasından sonra "Tekrar dene" düğmesi (haneler korunur, otomatik tekrar yok). */
  tekrarGoster?: boolean;
}) {
  const [hane, setHaneDurum] = useState("");
  const haneRef = useRef("");
  const setHane = useCallback((v: string) => {
    haneRef.current = v;
    setHaneDurum(v);
  }, []);
  const [gonderiliyor, setGonderiliyor] = useState(false);
  const [hazir, setHazir] = useState(false);
  const ucusta = useRef(false);
  const durgun = kapali || gonderiliyor;

  const yolla = useCallback(
    async (pin: string) => {
      if (ucusta.current || pin.length !== PIN_UZUNLUGU) return;
      ucusta.current = true;
      setGonderiliyor(true);
      try {
        const sonuc = await gonder(pin);
        if (sonuc === "temizle") setHane("");
      } finally {
        ucusta.current = false;
        setGonderiliyor(false);
      }
    },
    [gonder, setHane],
  );

  const ekle = useCallback(
    (rakamlar: string, bastan = false) => {
      if (durgun || ucusta.current) return;
      const h = bastan ? "" : haneRef.current;
      if (h.length >= PIN_UZUNLUGU) return;
      const yeni = (h + rakamlar).slice(0, PIN_UZUNLUGU);
      setHane(yeni);
      if (yeni.length === PIN_UZUNLUGU) void yolla(yeni);
    },
    [durgun, yolla, setHane],
  );
  const sil = useCallback(() => {
    if (!durgun && !ucusta.current) setHane(haneRef.current.slice(0, -1));
  }, [durgun, setHane]);

  useEffect(() => {
    const tus = (e: KeyboardEvent) => {
      if (e.ctrlKey || e.metaKey || e.altKey) return;
      if (e.target instanceof Element && e.target.closest("input, textarea, select, dialog[open]")) return;
      if (/^[0-9]$/.test(e.key)) {
        e.preventDefault();
        ekle(e.key);
      } else if (e.key === "Backspace") {
        e.preventDefault();
        sil();
      }
    };
    const yapistir = (e: ClipboardEvent) => {
      if (e.target instanceof Element && e.target.closest("input, textarea, dialog[open]")) return;
      const rakam = (e.clipboardData?.getData("text") ?? "").replace(/\D/g, "");
      if (!rakam) return;
      e.preventDefault();
      ekle(rakam, true);
    };
    window.addEventListener("keydown", tus);
    window.addEventListener("paste", yapistir);
    // Klavye dinleyicisi kuruldu (testler ve ilk tuşun kaybolmaması için işaret).
    queueMicrotask(() => setHazir(true));
    return () => {
      window.removeEventListener("keydown", tus);
      window.removeEventListener("paste", yapistir);
    };
  }, [ekle, sil]);

  return (
    <div>
      <div className={s.noktalar} aria-hidden="true">
        {Array.from({ length: PIN_UZUNLUGU }, (_, i) => (
          <i key={i} className={[s.nokta, i < hane.length && s.dolu].filter(Boolean).join(" ")} />
        ))}
      </div>
      <p className="gorunmez" aria-live="polite" aria-atomic="true" data-testid="pin-sayac">
        {`${hane.length} / ${PIN_UZUNLUGU} hane girildi`}
      </p>
      <div className={s.tuslar} role="group" aria-label="PIN tuş takımı" data-hazir={hazir || undefined}>
        {["1", "2", "3", "4", "5", "6", "7", "8", "9"].map((r) => (
          <button key={r} type="button" className={s.tus} onClick={() => ekle(r)} disabled={durgun}>
            {r}
          </button>
        ))}
        <span className={[s.tus, s.tusBos].join(" ")} aria-hidden="true" />
        <button type="button" className={s.tus} onClick={() => ekle("0")} disabled={durgun}>
          0
        </button>
        <button type="button" className={s.tus} onClick={sil} disabled={durgun || hane.length === 0} aria-label="Son haneyi sil">
          <Ikon ad="sil" boyut={26} />
        </button>
      </div>
      {tekrarGoster && hane.length === PIN_UZUNLUGU && (
        <div className={s.ortala}>
          <button type="button" className={s.bagDugme} onClick={() => void yolla(hane)} disabled={gonderiliyor}>
            Tekrar dene
          </button>
        </div>
      )}
    </div>
  );
}
