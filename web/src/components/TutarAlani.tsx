"use client";
import { useId } from "react";
import type { TutarSonucu } from "@/lib/kartlar";

/**
 * Türkçe tutar alanı (W5 "Hangi kartla alayım?" ve W6 "Bu harcamayı kaldırır mıyım?"): ayrıştırma `tutarAyristir`'te,
 * hata metni çağıranın yerinde (alanın altında, `aciklamaId`). Görünüş çağıranın sınıfından (`className`: etiket + alan).
 */
export function TutarAlani({
  deger,
  degistir,
  sonuc,
  aciklamaId,
  className,
  etiket = "Tutar",
  placeholder = "6.000",
}: {
  deger: string;
  degistir: (v: string) => void;
  sonuc: TutarSonucu;
  aciklamaId?: string;
  className?: string;
  etiket?: string;
  placeholder?: string;
}) {
  const id = useId();
  return (
    <label className={className} htmlFor={id}>
      <span>{etiket}</span>
      <input
        id={id}
        inputMode="decimal"
        autoComplete="off"
        placeholder={placeholder}
        value={deger}
        onChange={(e) => degistir(e.target.value)}
        aria-invalid={sonuc.tur === "hata"}
        aria-describedby={aciklamaId}
      />
    </label>
  );
}
