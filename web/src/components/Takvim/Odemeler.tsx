"use client";
import Link from "next/link";
import { tarih, tutar } from "@/lib/bicim";
import { olayMetni } from "@/lib/bugun";
import { UFUKLAR, type Ufuk, degiskenKalemler, gunlereBol, takvimOlaylari } from "@/lib/takvim";
import { HataHal } from "../Hal";
import { useTahmin } from "../Plan/veri";
import p from "../Plan/Plan.module.css";
import { useDuzenliKalemler, useYukumlulukler } from "./veri";
import s from "./Takvim.module.css";

/**
 * Önümüzdeki ödemeler (/obligations?days=30|60|90 + /forecast gelirleri): dikey çizgi, gün başına tarih. Durum metni ve
 * rengi Bugün'ün para çizgisiyle aynı (kırmızı yalnız KMH/eksik). Karşılanmayan ödeme Plan'a (ödemenin hesabı seçili),
 * kart ödemesi kartın sayfasına gider. Başlıktaki toplam `totalKnown`.
 */
export function OdemelerBolumu({ ufuk, sec }: { ufuk: Ufuk; sec: (u: Ufuk) => void }) {
  const yuk = useYukumlulukler(ufuk);
  const tahmin = useTahmin(ufuk);
  const duzenli = useDuzenliKalemler();
  const olaylar = yuk.data ? takvimOlaylari(yuk.data, tahmin.data?.events ?? [], degiskenKalemler(duzenli.data)) : [];
  const gunler = gunlereBol(olaylar);
  const odemeSayisi = yuk.data?.items.length ?? 0;

  return (
    <section className={s.bolum} aria-labelledby="odemeler-baslik" data-odemeler-bolumu="" data-ufuk={ufuk}>
      <div className={s.bolumUst}>
        <div>
          <h2 id="odemeler-baslik" className="baslik2">
            Önümüzdeki {ufuk} gün
          </h2>
          <p className="ikincil" data-odeme-toplami="">
            {yuk.data
              ? odemeSayisi > 0
                ? `${odemeSayisi} ödeme, toplam ${tutar(yuk.data.totalKnown)}`
                : `Önümüzdeki ${ufuk} günde bilinen bir ödeme yok.`
              : " "}
          </p>
        </div>
        <div className={p.seg} role="group" aria-label="Dönem">
          {UFUKLAR.map((u) => (
            <button key={u} type="button" aria-pressed={u === ufuk} onClick={() => sec(u)} data-ufuk-dugme={u}>
              {u} gün
            </button>
          ))}
        </div>
      </div>

      {yuk.isPending ? (
        <div className={s.iskelet} role="status" aria-live="polite">
          <span className="gorunmez">Ödemeler yükleniyor</span>
        </div>
      ) : yuk.isError ? (
        <HataHal baslik="Yaklaşan ödemeler alınamadı." metin={yuk.error.baslik} tekrar={() => void yuk.refetch()} />
      ) : (
        gunler.length > 0 && (
          <ol className={s.dikey} data-dikey="">
            {gunler.map((g) => (
              <li key={g.gun} className={s.gun} data-gun={g.gun}>
                <span className={s.tarih}>{tarih(g.gun, "gunAy")}</span>
                <ul className={s.gunOlaylari}>
                  {g.olaylar.map((e) => (
                    <li
                      key={e.anahtar}
                      className={s.olay}
                      data-olay={e.tur}
                      data-risk={e.risk ? "" : undefined}
                      aria-label={olayMetni(e)}
                    >
                      <span className={[s.nokta, e.risk && s.noktaRisk, e.tur === "gelir" && s.noktaGelir].filter(Boolean).join(" ")} aria-hidden="true" />
                      <span className={s.olayAd}>
                        <b>{e.ad}</b>
                        {e.durum && (
                          <span className={`${s.durum} ${e.risk ? s.durumRisk : ""}`} title={e.not ?? undefined}>
                            {e.durum}
                          </span>
                        )}
                        {e.hedef && (
                          <Link className={`bag-yalin ${s.hedef}`} href={e.hedef} data-hedef={e.hedef}>
                            {e.risk ? "Çözümü gör" : "Kartı gör"}
                          </Link>
                        )}
                      </span>
                      <span className={`num ${s.olayTutar} ${e.tur === "gelir" ? s.gelir : ""}`}>{e.tutar}</span>
                    </li>
                  ))}
                </ul>
              </li>
            ))}
          </ol>
        )
      )}
      {tahmin.isError && yuk.data && <p className="ikincil">Gelirler şu an gösterilemiyor; ödemeler tam.</p>}
    </section>
  );
}
