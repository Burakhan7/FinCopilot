import type { Metadata } from "next";
import { DagilimEkrani } from "@/components/Hareketler/DagilimEkrani";

export const metadata: Metadata = { title: "Harcama dağılımı" };

export default function Dagilim() {
  return <DagilimEkrani />;
}
