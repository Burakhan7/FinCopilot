import Link from "next/link";
import { Ikon } from "../Ikon";
import s from "./Giris.module.css";

/**
 * Giriş ekranlarının ortak çerçevesi (mock.html .flow): üstte logo ya da geri bağlantısı (ikisi de aynı yükseklikte bir
 * satırda, başlık hep aynı yerden başlar), tek sütun. `cizgi`: logonun altında elle çizilmiş çizgi (mock.html SWOOSH;
 * karşılama, PIN ile giriş, kilit). Üst menüdeki logo çizgisiz.
 */
export function GirisCercevesi({
  baslik,
  alt,
  geri,
  dar,
  buyukBaslik,
  cizgi,
  children,
}: {
  baslik: string;
  alt?: React.ReactNode;
  geri?: { href: string; metin: string };
  dar?: boolean;
  buyukBaslik?: boolean;
  cizgi?: boolean;
  children: React.ReactNode;
}) {
  return (
    <main className={s.sayfa}>
      <div className={[s.ic, dar && s.dar].filter(Boolean).join(" ")}>
        <div className={s.ust}>
          {geri ? (
            <Link href={geri.href} className={s.geri} replace>
              <Ikon ad="geri" boyut={20} />
              {geri.metin}
            </Link>
          ) : (
            <span className={s.logo}>
              FinCopilot
              {cizgi && (
                <svg className={s.cizgi} viewBox="0 0 300 10" preserveAspectRatio="none" aria-hidden="true" focusable="false">
                  <path d="M2 7C90 4 210 3 298 5" stroke="currentColor" strokeWidth="4" fill="none" strokeLinecap="round" />
                </svg>
              )}
            </span>
          )}
        </div>
        <h1 className={[s.baslik, buyukBaslik && s.baslikBuyuk].filter(Boolean).join(" ")}>{baslik}</h1>
        {alt && <p className={s.alt}>{alt}</p>}
        {children}
      </div>
    </main>
  );
}

/** Ekran mesajı: hata role=alert, bilgi role=status. */
export function GirisMesaji({ tur, children }: { tur: "hata" | "bilgi"; children: React.ReactNode }) {
  return (
    <p className={[s.mesaj, tur === "hata" ? s.hataMesaji : s.bilgiMesaji].join(" ")} role={tur === "hata" ? "alert" : "status"}>
      {children}
    </p>
  );
}
