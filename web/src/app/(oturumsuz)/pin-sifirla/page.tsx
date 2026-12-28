import type { Metadata } from "next";
import { GirisCercevesi, GirisMesaji } from "@/components/Giris/GirisCercevesi";
import { TelefonFormu } from "@/components/Giris/TelefonFormu";
import { telefonSayfasi } from "@/bff/akisSayfasi";
import { NEDEN_METNI } from "@/lib/kimlikIstemcisi";
import { type Sorgu, sorguDegeri } from "@/lib/sorgu";

export const metadata: Metadata = { title: "PIN sıfırlama" };

/** Kilitliyken de oturum açıkken de açılır; vazgeçen kullanıcı geldiği yere döner (oturum bozulmaz). */
export default async function PinSifirla({ searchParams }: { searchParams: Sorgu }) {
  const neden = await sorguDegeri(searchParams, "neden");
  const { telefon, hal } = await telefonSayfasi();
  const geri = hal === "kilitli" ? "/kilit" : hal === "acik" ? "/" : "/giris";
  return (
    <GirisCercevesi baslik="PIN'ini sıfırla" alt="Kayıtlı numarana 6 haneli bir kod göndereceğiz." geri={{ href: geri, metin: "Vazgeç" }}>
      <GirisMesaji tur="bilgi">PIN&apos;i sıfırladığında bütün cihazlardaki oturumların kapanır; diğer cihazlarda yeniden giriş yaparsın.</GirisMesaji>
      {neden && NEDEN_METNI[neden] && <GirisMesaji tur="bilgi">{NEDEN_METNI[neden]}</GirisMesaji>}
      <TelefonFormu amac="sifirla" ilkDeger={telefon} donus={null} />
    </GirisCercevesi>
  );
}
