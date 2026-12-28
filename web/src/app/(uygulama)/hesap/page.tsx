import type { Metadata } from "next";
import { CikisOnayi } from "@/components/Giris/BaskaHesap";
import { BosHal } from "@/components/Hal";
import { SayfaBasligi } from "@/components/SayfaBasligi";
import { TemaSecici } from "@/components/TemaSecici";

export const metadata: Metadata = { title: "Hesap" };

export default function Hesap() {
  return (
    <>
      <SayfaBasligi baslik="Hesap" />
      <section style={{ margin: "0 0 12px" }}>
        <h2 className="baslik2">Görünüm</h2>
        <TemaSecici />
      </section>
      {/* W8'e kadar geçici yer: Hesap ekranı gelince oturum bölümüne taşınır. */}
      <section style={{ margin: "0 0 24px" }}>
        <h2 className="baslik2">Oturum</h2>
        <CikisOnayi
          dugme="Çıkış yap"
          baslik="Çıkış yapılsın mı?"
          metin="Bu tarayıcıdaki oturumun kapanır. Tekrar girmek için telefon numaran, SMS kodu ve PIN'in gerekir."
        />
      </section>
      <BosHal baslik="Bankaların ve ayarların burada olacak" metin="Bu ekran W8 adımında gelecek." />
    </>
  );
}
