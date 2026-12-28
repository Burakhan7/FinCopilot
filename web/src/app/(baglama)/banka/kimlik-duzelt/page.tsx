import type { Metadata } from "next";
import { KodIste, YeniKimlikFormu } from "@/components/Banka/KimlikDuzelt";
import { GirisCercevesi, GirisMesaji } from "@/components/Giris/GirisCercevesi";
import { KodFormu } from "@/components/Giris/KodFormu";
import { kimlikDuzeltAdimi } from "@/bff/akisSayfasi";
import { NEDEN_METNI } from "@/lib/kimlikIstemcisi";
import { type Sorgu, sorguDegeri } from "@/lib/sorgu";

export const metadata: Metadata = { title: "Kimlik numaramı düzelt" };

/**
 * Kimlik numarası düzeltme (iptal kodu 08 sonrası): oturumdaki numaraya SMS → kod → yeni numara + PIN. Adım şifreli
 * akış çerezinden (W1 ile aynı); numara backend'den (/me), istemciden alınmaz.
 */
export default async function KimlikDuzelt({ searchParams }: { searchParams: Sorgu }) {
  const d = await kimlikDuzeltAdimi();
  const neden = d.neden ?? (await sorguDegeri(searchParams, "neden"));
  const geri = { href: "/banka", metin: "Bankalar" };

  if (d.adim === "kod")
    return (
      <GirisCercevesi baslik="Kodu gir" alt={`${d.telefonMaskeli} numarasına gönderdik.`} geri={geri} dar>
        <KodFormu amac="tckn" kodKalanMs={d.kodKalanMs} yenidenMs={d.yenidenMs} />
      </GirisCercevesi>
    );
  if (d.adim === "numara")
    return (
      <GirisCercevesi baslik="Yeni kimlik numaran" alt="Bankana kayıtlı T.C. kimlik numaranı ve PIN'ini gir." geri={geri} dar>
        <YeniKimlikFormu />
      </GirisCercevesi>
    );
  return (
    <GirisCercevesi
      baslik="Kimlik numaramı düzelt"
      alt="Banka, girdiğin kimlik numarasının hesabınla uyuşmadığını söyledi. Değiştirmek için önce kayıtlı numarana SMS kodu göndereceğiz."
      geri={geri}
      dar
    >
      {neden && NEDEN_METNI[neden] && <GirisMesaji tur="bilgi">{NEDEN_METNI[neden]}</GirisMesaji>}
      <KodIste />
    </GirisCercevesi>
  );
}
