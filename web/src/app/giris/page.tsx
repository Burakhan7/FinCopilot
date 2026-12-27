import type { Metadata } from "next";
import { YerTutucu } from "@/components/YerTutucu";

export const metadata: Metadata = { title: "Giriş" };

export default function Giris() {
  return <YerTutucu baslik="Giriş" metin="Giriş ekranı W1 adımında gelecek." />;
}
