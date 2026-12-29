import type { Metadata } from "next";
import { PlanEkrani } from "@/components/Plan/PlanEkrani";

export const metadata: Metadata = { title: "Plan" };

/** Nakit akışı: dönem (`?gun=30|60|90`) ve hesap (`?hesap={id}`) adreste; uyarı "Çözümü gör" buraya hesabıyla gelir. */
export default function Sayfa() {
  return <PlanEkrani />;
}
