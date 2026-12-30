"use client";
import { useQuery } from "@tanstack/react-query";
import { useRouter, useSearchParams } from "next/navigation";
import { oku } from "@/lib/bankaIstemcisi";
import { tutar } from "@/lib/bicim";
import {
  DONEMLER,
  type Donem,
  aralikMetni,
  donemAraligi,
  donemBasligi,
  donemMi,
  karsilastirmaCumlesi,
} from "@/lib/hareketler";
import { BaglantiKapisi } from "../BaglantiKapisi";
import { BosHal, HataHal, Iskelet } from "../Hal";
import { DagilimCubuklari } from "./DagilimCubuklari";
import { Bolumler } from "./HareketlerEkrani";
import { dagilimAnahtari } from "./sorgular";
import { useBugun, useKategoriler } from "./veri";
import s from "./Hareketler.module.css";

const GRUPLAR = [
  { deger: "category", etiket: "Kategori" },
  { deger: "merchant", etiket: "İşyeri" },
  { deger: "bank", etiket: "Banka" },
] as const;
type Grup = (typeof GRUPLAR)[number]["deger"];
const grupMu = (v: string | null): v is Grup => GRUPLAR.some((g) => g.deger === v);

/**
 * Dağılım (/hareketler/dagilim?donem=&grup=): dönem çipleri, gruplama, toplam + karşılaştırma cümlesi (önceki
 * aralığın tarihleriyle), çubuklar. Önceki dönemin ince çizgisi ikinci çağrıdan (previous.from/to, aynı gruplama);
 * Yıl'da karşılaştırma yok.
 */
export function DagilimEkrani() {
  return (
    <div className={s.dagilim}>
      <h1 className={`baslik1 ${s.sayfaBasligi}`}>Hareketler</h1>
      <Bolumler aktif="dagilim" her />
      <BaglantiKapisi beklemeMetni="Dağılım, hareketlerin gelince dolar.">
        <DagilimIcerik />
      </BaglantiKapisi>
    </div>
  );
}

function DagilimIcerik() {
  const router = useRouter();
  const p = useSearchParams();
  const donem: Donem = donemMi(p.get("donem")) ? (p.get("donem") as Donem) : "bu-ay";
  const grup: Grup = grupMu(p.get("grup")) ? (p.get("grup") as Grup) : "category";
  const bugun = useBugun();
  const aralik = bugun ? donemAraligi(donem, bugun) : null;
  const { duz } = useKategoriler();

  const d = useQuery({
    queryKey: dagilimAnahtari(grup, aralik?.bas ?? "", aralik?.bit ?? ""),
    queryFn: () => oku("/spending/breakdown", { groupBy: grup, from: aralik!.bas, to: aralik!.bit }),
    enabled: !!aralik,
  });
  const onceki = d.data?.previous;
  const karsilastir = donem !== "yil" && !!onceki;
  const o = useQuery({
    queryKey: dagilimAnahtari(grup, onceki?.from ?? "", onceki?.to ?? ""),
    queryFn: () => oku("/spending/breakdown", { groupBy: grup, from: onceki!.from, to: onceki!.to }),
    enabled: karsilastir,
  });

  const git = (yeni: { donem?: Donem; grup?: Grup }) => {
    const q = new URLSearchParams();
    const dn = yeni.donem ?? donem;
    const gr = yeni.grup ?? grup;
    if (dn !== "bu-ay") q.set("donem", dn);
    if (gr !== "category") q.set("grup", gr);
    const m = q.toString();
    router.replace(`/hareketler/dagilim${m ? `?${m}` : ""}`, { scroll: false });
  };

  const cumle = d.data ? karsilastirmaCumlesi(d.data, donem) : null;
  const cizgiVar = karsilastir && !!o.data && d.data && d.data.groups.length > 0;

  return (
    <>
      <div className={s.cipler} role="group" aria-label="Dönem">
        {DONEMLER.map((x) => (
          <button
            key={x.deger}
            type="button"
            className={[s.cip, donem === x.deger && s.secili].filter(Boolean).join(" ")}
            aria-pressed={donem === x.deger}
            onClick={() => git({ donem: x.deger })}
          >
            {x.etiket}
          </button>
        ))}
      </div>
      <div className={s.cipler} role="group" aria-label="Gruplama">
        {GRUPLAR.map((x) => (
          <button
            key={x.deger}
            type="button"
            className={[s.cip, grup === x.deger && s.secili].filter(Boolean).join(" ")}
            aria-pressed={grup === x.deger}
            onClick={() => git({ grup: x.deger })}
          >
            {x.etiket}
          </button>
        ))}
      </div>

      {d.isPending || !aralik || !bugun ? (
        <Iskelet satir={6} etiket="Dağılım yükleniyor" />
      ) : d.isError ? (
        <HataHal baslik="Dağılım alınamadı." metin={d.error.baslik} tekrar={() => void d.refetch()} />
      ) : (
        <>
          <h2 className="baslik2">{donemBasligi(donem, bugun)}</h2>
          <p className={`${s.dagilimToplam} buyuk-tutar`} style={{ "--n": tutar(d.data.total).length } as React.CSSProperties}>
            {tutar(d.data.total)}
          </p>
          <p className={`${s.dagilimCumle} ikincil`}>
            {aralikMetni(d.data.from, d.data.to)}. {cumle ? `${cumle} ` : ""}Transferler ve kart ödemeleri dahil değil.
          </p>
          {(d.data.pendingTotal > 0 || d.data.refundTotal > 0 || d.data.otherCurrencies.length > 0) && (
            <ul className={s.ekler}>
              {d.data.pendingTotal > 0 && <li>Bunun {tutar(d.data.pendingTotal)} kadarı henüz kesinleşmedi (bekleyen).</li>}
              {d.data.refundTotal > 0 && <li>{tutar(d.data.refundTotal)} iade harcamadan düşüldü.</li>}
              {d.data.otherCurrencies.map((c) => (
                <li key={c.currency}>
                  Ayrıca {tutar(c.total, { paraBirimi: c.currency })} ({c.count} hareket); TL&apos;ye çevrilmedi, toplama dahil değil.
                </li>
              ))}
            </ul>
          )}
          {d.data.groups.length === 0 && !(o.data && o.data.groups.length > 0) ? (
            <BosHal baslik="Bu dönemde harcama yok" metin="Başka bir dönem seç." />
          ) : (
            <DagilimCubuklari
              gruplar={d.data.groups}
              onceki={karsilastir ? (o.data?.groups ?? null) : null}
              bas={d.data.from}
              bit={d.data.to}
              kategoriKimligi={grup === "category" && duz ? (slug) => duz.find((k) => k.slug === slug)?.id : null}
            />
          )}
          {cizgiVar && <p className={`${s.dipnot} ikincil`}>İnce çizgi: {aralikMetni(onceki!.from, onceki!.to)} tutarı.</p>}
          {karsilastir && o.isError && <p className={`${s.dipnot} ikincil`}>Önceki dönem alınamadı; çizgiler gösterilmiyor.</p>}
        </>
      )}
    </>
  );
}
