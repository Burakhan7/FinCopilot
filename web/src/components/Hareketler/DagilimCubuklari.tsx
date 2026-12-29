"use client";
import Link from "next/link";
import { useId, useState } from "react";
import { tutar } from "@/lib/bicim";
import { type DagilimGrubu, filtreYaz } from "@/lib/hareketler";
import { Ikon } from "../Ikon";
import s from "./Hareketler.module.css";

export const KATEGORISIZ = "uncategorized";

export interface CubukOzellik {
  gruplar: DagilimGrubu[];
  /** Önceki dönemin grupları (ince çizgi); verilmezse çizgi yok. */
  onceki?: DagilimGrubu[] | null;
  /** Kategori gruplaması: satır listeye (aynı aralık, kategori filtresi) götürür; işyeri ve banka tıklanmaz. */
  kategoriKimligi?: ((slug: string) => number | undefined) | null;
  bas: string;
  bit: string;
  /** Sağ panel: ilk n grup, alt kırılım ve "bu dönem yok" satırları yok. */
  enCok?: number;
}

/**
 * Dağılım çubukları. Tutar ve yüzde backend'den; istemci toplamaz. Çubuk ölçeği bu dönemin ve (çizgi varsa) önceki
 * dönemin en büyük tutarı: çizgi kesilmez. Eksi grup (iade harcamayı aştı) boş çubuk + işaretli tutar.
 */
export function DagilimCubuklari({ gruplar, onceki, kategoriKimligi, bas, bit, enCok }: CubukOzellik) {
  const liste = enCok ? gruplar.slice(0, enCok) : gruplar;
  const oncekiHarita = onceki ? new Map(onceki.map((g) => [g.key, g])) : null;
  const olcek = Math.max(
    ...liste.map((g) => g.amount),
    ...(oncekiHarita ? liste.map((g) => oncekiHarita.get(g.key)?.amount ?? 0) : []),
    0,
  );
  const yalnizOnceki = !enCok && onceki ? onceki.filter((g) => !gruplar.some((x) => x.key === g.key) && g.amount !== 0) : [];

  return (
    <>
      <ul className={s.cubuklar}>
        {liste.map((g) => (
          <Grup
            key={g.key}
            g={g}
            onceki={oncekiHarita ? (oncekiHarita.get(g.key) ?? null) : undefined}
            olcek={olcek}
            href={hedef(g.key, kategoriKimligi, bas, bit)}
            altlar={!enCok}
            kategoriKimligi={kategoriKimligi}
            bas={bas}
            bit={bit}
          />
        ))}
      </ul>
      {yalnizOnceki.length > 0 && (
        <ul className={s.cubuklar} aria-label="Bu dönem harcama olmayanlar">
          {yalnizOnceki.map((g) => (
            <li key={g.key} className={`${s.cubukSatir} ${s.yok}`}>
              <div className={s.cubukUst}>
                <span>{g.name}</span>
                <span className="ikincil">bu dönem yok</span>
              </div>
              <small className="ikincil">Önceki dönem: {tutar(g.amount)}</small>
            </li>
          ))}
        </ul>
      )}
    </>
  );
}

function hedef(key: string, kimlik: CubukOzellik["kategoriKimligi"], bas: string, bit: string): string | null {
  if (!kimlik) return null;
  if (key === KATEGORISIZ) return `/hareketler${filtreYaz({ kategorisiz: true, bas, bit })}`;
  const id = kimlik(key);
  return id === undefined ? null : `/hareketler${filtreYaz({ kategori: id, bas, bit })}`;
}

function Grup({
  g,
  onceki,
  olcek,
  href,
  altlar,
  kategoriKimligi,
  bas,
  bit,
}: {
  g: DagilimGrubu;
  /** undefined: çizgi gösterilmiyor; null: önceki dönemde yok. */
  onceki: DagilimGrubu | null | undefined;
  olcek: number;
  href: string | null;
  altlar: boolean;
  kategoriKimligi: CubukOzellik["kategoriKimligi"];
  bas: string;
  bit: string;
}) {
  const [acik, setAcik] = useState(false);
  const altId = useId();
  const kategorisiz = g.key === KATEGORISIZ;
  const eksi = g.amount < 0;
  const genislik = olcek > 0 && !eksi ? (g.amount / olcek) * 100 : 0;
  const cizgi = onceki && onceki.amount > 0 && olcek > 0 ? Math.min(99.5, (onceki.amount / olcek) * 100) : null;
  const ad = href ? (
    <Link href={href} className={`${s.cubukAd} bag-yalin`}>
      {g.name}
    </Link>
  ) : (
    <span className={s.cubukAd}>{g.name}</span>
  );

  return (
    <li className={[s.cubukSatir, kategorisiz && s.kategorisiz].filter(Boolean).join(" ")}>
      <div className={s.cubukUst}>
        {ad}
        <b className="num">{tutar(g.amount)}</b>
      </div>
      <div className={s.cubukYer}>
        <div className={s.cubuk} aria-hidden="true">
          <i style={{ width: `${genislik}%` }} />
        </div>
        {cizgi !== null && <span className={s.oncekiCizgi} style={{ left: `${cizgi}%` }} aria-hidden="true" />}
      </div>
      <small className={`${s.cubukAlt} ikincil`}>
        {onceki === null && <span className="gorunmez">Önceki dönemde yok. </span>}
        {onceki && <span className="gorunmez">Önceki dönem: {tutar(onceki.amount)}. </span>}
        {eksi && <span>İadeler harcamayı aştı</span>}
        {g.pendingAmount > 0 && <span>{tutar(g.pendingAmount)} bekliyor</span>}
        {g.refundAmount > 0 && <span>{tutar(g.refundAmount)} iade düşüldü</span>}
      </small>
      {altlar && g.children.length > 0 && (
        <>
          <button type="button" className={s.altDugme} aria-expanded={acik} aria-controls={altId} onClick={() => setAcik(!acik)}>
            <Ikon ad="asagi" boyut={18} />
            Alt kategoriler ({g.children.length})
          </button>
          <ul id={altId} className={s.altlar} hidden={!acik}>
            {g.children.map((c) => (
              <Grup
                key={c.key}
                g={c}
                onceki={onceki === undefined ? undefined : (onceki?.children.find((x) => x.key === c.key) ?? null)}
                olcek={olcek}
                href={hedef(c.key, kategoriKimligi, bas, bit)}
                altlar={false}
                kategoriKimligi={kategoriKimligi}
                bas={bas}
                bit={bit}
              />
            ))}
          </ul>
        </>
      )}
    </li>
  );
}
