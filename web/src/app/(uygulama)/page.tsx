import type { Metadata } from "next";
import { BugunEkrani } from "@/components/Bugun/BugunEkrani";

export const metadata: Metadata = { title: "Bugün" };

export default function Bugun() {
  return <BugunEkrani />;
}
