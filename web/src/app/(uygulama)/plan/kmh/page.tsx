import type { Metadata } from "next";
import { KmhEkrani } from "@/components/Plan/Kmh";

export const metadata: Metadata = { title: "KMH" };

export default function Sayfa() {
  return <KmhEkrani />;
}
