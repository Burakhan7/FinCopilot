import type { Metadata } from "next";
import { BosHal } from "@/components/Hal";
import { SayfaBasligi } from "@/components/SayfaBasligi";

export const metadata: Metadata = { title: "Takvim" };

export default function Sayfa() {
  return (
    <>
      <SayfaBasligi baslik="Takvim" />
      <BosHal baslik="Ödeme takvimin burada olacak" metin="Bu ekran W7 adımında gelecek." />
    </>
  );
}
