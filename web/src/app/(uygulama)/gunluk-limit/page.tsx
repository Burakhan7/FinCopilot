import type { Metadata } from "next";
import { BugunEkrani } from "@/components/Bugun/BugunEkrani";

export const metadata: Metadata = { title: "Günlük limit nasıl hesaplandı" };

/** "Nasıl hesaplandı?" penceresi kendi adresinde: Bugün'ün üstünde açılır, geri tuşu kapatır. */
export default function GunlukLimit() {
  return <BugunEkrani pencere />;
}
