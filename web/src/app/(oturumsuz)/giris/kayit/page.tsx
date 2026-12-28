import type { Metadata } from "next";
import { GirisCercevesi, GirisMesaji } from "@/components/Giris/GirisCercevesi";
import { KayitFormu } from "@/components/Giris/KayitFormu";
import { adimSayfasi } from "@/bff/akisSayfasi";
import { type Sorgu, sorguDegeri } from "@/lib/sorgu";

export const metadata: Metadata = { title: "Seni tanıyalım" };

export default async function Kayit({ searchParams }: { searchParams: Sorgu }) {
  const g = await adimSayfasi("/giris/kayit", "giris");
  const kayitsiz = (await sorguDegeri(searchParams, "neden")) === "kayitsiz" || g.amac === "sifirla";
  return (
    <GirisCercevesi baslik="Seni tanıyalım" alt="Uygulamayı her açtığında şifre yerine bu 6 haneli PIN'i soracağız.">
      {kayitsiz && (
        <GirisMesaji tur="bilgi">{`${g.telefonMaskeli} numarasıyla kayıtlı hesap yok. Şimdi hesap oluşturabilirsin.`}</GirisMesaji>
      )}
      <KayitFormu telefonYolu={g.amac === "sifirla" ? "/pin-sifirla" : "/giris/telefon"} />
    </GirisCercevesi>
  );
}
