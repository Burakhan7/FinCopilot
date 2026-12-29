"use client";
import { useEffect, useId, useRef } from "react";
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
export function Pencere({ acik, kapat, baslik, children, eylemler }: PencereOzellik) {
  const ref = useRef<HTMLDialogElement>(null);
  const baslikId = useId();

  useEffect(() => {
    const d = ref.current;
    if (!d) return;
    if (acik && !d.open) d.showModal?.();
    if (!acik && d.open) d.close();
  }, [acik]);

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
        <div className={s.govde}>{children}</div>
        {eylemler && <div className={s.eylemler}>{eylemler}</div>}
      </div>
    </dialog>
  );
}
