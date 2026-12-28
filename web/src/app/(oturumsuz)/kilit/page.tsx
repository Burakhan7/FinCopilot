import type { Metadata } from "next";
import { cookies } from "next/headers";
import { CikisOnayi } from "@/components/Giris/BaskaHesap";
import { GirisCercevesi } from "@/components/Giris/GirisCercevesi";
import { PinGovdesi } from "@/components/Giris/PinGirisi";
import { CEREZ } from "@/bff/cerezler";
import { guvenliDonus } from "@/lib/donus";
import { ilkAd } from "@/lib/kimlikKurallari";
import { type Sorgu, sorguDegeri } from "@/lib/sorgu";

export const metadata: Metadata = { title: "Kilitli" };

/** Kilit: ad httpOnly çerezden (yalnız ilk ad; kilitliyken /me kapalı). Ad yoksa adsız metin. */
export default async function Kilit({ searchParams }: { searchParams: Sorgu }) {
  const ad = ilkAd((await cookies()).get(CEREZ.ad)?.value);
  const donus = guvenliDonus(await sorguDegeri(searchParams, "donus"));
  return (
    <GirisCercevesi baslik={ad ? `Tekrar hoş geldin, ${ad}` : "Tekrar hoş geldin"} alt="Devam etmek için PIN'ini gir." buyukBaslik cizgi dar>
      <PinGovdesi
        islem="unlock"
        donus={donus}
        telefonYolu="/giris/telefon"
        ekBaglanti={
          <CikisOnayi
            bagGibi
            dugme="Başka hesapla gir"
            baslik="Başka hesapla gir"
            metin="Bu hesaptan çıkış yapılacak. Sonra başka bir numarayla giriş yapabilirsin."
          />
        }
      />
    </GirisCercevesi>
  );
}
