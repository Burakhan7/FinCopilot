import type { Metadata } from "next";
import { cookies } from "next/headers";
import { BankaDonusu } from "@/components/Banka/BankaDonusu";
import { bankaHali } from "@/bff/banka";
import { ayarlar } from "@/bff/ayarlar";

export const metadata: Metadata = { title: "Bankadan dönüş", referrer: "no-referrer" };

/**
 * Bankadan dönüş. Bu sayfa hiçbir zaman parametreyle açılmaz: proxy kodları şifreli çereze alıp parametresiz adrese
 * yönlendirir. İstemci dönüşü bir kez BFF'ye bildirir; consentId ve kodlar çerezde kalır.
 */
export default async function GkdDonus() {
  const h = bankaHali(await cookies(), ayarlar());
  return <BankaDonusu bekleyen={h.bekleyen} donusVar={h.donusVar} />;
}
