import { Dugme } from "./Dugme";
import { Ikon, type IkonAdi } from "./Ikon";
import s from "./Hal.module.css";

/** Ekranın dört hâli (plan §2.5): yükleniyor, boş, hata; dolu hâli ekranın kendisi. */
export function Iskelet({ satir = 3, etiket = "Yükleniyor" }: { satir?: number; etiket?: string }) {
  return (
    <div className={s.iskelet} role="status" aria-live="polite">
      <span className="gorunmez">{etiket}</span>
      {Array.from({ length: satir }, (_, i) => (
        <div key={i} className={s.blok} aria-hidden="true" />
      ))}
    </div>
  );
}

export function BosHal({ baslik, metin, simge = "bos", eylem }: { baslik: string; metin?: string; simge?: IkonAdi; eylem?: React.ReactNode }) {
  return (
    <div className={s.hal}>
      <span className={s.simge}>
        <Ikon ad={simge} boyut={26} />
      </span>
      <p className={s.baslik}>{baslik}</p>
      {metin && <p className={s.metin}>{metin}</p>}
      {eylem && <div className={s.eylem}>{eylem}</div>}
    </div>
  );
}

/** Hata kırmızı değildir (kırmızı yalnız risk). Metin backend'in başlığı aynen. */
export function HataHal({ baslik = "Şu an gösteremiyoruz", metin, tekrar }: { baslik?: string; metin?: string; tekrar?: () => void }) {
  return (
    <div className={`${s.hal} ${s.hata}`} role="alert">
      <span className={s.simge}>
        <Ikon ad="yok" boyut={26} />
      </span>
      <p className={s.baslik}>{baslik}</p>
      {metin && <p className={s.metin}>{metin}</p>}
      {tekrar && (
        <div className={s.eylem}>
          <Dugme tur="cerceveli" onClick={tekrar}>
            Tekrar dene
          </Dugme>
        </div>
      )}
    </div>
  );
}
