import type { Metadata } from "next";
import { BankaBaglaKarti } from "@/components/Banka/BankaBaglaKarti";
import { BosHal } from "@/components/Hal";
import { SayfaBasligi } from "@/components/SayfaBasligi";

export const metadata: Metadata = { title: "Bugün" };

export default function Bugun() {
  return (
    <>
      <SayfaBasligi baslik="Bugün" />
      <BankaBaglaKarti />
      <BosHal baslik="Bugünkü özetin burada olacak" metin="Bu ekran W3 adımında gelecek." />
    </>
  );
}
