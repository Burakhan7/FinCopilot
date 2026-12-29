"use client";
import { tutar } from "@/lib/bicim";
import { TAKSIT_AYLARI, aciklanamayanlar, taksitAlisverisleri, taksitCubuklari } from "@/lib/takvim";
import { HataHal } from "../Hal";
import { Satir } from "../Satir";
import { useTaksitTakvimi } from "./veri";
import s from "./Takvim.module.css";

/**
 * Taksit takvimi (/installments/schedule?months=6): aylık toplam çubukları (`months[].total`; yükseklik yalnız görsel),
 * altında alışverişler (sıradaki taksit "3/6", kalan tutar), bankanın tutarıyla açıklanamayan farklar ve notlar aynen.
 */
export function TaksitBolumu() {
  const q = useTaksitTakvimi();
  return (
    <section id="taksitler" className={s.panel} aria-labelledby="taksit-baslik" data-taksit-bolumu="">
      <h2 id="taksit-baslik" className="baslik2">
        Taksit takvimi
      </h2>
      {q.isPending ? (
        <div className={s.iskeletKucuk} role="status" aria-live="polite">
          <span className="gorunmez">Taksitler yükleniyor</span>
        </div>
      ) : q.isError ? (
        <HataHal baslik="Taksit takvimi alınamadı." metin={q.error.baslik} tekrar={() => void q.refetch()} />
      ) : q.data.total === 0 && taksitAlisverisleri(q.data).length === 0 ? (
        <p className="ikincil" data-taksit-yok="">
          Önümüzdeki {TAKSIT_AYLARI} ayda kartlarına düşecek taksit yok.
        </p>
      ) : (
        <TaksitIcerik t={q.data} />
      )}
    </section>
  );
}

function TaksitIcerik({ t }: { t: NonNullable<ReturnType<typeof useTaksitTakvimi>["data"]> }) {
  const cubuklar = taksitCubuklari(t);
  const alisverisler = taksitAlisverisleri(t);
  const farklar = aciklanamayanlar(t);
  return (
    <>
      <p className="ikincil">Aylık toplam · {TAKSIT_AYLARI} ayda {tutar(t.total)}</p>
      <ol className={s.aylar} data-taksit-aylari="">
        {cubuklar.map((c) => (
          <li key={c.anahtar} data-ay={c.anahtar}>
            <b className="num">{c.toplam > 0 ? tutar(c.toplam, { kurussuz: true }) : "—"}</b>
            <span className={s.ayCubukAlani} aria-hidden="true">
              <i className={c.toplam > 0 ? s.ayCubuk : s.ayCubukBos} style={{ height: `${Math.max(c.oran * 100, c.toplam > 0 ? 6 : 2)}%` }} />
            </span>
            <span className={s.ayAdi}>{c.ay}</span>
          </li>
        ))}
      </ol>
      <div className={s.satirlar} data-alisverisler="">
        {alisverisler.map((l) => (
          <Satir
            key={l.purchaseId}
            simge={l.merchant}
            baslik={l.merchant}
            alt={`${l.no}/${l.count} · kalan ${tutar(l.remainingAmount)} · ${l.kart}`}
            deger={<span className="num">{tutar(l.amount)}/ay</span>}
          />
        ))}
      </div>
      {farklar.length > 0 && (
        <ul className={s.notlar} data-aciklanamayan="">
          {farklar.map((f) => (
            <li key={f.anahtar}>
              {f.kart}, {f.ay}: bankanın taksit tutarı alışverişlerden {tutar(Math.abs(f.fark))} {f.fark > 0 ? "fazla" : "az"}.
              {f.not && ` ${f.not}`}
            </li>
          ))}
        </ul>
      )}
      {t.notes.length > 0 && (
        <ul className={s.notlar} data-taksit-notlari="">
          {t.notes.map((n) => (
            <li key={n}>{n}</li>
          ))}
        </ul>
      )}
    </>
  );
}
