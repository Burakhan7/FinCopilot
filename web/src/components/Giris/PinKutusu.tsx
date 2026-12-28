"use client";
import { useId, useSyncExternalStore } from "react";
import { PIN_UZUNLUGU } from "@/lib/kimlikKurallari";
import alan from "../Alan.module.css";
import s from "./Giris.module.css";

const abonelikYok = () => () => {};
const maskeDestekleniyor = () => typeof CSS === "undefined" || CSS.supports("-webkit-text-security", "disc");

/**
 * Kayıt ve PIN sıfırlamada PIN kutusu. type=text + CSS maskesi: tarayıcı bunu parola alanı saymaz, kaydetme önerisi
 * çıkmaz. Maskeyi desteklemeyen tarayıcıda type=password'e düşer (autocomplete=new-password). Parola yöneticisi
 * eklentilerinin doldurma simgesi kapalı (data-1p-ignore, data-lpignore).
 */
export function PinKutusu({
  etiket,
  deger,
  degis,
  yardim,
  hata,
  otomatikOdak,
}: {
  etiket: string;
  deger: string;
  degis: (v: string) => void;
  yardim?: string;
  hata?: string | null;
  otomatikOdak?: boolean;
}) {
  const id = useId();
  const maske = useSyncExternalStore(abonelikYok, maskeDestekleniyor, () => true);
  const aciklama = [yardim && `${id}-yardim`, hata && `${id}-hata`, `${id}-sayac`].filter(Boolean).join(" ");
  return (
    <div className={alan.alan}>
      <label className={alan.etiket} htmlFor={id}>
        {etiket}
      </label>
      <input
        id={id}
        className={[alan.giris, maske && s.pinMaske].filter(Boolean).join(" ")}
        type={maske ? "text" : "password"}
        inputMode="numeric"
        pattern="[0-9]*"
        maxLength={PIN_UZUNLUGU}
        autoComplete={maske ? "off" : "new-password"}
        autoCorrect="off"
        autoCapitalize="off"
        spellCheck={false}
        data-1p-ignore=""
        data-lpignore="true"
        data-bwignore=""
        data-form-type="other"
        autoFocus={otomatikOdak}
        value={deger}
        onChange={(e) => degis(e.target.value.replace(/\D/g, "").slice(0, PIN_UZUNLUGU))}
        aria-invalid={hata ? true : undefined}
        aria-describedby={aciklama}
      />
      <span id={`${id}-sayac`} className="gorunmez" aria-live="polite">
        {`${deger.length} / ${PIN_UZUNLUGU} hane`}
      </span>
      {yardim && (
        <small id={`${id}-yardim`} className={alan.yardim}>
          {yardim}
        </small>
      )}
      {hata && (
        <small id={`${id}-hata`} className={alan.hata}>
          {hata}
        </small>
      )}
    </div>
  );
}
