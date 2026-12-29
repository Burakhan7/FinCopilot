"use client";
import { useRouter, useSearchParams } from "next/navigation";
import { type Ufuk, kalemAyristir, takvimAdresi, ufukAyristir } from "@/lib/takvim";
import { BaglantiKapisi } from "../BaglantiKapisi";
import { useBugun } from "../Hareketler/veri";
import { DuzenliBolumu } from "./Duzenli";
import { OdemelerBolumu } from "./Odemeler";
import { TaksitBolumu } from "./Taksitler";
import s from "./Takvim.module.css";

/**
 * Takvim (/takvim): önümüzdeki ödemeler (dikey çizgi, 30/60/90 gün, adreste `?gun=`), taksit takvimi ve düzenli ödemeler
 * (adreste `?kalem=`: o kalemin penceresi açık; uyarılardan da böyle gelinir). Mock: 1440'ta iki sütun (solda ödemeler,
 * sağda taksitler + düzenli ödemeler), 760 px altında alt alta. Bölümler ayrı yüklenir ve ayrı hata verir.
 */
export function TakvimEkrani() {
  return (
    <div className={s.ekran}>
      <h1 className={`baslik1 ${s.sayfaBasligi}`}>Takvim</h1>
      <BaglantiKapisi iskelet={s.iskelet} beklemeMetni="Takvim, düzenli ödemelerin bulununca dolar.">
        <TakvimIcerik />
      </BaglantiKapisi>
    </div>
  );
}

function TakvimIcerik() {
  const params = useSearchParams();
  const router = useRouter();
  const bugun = useBugun();
  const ufuk = ufukAyristir(params.get("gun"));
  const kalem = kalemAyristir(params.get("kalem"));
  const git = (u: Ufuk, k: string | null) => router.replace(takvimAdresi(u, k), { scroll: false });
  return (
    <div className={s.izgara}>
      <div className={s.sol}>
        <OdemelerBolumu ufuk={ufuk} sec={(u) => git(u, kalem)} />
      </div>
      <div className={s.sag}>
        <TaksitBolumu />
        <DuzenliBolumu kalem={kalem} ac={(k) => git(ufuk, k)} bugun={bugun} />
      </div>
    </div>
  );
}
