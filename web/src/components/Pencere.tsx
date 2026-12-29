"use client";
import { useCallback, useEffect, useId, useRef, useState } from "react";
import { Ikon } from "./Ikon";
import s from "./Pencere.module.css";

export interface PencereOzellik {
  acik: boolean;
  kapat: () => void;
  baslik: string;
  children: React.ReactNode;
  eylemler?: React.ReactNode;
}

/**
 * Yerel <dialog>: odak tuzağı ve Esc tarayıcıdan; zemine tıklayınca kapanır. Mobilde alttan açılır. Başlık ve eylemler
 * sabit, yalnız gövde kayar (alçak ekranda düğme kesilmez).
 */
// Pencere dışında son odaklanan öğe: adrese bağlı pencere açılırken yönlendirme odağı body'ye bırakabilir.
let sonOdak: HTMLElement | null = null;
if (typeof document !== "undefined")
  document.addEventListener(
    "focusin",
    (e) => {
      if (e.target instanceof HTMLElement && !e.target.closest("dialog")) sonOdak = e.target;
    },
    true,
  );

function odagiGeriVer(acan: React.RefObject<HTMLElement | null>) {
  const e = acan.current;
  acan.current = null;
  if (!e) return;
  // Yönlendirmenin odak işinden sonra; açan öğe hâlâ sayfadaysa ve odak başka bir alana geçmediyse.
  setTimeout(() => {
    const simdi = document.activeElement;
    if (e.isConnected && (!simdi || simdi === document.body || !simdi.closest("main, header, nav, dialog")))
      e.focus({ preventScroll: true });
  }, 0);
}

export function Pencere({ acik, kapat, baslik, children, eylemler }: PencereOzellik) {
  const ref = useRef<HTMLDialogElement>(null);
  const baslikId = useId();

  // Açan öğe: pencere kapanınca (ya da adres değişip pencere kaldırılınca) odak ona döner. Yerel <dialog> bunu yalnız
  // close()'da yapar; adrese bağlı pencereler kapanırken kaldırılır, yönlendirme de odağı değiştirebilir.
  const acan = useRef<HTMLElement | null>(null);
  useEffect(() => {
    const d = ref.current;
    if (!d) return;
    if (acik && !d.open) {
      const etkin = document.activeElement;
      acan.current = etkin instanceof HTMLElement && etkin !== document.body && !etkin.closest("dialog") ? etkin : sonOdak;
      d.showModal?.();
    }
    if (!acik && d.open) {
      d.close();
      odagiGeriVer(acan);
    }
  }, [acik]);
  // Gövde kaydırılabiliyor ve sonuna gelinmediyse altta gölge + "Devamı aşağıda" (uzun pencerede eylemler ve bilgiler
  // aşağıda kalınca kaydırılabildiği anlaşılsın).
  const govde = useRef<HTMLDivElement>(null);
  const [devami, setDevami] = useState(false);
  const olc = useCallback(() => {
    const g = govde.current;
    setDevami(!!g && g.scrollHeight - g.clientHeight - g.scrollTop > 24);
  }, []);
  useEffect(() => {
    const g = govde.current;
    if (!acik || !g) return;
    olc();
    const ro = new ResizeObserver(olc);
    ro.observe(g);
    for (const c of Array.from(g.children)) ro.observe(c);
    const mo = new MutationObserver(olc);
    mo.observe(g, { childList: true, subtree: true });
    return () => (ro.disconnect(), mo.disconnect());
  }, [acik, olc]);

  useEffect(() => {
    const d = ref.current;
    // Gerçekten kaldırıldıysa (StrictMode'un deneme temizliğinde öğe sayfada kalır).
    return () => void setTimeout(() => d && !d.isConnected && odagiGeriVer(acan), 0);
  }, []);

  return (
    <dialog
      ref={ref}
      className={s.pencere}
      aria-labelledby={baslikId}
      onCancel={(e) => {
        e.preventDefault();
        kapat();
      }}
      onClick={(e) => {
        if (e.target === ref.current) kapat();
      }}
    >
      <div className={s.ic}>
        <div className={s.ust}>
          <h2 id={baslikId} className={s.baslik}>
            {baslik}
          </h2>
          <button type="button" className={s.kapat} onClick={kapat} aria-label="Kapat">
            <Ikon ad="kapat" />
          </button>
        </div>
        <div className={s.govdeKap}>
          <div ref={govde} className={s.govde} onScroll={olc}>
            {children}
          </div>
          {devami && (
            <button
              type="button"
              className={s.devami}
              data-devami=""
              onClick={() => govde.current?.scrollBy({ top: govde.current.clientHeight * 0.8, behavior: "smooth" })}
            >
              Devamı aşağıda
              <Ikon ad="asagi" boyut={18} />
            </button>
          )}
        </div>
        {eylemler && <div className={s.eylemler}>{eylemler}</div>}
      </div>
    </dialog>
  );
}
