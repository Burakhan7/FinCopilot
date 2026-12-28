"use client";
import { useQuery } from "@tanstack/react-query";
import { oku } from "@/lib/bankaIstemcisi";
import { DugmeBag } from "../Dugme";
import { Kutu } from "../Kutu";

/** Bugün: bağlı (K) banka yoksa "Banka bağla" çağrısı. */
export function BankaBaglaKarti() {
  const rizalar = useQuery({ queryKey: ["consents"], queryFn: () => oku("/consents") });
  if (!rizalar.data || rizalar.data.some((r) => r.rizaDrm === "K")) return null;
  return (
    <Kutu aria-labelledby="banka-bagla-baslik">
      <h2 id="banka-bagla-baslik" className="baslik2" style={{ margin: "0 0 6px" }}>
        Bankanı bağla
      </h2>
      <p className="ikincil" style={{ margin: "0 0 16px" }}>
        Hesaplarını ve kartlarını görmek için bankanda izin ver. Yalnızca okuruz; para gönderemeyiz.
      </p>
      <DugmeBag href="/banka">Banka bağla</DugmeBag>
    </Kutu>
  );
}
