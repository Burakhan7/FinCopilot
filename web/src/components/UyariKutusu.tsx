import { Ikon } from "./Ikon";
import s from "./UyariKutusu.module.css";

export interface UyariKutusuOzellik {
  /** risk: warning/critical (kırmızı çerçeve); bilgi: info. */
  onem: "risk" | "bilgi";
  /** Backend'in title/text alanı aynen. */
  baslik: string;
  metin?: string;
  /** Neden geldiği (backend'den). */
  neden?: string;
  eylem?: React.ReactNode;
}

export function UyariKutusu({ onem, baslik, metin, neden, eylem }: UyariKutusuOzellik) {
  return (
    <section className={[s.kutu, onem === "risk" && s.risk].filter(Boolean).join(" ")} role={onem === "risk" ? "alert" : undefined}>
      <div className={s.ic}>
        <span className={s.simge}>
          <Ikon ad={onem === "risk" ? "uyari" : "bilgi"} etiket={onem === "risk" ? "Uyarı" : "Bilgi"} />
        </span>
        <div>
          <p className={s.baslik}>{baslik}</p>
          {metin && <p className={s.metin}>{metin}</p>}
          {neden && <span className={s.neden}>{neden}</span>}
          {eylem && <div className={s.eylem}>{eylem}</div>}
        </div>
      </div>
    </section>
  );
}
