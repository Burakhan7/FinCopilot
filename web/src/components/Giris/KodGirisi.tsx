"use client";
import { useId } from "react";
import s from "./Giris.module.css";

/**
 * SMS kodu: tek giriş alanı (yapıştırma ve SMS'ten otomatik doldurma: autocomplete=one-time-code), görünümde altı kutu.
 */
export function KodGirisi({
  deger,
  degis,
  hata,
  kapali,
}: {
  deger: string;
  degis: (v: string) => void;
  hata?: string | null;
  kapali?: boolean;
}) {
  const id = useId();
  return (
    <div>
      <label htmlFor={id} className="gorunmez">
        Doğrulama kodu (6 hane)
      </label>
      <div className={[s.kodAlan, hata && s.kodHatali].filter(Boolean).join(" ")}>
        <div className={s.kodKutular} aria-hidden="true">
          {Array.from({ length: 6 }, (_, i) => (
            <span key={i} className={[s.kodKutu, i === Math.min(deger.length, 5) && s.kodSimdiki].filter(Boolean).join(" ")}>
              {deger[i] ?? ""}
            </span>
          ))}
        </div>
        <input
          id={id}
          className={s.kodGiris}
          type="text"
          inputMode="numeric"
          autoComplete="one-time-code"
          pattern="[0-9]*"
          maxLength={6}
          autoFocus
          disabled={kapali}
          value={deger}
          onChange={(e) => degis(e.target.value.replace(/\D/g, "").slice(0, 6))}
          aria-invalid={hata ? true : undefined}
          aria-describedby={hata ? `${id}-hata` : undefined}
        />
      </div>
      {hata && (
        <p id={`${id}-hata`} className="gorunmez">
          {hata}
        </p>
      )}
    </div>
  );
}
