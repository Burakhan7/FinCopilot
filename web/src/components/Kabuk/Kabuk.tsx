import Link from "next/link";
import { Ikon } from "../Ikon";
import { EtkinlikBildirimi } from "./EtkinlikBildirimi";
import { MenuBaglantilari } from "./MenuBaglantilari";
import s from "./Kabuk.module.css";

/**
 * Üst menü kabuğu. Son eşitleme, eşitle ve uyarı düğmeleri W3'e kadar veriye bağlı değil ("—", pasif).
 */
export function Kabuk({ children }: { children: React.ReactNode }) {
  return (
    <>
      <EtkinlikBildirimi />
      <header className={s.ust}>
        <Link href="/" className={s.logo} aria-label="FinCopilot, Bugün">
          FinCopilot
        </Link>
        <MenuBaglantilari sinif={s.menu} />
        <div className={s.sag}>
          <span className={s.esitleme}>Son eşitleme —</span>
          <button type="button" className={s.simgeDugme} disabled aria-label="Şimdi eşitle (yakında)">
            <Ikon ad="esitle" />
          </button>
          <button type="button" className={s.simgeDugme} disabled aria-label="Uyarılar (yakında)">
            <Ikon ad="zil" />
          </button>
        </div>
      </header>
      <main className={s.icerik}>
        <div className={s.ic}>{children}</div>
      </main>
    </>
  );
}
