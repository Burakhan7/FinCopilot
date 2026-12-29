import type { Metadata } from "next";
import { cookies } from "next/headers";
import { OnayBekleme } from "@/components/Banka/OnayBekleme";
import { bankaHali } from "@/bff/banka";
import { ayarlar } from "@/bff/ayarlar";

export const metadata: Metadata = { title: "Bankada onay" };

/** Banka uygulamasında onay bekleniyor (mock.html gkd). Kilitlenirse PIN'den sonra buraya dönülür. */
export default async function Onay() {
  const { bekleyen } = bankaHali(await cookies(), ayarlar());
  return <OnayBekleme bekleyen={bekleyen} />;
}
