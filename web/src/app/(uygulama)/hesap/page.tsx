import type { Metadata } from "next";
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
      <BosHal baslik="Bankaların ve ayarların burada olacak" metin="Bu ekran W8 adımında gelecek." />
    </>
  );
}
