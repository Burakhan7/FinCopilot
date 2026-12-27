import type { Metadata } from "next";
import { BosHal } from "@/components/Hal";
import { SayfaBasligi } from "@/components/SayfaBasligi";

export const metadata: Metadata = { title: "Bugün" };

export default function Bugun() {
  return (
    <>
      <SayfaBasligi baslik="Bugün" />
      <BosHal baslik="Bugünkü özetin burada olacak" metin="Bu ekran W3 adımında gelecek." />
    </>
  );
}
