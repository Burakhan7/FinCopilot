import type { Metadata } from "next";
import { YerTutucu } from "@/components/YerTutucu";

export const metadata: Metadata = { title: "Kilit" };

export default function Kilit() {
  return <YerTutucu baslik="Uygulama kilitli" metin="PIN ile kilit açma ekranı W1 adımında gelecek." />;
}
