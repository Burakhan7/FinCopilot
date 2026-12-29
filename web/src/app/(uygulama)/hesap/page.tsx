import type { Metadata } from "next";
import { HesapEkrani } from "@/components/Hesap/HesapEkrani";

export const metadata: Metadata = { title: "Hesap" };

/** Bağlı bankalar, kategori kuralları, profil ve oturum. Bankanın ayrıntısı adreste (`?banka=`; yenileme dönüşü `&yenileme=`). */
export default function Hesap() {
  return <HesapEkrani />;
}
