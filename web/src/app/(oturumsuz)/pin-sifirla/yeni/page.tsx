import type { Metadata } from "next";
import { GirisCercevesi } from "@/components/Giris/GirisCercevesi";
import { YeniPinFormu } from "@/components/Giris/YeniPinFormu";
import { adimSayfasi } from "@/bff/akisSayfasi";

export const metadata: Metadata = { title: "Yeni PIN" };

export default async function YeniPin() {
  await adimSayfasi("/pin-sifirla/yeni", "sifirla");
  return (
    <GirisCercevesi baslik="Yeni PIN belirle" alt="Kayıtlı numarana gelen kodla kimliğini doğruladık." geri={{ href: "/pin-sifirla", metin: "Geri" }}>
      <YeniPinFormu />
    </GirisCercevesi>
  );
}
