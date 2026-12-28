import type { Metadata } from "next";
import { GirisCercevesi, GirisMesaji } from "@/components/Giris/GirisCercevesi";
import { PinGovdesi } from "@/components/Giris/PinGirisi";
import { adimSayfasi } from "@/bff/akisSayfasi";
import { type Sorgu, sorguDegeri } from "@/lib/sorgu";

export const metadata: Metadata = { title: "PIN ile giriş" };

export default async function PinGiris({ searchParams }: { searchParams: Sorgu }) {
  const g = await adimSayfasi("/giris/pin", "giris");
  const kayitli = (await sorguDegeri(searchParams, "neden")) === "kayitli";
  return (
    <GirisCercevesi baslik="PIN'ini gir" alt={`${g.telefonMaskeli} numarasıyla giriş yapıyorsun.`} geri={{ href: "/giris/telefon", metin: "Numarayı değiştir" }} dar>
      {kayitli && <GirisMesaji tur="bilgi">Bu numara zaten kayıtlı. PIN&apos;inle giriş yap.</GirisMesaji>}
      <PinGovdesi islem="login" donus={null} telefonYolu="/giris/telefon" />
    </GirisCercevesi>
  );
}
