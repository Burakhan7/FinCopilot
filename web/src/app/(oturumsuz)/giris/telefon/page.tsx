import type { Metadata } from "next";
import { GirisCercevesi, GirisMesaji } from "@/components/Giris/GirisCercevesi";
import { TelefonFormu } from "@/components/Giris/TelefonFormu";
import { telefonSayfasi } from "@/bff/akisSayfasi";
import { donuslu, guvenliDonus } from "@/lib/donus";
import { NEDEN_METNI } from "@/lib/kimlikIstemcisi";
import { type Sorgu, sorguDegeri } from "@/lib/sorgu";

export const metadata: Metadata = { title: "Telefon numaran" };

export default async function Telefon({ searchParams }: { searchParams: Sorgu }) {
  const donus = guvenliDonus(await sorguDegeri(searchParams, "donus"));
  const neden = await sorguDegeri(searchParams, "neden");
  const { telefon } = await telefonSayfasi();
  return (
    <GirisCercevesi baslik="Telefon numaran" alt="Bu numaraya 6 haneli bir kod göndereceğiz." geri={{ href: donuslu("/giris", donus), metin: "Geri" }}>
      {neden && NEDEN_METNI[neden] && <GirisMesaji tur="bilgi">{NEDEN_METNI[neden]}</GirisMesaji>}
      <TelefonFormu amac="giris" ilkDeger={telefon} donus={donus} />
    </GirisCercevesi>
  );
}
