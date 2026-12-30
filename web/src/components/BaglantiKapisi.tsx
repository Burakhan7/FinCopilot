"use client";
import { useQuery } from "@tanstack/react-query";
import { oku } from "@/lib/bankaIstemcisi";
import { esitlemeOzeti } from "@/lib/esitleme";
import { BankaBaglaKarti } from "./Banka/BankaBaglaKarti";
import { DugmeBag } from "./Dugme";
import { BosHal, HataHal, Iskelet } from "./Hal";
import { RIZALAR } from "./Kabuk/EsitlemeAlani";
import { Kutu } from "./Kutu";

/**
 * Bağlantı hâlleri (Plan, Takvim, Hareketler, Dağılım, Kartlar, KMH; W9): bağlı banka yok → banka bağla; bağlantılar kapalı → yeniden bağla; hepsi ilk yüklemede →
 * bekleme metni; yoksa içerik. `iskelet` yüklenirken gösterilen yer tutucunun sınıfı (dolu yükseklik).
 */
export function BaglantiKapisi({ iskelet, beklemeMetni, children }: { iskelet?: string; beklemeMetni: string; children: React.ReactNode }) {
  const rizalar = useQuery({ queryKey: RIZALAR, queryFn: () => oku("/consents") });
  const ozet = rizalar.data ? esitlemeOzeti(rizalar.data) : null;
  if (rizalar.isPending)
    return iskelet ? (
      <div className={iskelet} role="status" aria-live="polite">
        <span className="gorunmez">Yükleniyor</span>
      </div>
    ) : (
      <Iskelet satir={4} />
    );
  if (rizalar.isError) return <HataHal metin={rizalar.error.baslik} tekrar={() => void rizalar.refetch()} />;
  if (ozet!.baglanti === "yok") return <BankaBaglaKarti />;
  if (ozet!.baglanti === "kapali")
    return (
      <BosHal
        baslik="Banka bağlantıların kapandı"
        metin="Bankanda verdiğin izin bitti ya da kapatıldı; güncel bakiyeni göremiyoruz. Yeniden bağlayınca güncellenir."
        eylem={<DugmeBag href="/banka">Yeniden bağla</DugmeBag>}
      />
    );
  if (ozet!.hepsiIlkYuklemede)
    return (
      <Kutu tur="yumusak" aria-live="polite">
        <h2 className="baslik2">Hareketlerin bankadan geliyor</h2>
        <p className="ikincil" style={{ margin: 0 }}>
          {ozet!.ilkYukleme.join(", ")} için son 12 ayın hareketleri alınıyor. {beklemeMetni}
        </p>
      </Kutu>
    );
  return <>{children}</>;
}
