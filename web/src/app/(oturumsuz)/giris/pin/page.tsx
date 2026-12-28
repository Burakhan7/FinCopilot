import type { Metadata } from "next";
import Link from "next/link";
import { GirisCercevesi, GirisMesaji } from "@/components/Giris/GirisCercevesi";
import s from "@/components/Giris/Giris.module.css";
import { PinGovdesi } from "@/components/Giris/PinGirisi";
import { cookies } from "next/headers";
import { adimSayfasi } from "@/bff/akisSayfasi";
import { ayarlar } from "@/bff/ayarlar";
import { bankaHali } from "@/bff/banka";
import { type Sorgu, sorguDegeri } from "@/lib/sorgu";

export const metadata: Metadata = { title: "PIN ile giriş" };

export default async function PinGiris({ searchParams }: { searchParams: Sorgu }) {
  const g = await adimSayfasi("/giris/pin", "giris");
  const kayitli = (await sorguDegeri(searchParams, "neden")) === "kayitli";
  const banka = bankaHali(await cookies(), ayarlar()).donusVar;
  return (
    // Mock'taki gibi üstte çizgili logo; "Numarayı değiştir" kilitteki "Başka hesapla gir" gibi alttaki bağlantılarda.
    <GirisCercevesi baslik="PIN'ini gir" alt={`${g.telefonMaskeli} numarasıyla giriş yapıyorsun.`} buyukBaslik cizgi dar>
      {banka && <GirisMesaji tur="bilgi">Banka onayını tamamlamak için PIN&apos;ini gir.</GirisMesaji>}
      {kayitli && <GirisMesaji tur="bilgi">Bu numara zaten kayıtlı. PIN&apos;inle giriş yap.</GirisMesaji>}
      <PinGovdesi
        islem="login"
        donus={null}
        telefonYolu="/giris/telefon"
        ekBaglanti={
          <Link href="/giris/telefon" className={s.bag} replace>
            Numarayı değiştir
          </Link>
        }
      />
    </GirisCercevesi>
  );
}
