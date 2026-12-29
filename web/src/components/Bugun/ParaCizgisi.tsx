"use client";
import { useLayoutEffect, useRef, useState } from "react";
import { tarih } from "@/lib/bicim";
import { type CizgiOlayi, type Yerlesim, cizgiYerlesimi, etiketOzeti, olayMetni } from "@/lib/bugun";
import s from "./Bugun.module.css";

const GUN_PX = 40;

/**
 * Tarihe orantılı para çizgisi. Web: bugünden maaşa, ölçülen genişlikte. Mobil: gün başına sabit genişlik, geçmiş
 * solda, bugün ortada, yana kayar (klavyeyle odaklanıp oklarla). Ekran okuyucu için etiketler tarih sırasıyla sıralı
 * liste; görünen kısa etiketin yanında her kalemin tam metni.
 */
export function ParaCizgisi({
  olaylar,
  basla,
  bit,
  bugun,
  mobil,
}: {
  olaylar: CizgiOlayi[];
  basla: string;
  bit: string;
  bugun: string;
  mobil: boolean;
}) {
  const sarici = useRef<HTMLDivElement>(null);
  const [genislik, setGenislik] = useState(0);

  useLayoutEffect(() => {
    const el = sarici.current;
    if (!el || mobil) return;
    const olc = () => setGenislik(el.clientWidth);
    olc();
    const g = new ResizeObserver(olc);
    g.observe(el);
    return () => g.disconnect();
  }, [mobil]);

  const y: Yerlesim | null =
    mobil || genislik > 0 ? cizgiYerlesimi(olaylar, { basla, bit, bugun, ...(mobil ? { gunPx: GUN_PX } : { genislik }) }) : null;

  // Mobil: bugün ortada açılır.
  const bugunX = y?.bugunX;
  useLayoutEffect(() => {
    const el = sarici.current;
    if (!el || !mobil || bugunX === undefined) return;
    el.scrollLeft = Math.max(0, bugunX - el.clientWidth / 2);
  }, [mobil, bugunX]);

  const ogeler = y
    ? [
        { tur: "bugun" as const, gun: bugun, sol: y.bugun.sol, hiza: y.bugun.hiza },
        ...y.etiketler.map((e) => ({ tur: "etiket" as const, gun: e.olaylar[0]!.gun, e })),
      ].sort((a, b) => (a.gun < b.gun ? -1 : a.gun > b.gun ? 1 : a.tur === "bugun" ? -1 : b.tur === "bugun" ? 1 : 0))
    : [];
  const gecmisSonu = y && mobil ? y.bugunX : 0;

  return (
    <div
      ref={sarici}
      className={[s.cizgiSarici, mobil && s.kayan].filter(Boolean).join(" ")}
      {...(mobil
        ? { tabIndex: 0, role: "region", "aria-label": "Ödeme çizelgesi; sola kaydırınca geçmiş, sağa kaydırınca gelecek" }
        : {})}
      data-cizgi=""
    >
      {y && (
        <div className={s.cizgi} style={{ width: mobil ? y.genislik : "100%" }}>
          <div aria-hidden="true">
            {mobil && <div className={`${s.hat} ${s.gecmisHat}`} style={{ left: 12, width: Math.max(0, gecmisSonu - 12) }} />}
            <div className={s.hat} style={{ left: mobil ? gecmisSonu : 12, right: 12 }} />
            <div className={[s.bas, mobil && s.gecmisBas].filter(Boolean).join(" ")} />
            <div className={s.son} />
            {mobil && <div className={s.bugunNokta} style={{ left: y.bugunX - 14 }} />}
            {/* Son gün (maaş) dairesinin üstüne dikey işaret çizilmez. */}
            {y.isaretler.filter((m) => m.gun !== bit).map((m) => (
              <i
                key={m.gun}
                className={[s.isaret, m.risk && s.isaretRisk, m.tur === "gecmis" && s.isaretGecmis, m.tur === "gelir" && s.isaretGelir]
                  .filter(Boolean)
                  .join(" ")}
                style={{ left: m.x }}
                data-isaret={m.gun}
              />
            ))}
          </div>
          <ol className={s.etiketler} aria-label="Ödemeler ve gelirler, tarih sırasıyla">
            {ogeler.map((o) =>
              o.tur === "bugun" ? (
                <li key="bugun" className={`${s.etiket} ${s.alt} ${s[o.hiza]} ${s.bugunEtiket}`} style={{ left: o.sol }} data-etiket="bugun" data-sira="alt">
                  <b>Bugün</b>
                  <span className={s.gun}>{tarih(bugun, "gunAy")}</span>
                </li>
              ) : (
                <Etiket key={o.e.anahtar} e={o.e} />
              ),
            )}
          </ol>
        </div>
      )}
    </div>
  );
}

function Etiket({ e }: { e: Yerlesim["etiketler"][number] }) {
  const o = etiketOzeti(e);
  const tum = e.olaylar.map(olayMetni);
  const gecmis = e.olaylar.every((x) => x.tur === "gecmis");
  const gelir = e.olaylar.every((x) => x.tur === "gelir");
  return (
    <li
      className={[s.etiket, s[e.sira], s[e.hiza], o.risk && s.etiketRisk, gecmis && s.etiketGecmis, gelir && s.etiketGelir]
        .filter(Boolean)
        .join(" ")}
      style={{ left: e.sol }}
      title={tum.join("\n")}
      data-etiket={e.anahtar}
      data-sira={e.sira}
      data-adet={e.olaylar.length}
    >
      <span aria-hidden="true">
        <b>{o.baslik}</b>
        {o.tutar && <span className={`${s.tutar} num`}>{o.tutar}</span>}
        <span className={s.gun}>{o.gun}</span>
        {o.durum && <span className={s.durum}>{o.durum}</span>}
      </span>
      <span className="gorunmez">{tum.join("; ")}</span>
    </li>
  );
}
