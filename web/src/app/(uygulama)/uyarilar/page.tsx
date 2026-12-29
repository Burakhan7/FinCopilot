import type { Metadata } from "next";
import { UyarilarEkrani } from "@/components/Uyarilar/UyarilarEkrani";

export const metadata: Metadata = { title: "Uyarılar" };

export default function Uyarilar() {
  return <UyarilarEkrani />;
}
