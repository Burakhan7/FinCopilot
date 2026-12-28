import Link from "next/link";
import { Ikon } from "../Ikon";
import s from "./Giris.module.css";

/** Giriş ekranlarının ortak çerçevesi (mock.html .flow): üstte logo ya da geri bağlantısı, tek sütun. */
export function GirisCercevesi({
  baslik,
  alt,
  geri,
  dar,
  buyukBaslik,
  children,
}: {
  baslik: string;
  alt?: React.ReactNode;
  geri?: { href: string; metin: string };
  dar?: boolean;
  buyukBaslik?: boolean;
  children: React.ReactNode;
}) {
  return (
    <main className={s.sayfa}>
      <div className={[s.ic, dar && s.dar].filter(Boolean).join(" ")}>
        {geri ? (
          <Link href={geri.href} className={s.geri} replace>
            <Ikon ad="geri" boyut={20} />
            {geri.metin}
          </Link>
        ) : (
          <span className={s.logo}>FinCopilot</span>
        )}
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
