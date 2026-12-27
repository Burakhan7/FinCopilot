import type { Metadata } from "next";
import { BosHal } from "@/components/Hal";
import { SayfaBasligi } from "@/components/SayfaBasligi";

export const metadata: Metadata = { title: "Hareketler" };

export default function Sayfa() {
  return (
    <>
      <SayfaBasligi baslik="Hareketler" />
      <BosHal baslik="Hareketlerin burada listelenecek" metin="Bu ekran W4 adımında gelecek." />
    </>
  );
}
