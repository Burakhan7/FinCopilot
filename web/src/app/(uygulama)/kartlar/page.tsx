import type { Metadata } from "next";
import { BosHal } from "@/components/Hal";
import { SayfaBasligi } from "@/components/SayfaBasligi";

export const metadata: Metadata = { title: "Kartlar" };

export default function Sayfa() {
  return (
    <>
      <SayfaBasligi baslik="Kartlar" />
      <BosHal baslik="Kartların burada görünecek" metin="Bu ekran W5 adımında gelecek." />
    </>
  );
}
