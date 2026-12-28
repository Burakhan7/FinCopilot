import type { Metadata } from "next";
import { GirisCercevesi } from "@/components/Giris/GirisCercevesi";
import { KodFormu } from "@/components/Giris/KodFormu";
import { adimSayfasi } from "@/bff/akisSayfasi";

export const metadata: Metadata = { title: "Kodu gir" };

export default async function Kod() {
  const g = await adimSayfasi("/giris/kod", "giris");
  return (
    <GirisCercevesi baslik="Kodu gir" alt={`${g.telefonMaskeli} numarasına gönderdik.`} geri={{ href: "/giris/telefon", metin: "Numarayı değiştir" }}>
      <KodFormu amac="giris" kodKalanMs={g.kodKalanMs} yenidenMs={g.yenidenMs} />
    </GirisCercevesi>
  );
}
