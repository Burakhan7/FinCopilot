import type { Metadata } from "next";
import { TakvimEkrani } from "@/components/Takvim/TakvimEkrani";

export const metadata: Metadata = { title: "Takvim" };

/** Ödeme takvimi: dönem (`?gun=30|60|90`) ve açık kalem (`?kalem={id}`) adreste; fiyat artışı ve maaş uyarısı buraya kalemiyle gelir. */
export default function Sayfa() {
  return <TakvimEkrani />;
}
