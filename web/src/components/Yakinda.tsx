import { Etiket } from "./Etiket";
import s from "./Yakinda.module.css";

/**
 * Backend'de karşılığı olmayan özellik (plan C5, §2.6): örnek veriyle durur, tıklanmaz, "Yakında" taşır.
 * Verisi yalnız src/lib/gostermelik.ts'ten gelir.
 */
export function Yakinda({ children, aciklama, satirIci }: { children: React.ReactNode; aciklama?: string; satirIci?: boolean }) {
  return (
    <div className={[s.yakinda, satirIci && s.satirIci].filter(Boolean).join(" ")} data-yakinda="">
      <div className={s.ic} inert aria-hidden="true">
        {children}
      </div>
      <div className={s.etiket}>
        <Etiket>Yakında</Etiket>
        {aciklama && <span>{aciklama}</span>}
      </div>
    </div>
  );
}
