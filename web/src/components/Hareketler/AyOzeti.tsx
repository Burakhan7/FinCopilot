"use client";
import { useQuery } from "@tanstack/react-query";
import Link from "next/link";
import { oku } from "@/lib/bankaIstemcisi";
import { tutar } from "@/lib/bicim";
import { donemAraligi, donemBasligi, karsilastirmaCumlesi } from "@/lib/hareketler";
import { HataHal, Iskelet } from "../Hal";
import { DagilimCubuklari } from "./DagilimCubuklari";
import { dagilimAnahtari } from "./sorgular";
import { useBugun, useKategoriler } from "./veri";
import s from "./Hareketler.module.css";

/**
 * Sağ panel (geniş ekran): her zaman bu ayın kategori dağılımı, soldaki filtreyi izlemez; başlık bunu söyler
 * ("Aralık harcaman"). İlk 5 grup, "Tüm dağılım" dağılım ekranına.
 */
export function AyOzeti() {
  const bugun = useBugun();
  const aralik = bugun ? donemAraligi("bu-ay", bugun) : null;
  const d = useQuery({
    queryKey: dagilimAnahtari("category", aralik?.bas ?? "", aralik?.bit ?? ""),
    queryFn: () => oku("/spending/breakdown", { groupBy: "category", from: aralik!.bas, to: aralik!.bit }),
    enabled: !!aralik,
  });
  const { duz } = useKategoriler();

  return (
    <div className={s.panel}>
      <h2 className="baslik2">{bugun ? donemBasligi("bu-ay", bugun) : "Bu ayın harcaması"}</h2>
      {d.isPending || !aralik ? (
        <Iskelet satir={4} etiket="Bu ayın harcaması yükleniyor" />
      ) : d.isError ? (
        <HataHal baslik="Bu ayın harcaması alınamadı." metin={d.error.baslik} tekrar={() => void d.refetch()} />
      ) : (
        <>
          <p className={s.panelToplam}>
            <b className="num">{tutar(d.data.total)}</b>
          </p>
          {karsilastirmaCumlesi(d.data, "bu-ay") && <p className={`${s.panelCumle} ikincil`}>{karsilastirmaCumlesi(d.data, "bu-ay")}</p>}
          {d.data.groups.length === 0 ? (
            <p className="ikincil">Bu ay henüz harcama yok.</p>
          ) : (
            <DagilimCubuklari
              gruplar={d.data.groups}
              enCok={5}
              bas={aralik.bas}
              bit={aralik.bit}
              kategoriKimligi={duz ? (slug) => duz.find((k) => k.slug === slug)?.id : null}
            />
          )}
          <p className={s.panelBag}>
            <Link href="/hareketler/dagilim" className="bag-yalin">
              Tüm dağılım
            </Link>
          </p>
        </>
      )}
    </div>
  );
}
