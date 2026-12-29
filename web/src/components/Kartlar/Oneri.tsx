"use client";
import { useEffect, useId, useState } from "react";
import { tarih } from "@/lib/bicim";
import { apiHatasiMi } from "@/lib/hata";
import { ONERI_BEKLEME_MS, TAKSIT_EN_COK, type KartOnerisi, tarihSiniri, tutarAyristir } from "@/lib/kartlar";
import { HataHal, Iskelet } from "../Hal";
import { type OneriIstegi, useOneri } from "./veri";
import s from "./Kartlar.module.css";

const TAKSITLER = Array.from({ length: TAKSIT_EN_COK - 1 }, (_, i) => i + 2);

/**
 * "Hangi kartla alayım?" (POST /cards/recommend). Tutar Türkçe yazılır (6000, 6.000, 6.000,50); istek yazmayı bıraktıktan
 * 400 ms sonra gider, her tuşta değil. Yanıt isteğin anahtarında: eski isteğin geç gelen yanıtı yenisinin yerine geçmez.
 * Metinler (reason, notes, explanation, excluded.reason) backend'den aynen.
 */
export function Oneri({ bugun }: { bugun: string }) {
  const [metin, setMetin] = useState("");
  const [taksit, setTaksit] = useState(1);
  const [gun, setGun] = useState(bugun);
  // Yazmayı bırakınca gönderilecek isteğin anahtarı (bekleme dolana kadar eski anahtar; o sırada cevap gösterilmez).
  const [bekleyen, setBekleyen] = useState<string | null>(null);
  const sinir = tarihSiniri(bugun);
  const tutarId = useId();
  const hataId = useId();

  const t = tutarAyristir(metin);
  const tarihHatasi = gun !== "" && (gun < sinir.en || gun > sinir.enCok) ? "Tarih bugün ile bir yıl sonrası arasında olmalı." : null;
  const gecerli = t.tur === "tamam" && !tarihHatasi;
  const tutarDegeri = t.tur === "tamam" ? t.deger : null;

  const aday: OneriIstegi | null =
    gecerli && tutarDegeri !== null ? { amount: tutarDegeri, installments: taksit > 1 ? taksit : null, date: gun && gun !== bugun ? gun : null } : null;
  const adayAnahtari = aday ? JSON.stringify(aday) : null;
  useEffect(() => {
    if (adayAnahtari === null) return;
    const z = setTimeout(() => setBekleyen(adayAnahtari), ONERI_BEKLEME_MS);
    return () => clearTimeout(z);
  }, [adayAnahtari]);
  const istek = adayAnahtari !== null && bekleyen === adayAnahtari ? aday : null;

  const q = useOneri(istek);
  const hata = t.tur === "hata" ? t.metin : tarihHatasi;
  return (
    <section className={s.oneri} aria-labelledby="oneri-baslik" data-oneri="">
      <h2 id="oneri-baslik" className="baslik2">
        Hangi kartla alayım?
      </h2>
      <form className={s.oneriFormu} onSubmit={(e) => e.preventDefault()} noValidate>
        <label className={s.alan} htmlFor={tutarId}>
          <span>Tutar</span>
          <input
            id={tutarId}
            inputMode="decimal"
            autoComplete="off"
            placeholder="6.000"
            value={metin}
            onChange={(e) => setMetin(e.target.value)}
            aria-invalid={t.tur === "hata"}
            aria-describedby={hata ? hataId : undefined}
          />
        </label>
        <label className={s.alan}>
          <span>Taksit</span>
          <select value={taksit} onChange={(e) => setTaksit(Number(e.target.value))}>
            <option value={1}>Tek çekim</option>
            {TAKSITLER.map((n) => (
              <option key={n} value={n}>
                {n} taksit
              </option>
            ))}
          </select>
        </label>
        <label className={s.alan}>
          <span>Ne zaman?</span>
          <input type="date" value={gun} min={sinir.en} max={sinir.enCok} onChange={(e) => setGun(e.target.value)} aria-invalid={!!tarihHatasi} />
        </label>
      </form>
      {hata && (
        <p id={hataId} className={s.alanHatasi} role="alert">
          {hata}
        </p>
      )}
      <div aria-live="polite" data-oneri-yanit="">
        {t.tur === "bos" ? (
          <p className="ikincil">Tutarı yaz; en uzun faizsiz süreyi veren kartı gösterelim.</p>
        ) : istek === null || hata ? null : q.isPending ? (
          <Iskelet satir={2} etiket="Öneri hesaplanıyor" />
        ) : q.isError ? (
          apiHatasiMi(q.error) && q.error.durum === 400 ? (
            <p className={s.alanHatasi} role="alert">
              {q.error.baslik}
            </p>
          ) : (
            <HataHal baslik="Öneri alınamadı." tekrar={() => void q.refetch()} />
          )
        ) : (
          <Yanit o={q.data} />
        )}
      </div>
    </section>
  );
}

function Yanit({ o }: { o: KartOnerisi }) {
  const r = o.recommended;
  return (
    <>
      {r ? (
        <div className={s.oneriKutu} data-onerilen={r.cardId}>
          {/* Tek aday varken "en iyisi" denmez. */}
          <p className={s.oneriUst}>{o.alternatives.length === 0 ? "Bu kartla alabilirsin" : "Önerilen kart"}</p>
          <p className={s.oneriAd}>
            <b>
              {r.cardName}, {r.interestFreeDays} gün faizsiz
            </b>
            <span className="ikincil">
              {r.bankName}
              {r.sonNo && <> ••&nbsp;{r.sonNo}</>} · son ödeme {tarih(r.dueDate, "gunAy")}
            </span>
          </p>
          <p>{r.reason}</p>
          {r.notes.length > 0 && (
            <ul className={s.notlar}>
              {r.notes.map((n) => (
                <li key={n}>{n}</li>
              ))}
            </ul>
          )}
        </div>
      ) : (
        <p className={s.oneriYok} data-oneri-yok="">
          {o.explanation}
        </p>
      )}
      {o.alternatives.length > 0 && (
        <>
          <h3 className={s.altBaslik}>Diğer kartlar</h3>
          <ul className={s.digerleri}>
            {o.alternatives.map((a) => (
              <li key={a.cardId} data-alternatif={a.cardId}>
                <b>
                  {a.cardName}, {a.interestFreeDays} gün faizsiz
                </b>
                <span className="ikincil">{a.reason}</span>
              </li>
            ))}
          </ul>
        </>
      )}
      {o.excluded.length > 0 && (
        <details className={s.elenenler}>
          <summary>Uygun olmayan kartlar ({o.excluded.length})</summary>
          <ul>
            {o.excluded.map((e) => (
              <li key={e.cardId} data-elenen={e.cardId}>
                <b>
                  {e.cardName}
                  {e.sonNo && <> ••&nbsp;{e.sonNo}</>}
                </b>
                <span className="ikincil">{e.reason}</span>
              </li>
            ))}
          </ul>
        </details>
      )}
    </>
  );
}
