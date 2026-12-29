"use client";
import { useInfiniteQuery, useQueryClient } from "@tanstack/react-query";
import { useWindowVirtualizer } from "@tanstack/react-virtual";
import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { useEffect, useLayoutEffect, useMemo, useRef, useState } from "react";
import { oku } from "@/lib/bankaIstemcisi";
import { tarih, tutar } from "@/lib/bicim";
import { useDar } from "@/lib/ekran";
import { apiHatasiMi } from "@/lib/hata";
import {
  type Filtre,
  type Hareket,
  SAYFA_BOYU,
  altlariyla,
  filtreBos,
  filtredenCikti,
  gunlereBol,
  listeSorgusu,
} from "@/lib/hareketler";
import { kategoriNedeni } from "@/lib/kategoriNedeni";
import { Dugme } from "../Dugme";
import { Etiket } from "../Etiket";
import { BosHal, HataHal, Iskelet } from "../Hal";
import { Ikon } from "../Ikon";
import { useSonDuzeltme } from "./Baglam";
import { icerdenAcildi } from "./gecis";
import { LISTE, listeAnahtari } from "./sorgular";
import { useBugun, useKaynakAdi, useKategoriler } from "./veri";
import s from "./Hareketler.module.css";

const GUN_YUKSEKLIGI = 44;
const SATIR_GENIS = 72;
const SATIR_DAR = 76;
/** Sona bu kadar öğe kala sonraki sayfa istenir. */
const ONDEN_YUKLE = 12;

/**
 * Hareket listesi: /transactions imleçle 50'şer; sona yaklaşınca sonraki sayfa (ve klavyeyle "Daha fazla yükle").
 * Pencereye bağlı sanal liste: DOM'da yalnız görünen satırlar (600+ satırda da akıcı). İmleç geçersizse baştan.
 */
export function HareketListesi({ filtre, aranan, temizle }: { filtre: Filtre; aranan: string; temizle: () => void }) {
  const qc = useQueryClient();
  const bugun = useBugun();
  const dar = useDar();
  const sorgu = useMemo(() => listeSorgusu(filtre, aranan), [filtre, aranan]);
  const liste = useInfiniteQuery({
    queryKey: listeAnahtari(sorgu),
    queryFn: ({ pageParam }) => oku("/transactions", { ...sorgu, limit: SAYFA_BOYU, ...(pageParam ? { cursor: pageParam } : {}) }),
    initialPageParam: null as string | null,
    getNextPageParam: (son) => son.nextCursor,
  });
  const { agac } = useKategoriler();
  const { ad } = useKaynakAdi();
  const { son, temizle: bildirimiKapat } = useSonDuzeltme();
  const params = useSearchParams();
  const sorguMetni = params.toString();

  const kapsam = useMemo(
    () => (filtre.kategori !== undefined && agac ? altlariyla(agac, filtre.kategori) : null),
    [agac, filtre.kategori],
  );
  const satirlar = useMemo(() => liste.data?.pages.flatMap((p) => p.items) ?? [], [liste.data]);
  const ogeler = useMemo(() => (bugun ? gunlereBol(satirlar, bugun) : []), [satirlar, bugun]);

  // Geçersiz imleç (backend sırası değişti): liste baştan yüklenir. Hemen yine geçersizse döngüye girmez (hata kalır).
  const hata = liste.error;
  const imlecHatasi = apiHatasiMi(hata) && hata.kod === "invalid_cursor";
  const sonSifirlama = useRef(0);
  useEffect(() => {
    if (!imlecHatasi || Date.now() - sonSifirlama.current < 5_000) return;
    sonSifirlama.current = Date.now();
    void qc.resetQueries({ queryKey: listeAnahtari(sorgu), exact: true });
  }, [imlecHatasi, qc, sorgu]);

  // Listenin sayfadaki yeri (sanal listenin kaydırma payı): bildirim, ipucu ya da filtre satırı değişince yeniden.
  const kutu = useRef<HTMLDivElement>(null);
  const [ust, setUst] = useState(0);
  const listeVar = satirlar.length > 0 && !!bugun;
  useLayoutEffect(() => {
    const el = kutu.current;
    if (!el) return;
    const olc = () => setUst(Math.round(el.getBoundingClientRect().top + window.scrollY));
    olc();
    const g = new ResizeObserver(olc);
    g.observe(document.body);
    return () => g.disconnect();
  }, [listeVar]);

  const sanal = useWindowVirtualizer({
    count: ogeler.length,
    estimateSize: (i) => (ogeler[i]?.tur === "gun" ? GUN_YUKSEKLIGI : dar ? SATIR_DAR : SATIR_GENIS),
    overscan: 10,
    scrollMargin: ust,
    getItemKey: (i) => ogeler[i]?.anahtar ?? i,
  });
  const gorunen = sanal.getVirtualItems();
  const sonIndeks = gorunen.at(-1)?.index ?? -1;
  const { hasNextPage, isFetchingNextPage, isFetchNextPageError, fetchNextPage } = liste;
  useEffect(() => {
    if (hasNextPage && !isFetchingNextPage && !isFetchNextPageError && sonIndeks >= ogeler.length - ONDEN_YUKLE)
      void fetchNextPage();
  }, [hasNextPage, isFetchingNextPage, isFetchNextPageError, sonIndeks, ogeler.length, fetchNextPage]);

  const bildirim = son && son.updated > 0 && (
    <div className={s.bildirim} role="status">
      <span>{son.updated} hareket daha güncellendi</span>
      <span aria-hidden="true">·</span>
      <button
        type="button"
        className="bag-yalin"
        onClick={() => {
          bildirimiKapat();
          void qc.invalidateQueries({ queryKey: LISTE });
        }}
      >
        Listeyi yenile
      </button>
    </div>
  );

  if (liste.isPending || !bugun) return <Iskelet satir={8} etiket="Hareketler yükleniyor" />;
  if (liste.isError && !liste.data)
    return <HataHal baslik="Hareketler alınamadı." metin={liste.error.baslik} tekrar={() => void liste.refetch()} />;
  if (satirlar.length === 0) {
    if (filtreBos(filtre) && !sorgu.q)
      return <BosHal baslik="Henüz hareket yok" metin="Bankandan hareketler geldikçe burada görünür." />;
    return (
      <BosHal
        baslik="Bu filtreye uyan hareket yok"
        metin="Başka bir ay ya da filtre dene."
        eylem={
          <Dugme tur="cerceveli" onClick={temizle}>
            Filtreleri temizle
          </Dugme>
        }
      />
    );
  }

  const ek = sorguMetni ? `?${sorguMetni}` : "";
  return (
    <>
      {bildirim}
      <div
        className={s.tablo}
        role="table"
        aria-label="Hareketler"
        aria-rowcount={hasNextPage ? -1 : ogeler.length + 1}
      >
        <div className={s.basliklar} role="row" aria-rowindex={1}>
          <span role="columnheader">İşyeri</span>
          <span role="columnheader">Kategori</span>
          <span role="columnheader">Neden bu kategori</span>
          <span role="columnheader">Tarih</span>
          <span role="columnheader" className={s.sagaYasli}>
            Tutar
          </span>
        </div>
        <div ref={kutu} className={s.govde} style={{ height: sanal.getTotalSize() }} role="rowgroup">
          {gorunen.map((v) => {
            const o = ogeler[v.index]!;
            const konum = { transform: `translateY(${v.start - sanal.options.scrollMargin}px)` };
            if (o.tur === "gun")
              return (
                <div key={v.key} ref={sanal.measureElement} data-index={v.index} role="row" aria-rowindex={v.index + 2} className={s.gun} style={konum}>
                  <span role="cell" aria-colspan={5}>
                    {o.baslik}
                  </span>
                </div>
              );
            return (
              <Satir
                key={v.key}
                h={o.h}
                index={v.index}
                olc={sanal.measureElement}
                konum={konum}
                href={`/hareketler/${o.h.kind}/${o.h.id}${ek}`}
                kaynak={ad(o.h)}
                cikti={filtredenCikti(o.h, filtre, kapsam)}
              />
            );
          })}
        </div>
      </div>
      {isFetchNextPageError && !imlecHatasi && (
        <p className={s.devamHata} role="alert">
          Devamı alınamadı.
        </p>
      )}
      {hasNextPage && (
        <div className={s.dahaFazla}>
          <Dugme tur="cerceveli" onClick={() => void fetchNextPage()} yukleniyor={isFetchingNextPage}>
            Daha fazla yükle
          </Dugme>
        </div>
      )}
    </>
  );
}

