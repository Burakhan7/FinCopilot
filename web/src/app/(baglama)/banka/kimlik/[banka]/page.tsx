import type { Metadata } from "next";
import { KimlikFormu } from "@/components/Banka/KimlikFormu";
import { GirisCercevesi } from "@/components/Giris/GirisCercevesi";

export const metadata: Metadata = { title: "T.C. kimlik numaran" };

/**
 * T.C. kimlik no (mock.html tckn): numara yalnız istek gövdesinde; çerezde, adreste, depoda yok. Banka kodu yolda
 * (kilitten sonra dönüş adresi sorgu taşımaz).
 */
export default async function Kimlik({ params }: { params: Promise<{ banka: string }> }) {
  const { banka } = await params;
  return (
    <GirisCercevesi baslik="T.C. kimlik numaran" geri={{ href: "/banka", metin: "Bankalar" }}>
      <KimlikFormu hhsKod={/^[0-9A-Za-z]{1,16}$/.test(banka) ? banka : ""} />
    </GirisCercevesi>
  );
}
