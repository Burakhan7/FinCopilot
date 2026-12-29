import type { Metadata } from "next";
import { KartlarEkrani } from "@/components/Kartlar/KartlarEkrani";

export const metadata: Metadata = { title: "Kartlar" };

export default function Sayfa() {
  return <KartlarEkrani />;
}
