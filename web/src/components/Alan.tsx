"use client";
import { type InputHTMLAttributes, useId } from "react";
import s from "./Alan.module.css";

export interface AlanOzellik extends InputHTMLAttributes<HTMLInputElement> {
  etiket: string;
  yardim?: string;
  /** Doğrulama hatası (ApiHatasi.alanlar ya da istemci kontrolü). */
  hata?: string | null;
}

export function Alan({ etiket, yardim, hata, id, ...kalan }: AlanOzellik) {
  const uretilen = useId();
  const kimlik = id ?? uretilen;
  const aciklama = [yardim && `${kimlik}-yardim`, hata && `${kimlik}-hata`].filter(Boolean).join(" ") || undefined;
  return (
    <div className={s.alan}>
      <label className={s.etiket} htmlFor={kimlik}>
        {etiket}
      </label>
      <input id={kimlik} className={s.giris} aria-invalid={hata ? true : undefined} aria-describedby={aciklama} {...kalan} />
      {yardim && (
        <small id={`${kimlik}-yardim`} className={s.yardim}>
          {yardim}
        </small>
      )}
      {hata && (
        <small id={`${kimlik}-hata`} className={s.hata}>
          {hata}
        </small>
      )}
    </div>
  );
}
