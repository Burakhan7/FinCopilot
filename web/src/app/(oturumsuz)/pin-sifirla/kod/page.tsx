import type { Metadata } from "next";
import { GirisCercevesi } from "@/components/Giris/GirisCercevesi";
import { KodFormu } from "@/components/Giris/KodFormu";
import { adimSayfasi } from "@/bff/akisSayfasi";

export const metadata: Metadata = { title: "Kodu gir" };

export default async function SifirlaKod() {
  const g = await adimSayfasi("/pin-sifirla/kod", "sifirla");
  return (
    <GirisCercevesi baslik="Kodu gir" alt={`${g.telefonMaskeli} numarasına gönderdik.`} geri={{ href: "/pin-sifirla", metin: "Numarayı değiştir" }}>
      <KodFormu amac="sifirla" kodKalanMs={g.kodKalanMs} yenidenMs={g.yenidenMs} />
    </GirisCercevesi>
  );
}
