import type { Metadata } from "next";
import { Esitleme } from "@/components/Banka/Esitleme";

export const metadata: Metadata = { title: "Hareketlerin geliyor" };

/**
 * İlk eşitleme (mock.html esitleme). Banka kodu yolda (gizli değil; kilitten sonra dönüş adresi sorgu taşımaz);
 * bağlantı bankanın en yeni rızasından.
 */
export default async function EsitlemeSayfasi({ params }: { params: Promise<{ banka: string }> }) {
  const { banka } = await params;
  return <Esitleme hhsKod={/^[0-9A-Za-z]{1,16}$/.test(banka) ? banka : ""} />;
}
