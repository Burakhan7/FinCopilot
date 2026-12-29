import Link from "next/link";
import { EsitlemeAlani } from "./EsitlemeAlani";
import { MenuBaglantilari } from "./MenuBaglantilari";
import s from "./Kabuk.module.css";

/** Üst menü kabuğu: logo, menü, eşitleme alanı (son eşitleme, eşitle, uyarı zili; istemci). */
export function Kabuk({ children }: { children: React.ReactNode }) {
  return (
    <>
      <header className={s.ust}>
        <Link href="/" className={s.logo} aria-label="FinCopilot, Bugün">
          FinCopilot
        </Link>
        <MenuBaglantilari sinif={s.menu} />
        <EsitlemeAlani />
      </header>
      <main className={s.icerik}>
        <div className={s.ic}>{children}</div>
      </main>
    </>
  );
}