function Satir({
  h,
  index,
  olc,
  konum,
  href,
  kaynak,
  cikti,
}: {
  h: Hareket;
  index: number;
  olc: (el: Element | null) => void;
  konum: React.CSSProperties;
  href: string;
  kaynak: string;
  cikti: boolean;
}) {
  const kategori = h.category?.name ?? "Kategorisiz";
  return (
    <div ref={olc} data-index={index} role="row" aria-rowindex={index + 2} className={[s.satir, cikti && s.soluk].filter(Boolean).join(" ")} style={konum}>
      <span role="cell" className={s.isyeri}>
        <span className={s.simge} aria-hidden="true">
          {h.isTransfer ? <Ikon ad="transfer" boyut={20} /> : h.title.slice(0, 1).toLocaleUpperCase("tr-TR")}
        </span>
        <span className={s.adAlani}>
          <span className={s.adSatiri}>
            <Link href={href} scroll={false} className={s.bag} onClick={() => icerdenAcildi(href)}>
              {h.title}
            </Link>
            {h.isProvisional && <Etiket>Bekliyor</Etiket>}
            {h.installment && <Etiket tur="mavi">{h.installment.label}</Etiket>}
            {h.isRefund && <Etiket tur="mavi">İade</Etiket>}
            {h.lowConfidence && h.category && <Etiket>Tahmini</Etiket>}
            {h.isTransfer && <span className="gorunmez">, transfer</span>}
          </span>
          <small className={s.kaynak}>
            <span className={s.darKategori}>{kategori} · </span>
            {kaynak}
          </small>
          {cikti && <small className={s.ciktiNotu}>Bu filtreden çıktı</small>}
        </span>
      </span>
      <span role="cell" className={[s.kategori, !h.category && "ikincil"].filter(Boolean).join(" ")}>
        {kategori}
      </span>
      <span role="cell" className={`${s.neden} ikincil`}>
        {kategoriNedeni(h)}
      </span>
      <span role="cell" className={`${s.tarih} ikincil`}>
        {tarih(h.occurredAt, "gunAy")}
      </span>
      <span role="cell" className={`${s.tutar} num`}>
        {tutar(h.amount, { yon: h.direction, paraBirimi: h.currency })}
        <span className="gorunmez">{h.direction === "A" ? " gelen" : " giden"}</span>
      </span>
    </div>
  );
}
