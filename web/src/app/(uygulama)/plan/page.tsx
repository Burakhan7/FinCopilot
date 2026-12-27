import type { Metadata } from "next";
import { BosHal } from "@/components/Hal";
import { SayfaBasligi } from "@/components/SayfaBasligi";

export const metadata: Metadata = { title: "Plan" };

export default function Sayfa() {
  return (
    <>
      <SayfaBasligi baslik="Plan" />
      <BosHal baslik="Nakit akışı planın burada olacak" metin="Bu ekran W6 adımında gelecek." />
    </>
  );
}
