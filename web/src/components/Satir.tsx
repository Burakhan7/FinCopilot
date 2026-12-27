import s from "./Satir.module.css";

export interface SatirOzellik {
  /** Sol kutudaki kısa metin (genelde baş harf). */
  simge: string;
  baslik: React.ReactNode;
  alt?: React.ReactNode;
  deger?: React.ReactNode;
  /** Yalnız risk (kırmızı yalnız risk demektir; normal gider kırmızı olmaz). */
  risk?: boolean;
  onClick?: () => void;
}

export function Satir({ simge, baslik, alt, deger, risk, onClick }: SatirOzellik) {
  const ic = (
    <>
      <span className={[s.simge, risk && s.simgeRisk].filter(Boolean).join(" ")} aria-hidden="true">
        {simge.slice(0, 1).toLocaleUpperCase("tr-TR")}
      </span>
      <span className={s.baslik}>{baslik}</span>
      {alt !== undefined && <span className={s.alt}>{alt}</span>}
      {deger !== undefined && <span className={[s.deger, risk && s.degerRisk].filter(Boolean).join(" ")}>{deger}</span>}
    </>
  );
  return onClick ? (
    <button type="button" className={s.satir} onClick={onClick}>
      {ic}
    </button>
  ) : (
    <div className={s.satir}>{ic}</div>
  );
}
