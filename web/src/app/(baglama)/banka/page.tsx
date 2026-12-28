import type { Metadata } from "next";
import { cookies } from "next/headers";
import { BankaListesi } from "@/components/Banka/BankaListesi";
import { GirisCercevesi } from "@/components/Giris/GirisCercevesi";
import { bankaHali } from "@/bff/banka";
import { ayarlar } from "@/bff/ayarlar";
import { type Sorgu, sorguDegeri } from "@/lib/sorgu";

export const metadata: Metadata = { title: "Bankanı bağla" };

/** Banka seç (mock.html banka-sec). Bekleyen bağlantı şifreli çerezden (yalnız banka kodu ve yöntem sayfaya iner). */
export default async function BankaSec({ searchParams }: { searchParams: Sorgu }) {
  const { bekleyen } = bankaHali(await cookies(), ayarlar());
  const ilk = (await sorguDegeri(searchParams, "ilk")) === "1";
  const neden = await sorguDegeri(searchParams, "neden");
  return (
    <GirisCercevesi
      baslik="Bankanı bağla"
      alt="Onayı bankanın kendi ekranında vereceksin. Banka şifren bize hiç gelmez."
      geri={ilk ? undefined : { href: "/", metin: "Bugün" }}
    >
      <BankaListesi bekleyen={bekleyen} ilk={ilk} sureDoldu={neden === "sure"} bugun={new Date().toISOString()} />
    </GirisCercevesi>
  );
}
