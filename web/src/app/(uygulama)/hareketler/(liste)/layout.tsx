import type { Metadata } from "next";
import { HareketlerEkrani } from "@/components/Hareketler/HareketlerEkrani";

export const metadata: Metadata = { title: "Hareketler" };

/** Liste yerleşimde: ayrıntı ve kategori pencereleri (alt sayfalar) açılıp kapanınca liste ve kaydırma yerinde kalır. */
export default function ListeYerlesimi({ children }: { children: React.ReactNode }) {
  return <HareketlerEkrani>{children}</HareketlerEkrani>;
}
