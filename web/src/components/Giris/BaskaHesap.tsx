"use client";
import { useState } from "react";
import { kimlikIste } from "@/lib/kimlikIstemcisi";
import { cikisYapildi } from "@/lib/oturumOlaylari";
import { Dugme } from "../Dugme";
import { Pencere } from "../Pencere";
import s from "./Giris.module.css";

/** Çıkış onayı (kilit ekranında "Başka hesapla gir", Hesap sayfasında "Çıkış yap"). */
export function CikisOnayi({
  dugme,
  baslik,
  metin,
  bagGibi,
}: {
  dugme: string;
  baslik: string;
  metin: string;
  bagGibi?: boolean;
}) {
  const [acik, setAcik] = useState(false);
  const [bekliyor, setBekliyor] = useState(false);
  const [hata, setHata] = useState<string | null>(null);

  async function cik() {
    setBekliyor(true);
    setHata(null);
    const r = await kimlikIste("logout");
    if (r.tamam) {
      cikisYapildi();
      return;
    }
    setBekliyor(false);
    setHata("Çıkış yapılamadı: sunucuya ulaşılamadı. Bağlantını kontrol edip tekrar dene.");
  }

  return (
    <>
      {bagGibi ? (
        <button type="button" className={s.bagDugme} onClick={() => setAcik(true)}>
          {dugme}
        </button>
      ) : (
        <Dugme tur="cerceveli" onClick={() => setAcik(true)}>
          {dugme}
        </Dugme>
      )}
      <Pencere
        acik={acik}
        kapat={() => !bekliyor && setAcik(false)}
        baslik={baslik}
        eylemler={
          <>
            <Dugme tur="cerceveli" onClick={() => setAcik(false)} disabled={bekliyor}>
              Vazgeç
            </Dugme>
            <Dugme tur="kirmizi" onClick={() => void cik()} yukleniyor={bekliyor}>
              Çıkış yap
            </Dugme>
          </>
        }
      >
        <p>{metin}</p>
        {hata && (
          <p className={[s.mesaj, s.hataMesaji].join(" ")} role="alert">
            {hata}
          </p>
        )}
      </Pencere>
    </>
  );
}
