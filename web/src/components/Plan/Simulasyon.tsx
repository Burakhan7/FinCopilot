"use client";
import { type FormEvent, useId, useState } from "react";
import { tarih, tutar } from "@/lib/bicim";
import { apiHatasiMi } from "@/lib/hata";
import { tarihSiniri, tutarAyristir } from "@/lib/kartlar";
import {
  SIM_TAKSIT_EN_COK,
  SIM_TURLERI,
  type Simulasyon,
  type SimulasyonIstegi,
  type SimulasyonTuru,
  ayAdi,
  cevapHali,
  guvenilirlikAdi,
} from "@/lib/plan";
import { Dugme } from "../Dugme";
import { Etiket } from "../Etiket";
import { HataHal, Iskelet } from "../Hal";
import { TutarAlani } from "../TutarAlani";
import { useSimulasyon } from "./veri";
import s from "./Plan.module.css";

const TAKSITLER = Array.from({ length: SIM_TAKSIT_EN_COK - 1 }, (_, i) => i + 2);
/** Ödeme listesinde en çok bu kadar satır (her ay harcamada 12 aya kadar). */
const ODEME_SINIRI = 12;

/**
 * "Bu harcamayı kaldırır mıyım?" (POST /simulate/expense): kaydetmez. Cevap önce (backend `verdict` + `verdictText` aynen;
 * kırmızı yalnız "kaldıramazsın"), sonra harcamasız ↔ harcamayla karşılaştırma, aylar ve ödemeler. "Kaba tahmin" ayları
 * ayrı görünür. Kart limiti yetmezse (`card_limit_insufficient`) cevap yine backend'den.
 */
export function SimulasyonBolumu({ bugun }: { bugun: string }) {
  const [metin, setMetin] = useState("");
  const [tur, setTur] = useState<SimulasyonTuru>("one_off");
  const [taksit, setTaksit] = useState(6);
  const [gun, setGun] = useState(bugun);
  const [istek, setIstek] = useState<SimulasyonIstegi | null>(null);
  const [denendi, setDenendi] = useState(false);
  const hataId = useId();
  const sinir = tarihSiniri(bugun);
  const t = tutarAyristir(metin);
  const tarihHatasi = gun !== "" && (gun < sinir.en || gun > sinir.enCok) ? "Tarih bugün ile bir yıl sonrası arasında olmalı." : null;
  const bosHata = denendi && t.tur === "bos" ? "Tutarı yaz." : null;
  const hata = t.tur === "hata" ? t.metin : (tarihHatasi ?? bosHata);
  const q = useSimulasyon(istek);

  const gonder = (e: FormEvent) => {
    e.preventDefault();
    setDenendi(true);
    if (t.tur !== "tamam" || tarihHatasi) return;
    setIstek({
      amount: t.deger,
      type: tur,
      installments: tur === "installment" ? taksit : null,
      startDate: gun && gun !== bugun ? gun : null,
      cardId: null,
      accountId: null,
    });
  };

  return (
    <section className={`${s.bolum} ${s.panel}`} aria-labelledby="sim-baslik" data-simulasyon="">
      <h2 id="sim-baslik" className="baslik2">
        Bu harcamayı kaldırır mıyım?
      </h2>
      <form className={s.form} onSubmit={gonder} noValidate>
        <TutarAlani className={s.alan} deger={metin} degistir={setMetin} sonuc={t} aciklamaId={hata ? hataId : undefined} placeholder="18.000" />
        <label className={s.alan}>
          <span>Nasıl?</span>
          <select value={tur} onChange={(e) => setTur(e.target.value as SimulasyonTuru)}>
            {SIM_TURLERI.map((x) => (
              <option key={x.deger} value={x.deger}>
                {x.ad}
              </option>
            ))}
          </select>
        </label>
        {tur === "installment" && (
          <label className={s.alan}>
            <span>Taksit</span>
            <select value={taksit} onChange={(e) => setTaksit(Number(e.target.value))}>
              {TAKSITLER.map((n) => (
                <option key={n} value={n}>
                  {n} taksit
                </option>
              ))}
            </select>
          </label>
        )}
        <label className={s.alan}>
          <span>{tur === "monthly" ? "İlk ay" : "Ne zaman?"}</span>
          <input type="date" value={gun} min={sinir.en} max={sinir.enCok} onChange={(e) => setGun(e.target.value)} aria-invalid={!!tarihHatasi} />
        </label>
        <div className={s.formDugme}>
          <Dugme type="submit" genis yukleniyor={istek !== null && q.isFetching}>
            {q.data ? "Başka tutar dene" : "Dene"}
          </Dugme>
        </div>
      </form>
      {hata && (
        <p id={hataId} className={s.alanHatasi} role="alert">
          {hata}
        </p>
      )}
      <p className={`${s.not} ikincil`}>Bu deneme hiçbir şey kaydetmez; harcama yapılmış sayılmaz.</p>

      <div aria-live="polite" data-sim-yanit="">
        {istek === null ? null : q.isPending ? (
          <Iskelet satir={4} etiket="Hesaplanıyor" />
        ) : q.isError ? (
          apiHatasiMi(q.error) && (q.error.durum === 400 || q.error.durum === 404) ? (
            <p className={s.alanHatasi} role="alert">
              {q.error.baslik}
            </p>
          ) : (
            <HataHal baslik="Deneme hesaplanamadı." metin={q.error?.baslik} tekrar={() => void q.refetch()} />
          )
        ) : (
          <Yanit d={q.data} />
        )}
      </div>
    </section>
  );
}

function Yanit({ d }: { d: Simulasyon }) {
  const hal = cevapHali(d);
  const b = d.before;
  const a = d.after;
  return (
    <div className={s.simYanit}>
      <div className={`${s.cevap} ${s[`cevap_${hal}`]}`} data-cevap={d.verdict} data-cevap-nedeni={d.verdictReason}>
        <p>{d.verdictText}</p>
      </div>

      {d.card && (
        <p className={s.simKart} data-sim-kart={d.card.cardId}>
          <b>
            {d.card.bankName} {d.card.cardName}
            {d.card.sonNo && <> ••&nbsp;{d.card.sonNo}</>}
          </b>
          {d.cardReason && <span className="ikincil">{d.cardReason}</span>}
        </p>
      )}

      {b && a && (
        <div className={s.tabloKap}>
          <table className={s.tablo} data-karsilastirma="">
            <thead>
              <tr>
                <th scope="col">
                  <span className="gorunmez">Ölçü</span>
                </th>
                <th scope="col" className={s.sag}>
                  Harcamasız
                </th>
                <th scope="col" className={s.sag}>
                  Harcamayla
                </th>
              </tr>
            </thead>
            <tbody>
              <tr>
                <th scope="row">En düşük bakiye</th>
                <td className={`${s.sag} num ${b.lowest < 0 ? "risk" : ""}`}>
                  {tutar(b.lowest)}
                  <small>{tarih(b.lowestDate, "gunAy")}</small>
                </td>
                <td className={`${s.sag} num ${a.lowest < 0 ? "risk" : ""}`} data-sonra-en-dusuk={a.lowest}>
                  {tutar(a.lowest)}
                  <small>{tarih(a.lowestDate, "gunAy")}</small>
                </td>
              </tr>
              <tr>
                <th scope="row">Bugünkü günlük limit</th>
                <td className={`${s.sag} num`}>{tutar(b.dailyLimit)}</td>
                <td className={`${s.sag} num`}>{tutar(a.dailyLimit)}</td>
              </tr>
              <tr>
                <th scope="row">Toplamın eksiye düştüğü gün</th>
                <td className={`${s.sag} ${b.firstNegative ? "risk" : ""}`}>{b.firstNegative ? tarih(b.firstNegative, "gunAy") : "Yok"}</td>
                <td className={`${s.sag} ${a.firstNegative ? "risk" : ""}`}>{a.firstNegative ? tarih(a.firstNegative, "gunAy") : "Yok"}</td>
              </tr>
            </tbody>
          </table>
        </div>
      )}

      {d.months.length > 0 && (
        <details className={s.ayrinti} data-aylar-kutusu="">
          <summary>
            Ay ay gör
            {d.months.some((m) => m.risky) && <span className="risk"> · {d.months.filter((m) => m.risky).length} riskli ay</span>}
          </summary>
          <div className={s.tabloKap}>
            <table className={`${s.tablo} ${s.yigin}`} data-aylar="">
              <thead>
                <tr>
                  <th scope="col">Ay</th>
                  <th scope="col" className={s.sag}>
                    Harcamasız en düşük
                  </th>
                  <th scope="col" className={s.sag}>
                    Harcamayla en düşük
                  </th>
                  <th scope="col" className={s.sag}>
                    Bu harcamadan
                  </th>
                </tr>
              </thead>
              <tbody>
                {d.months.map((m) => (
                  <tr
                    key={`${m.year}-${m.month}`}
                    className={m.reliability === "rough" ? s.kaba : undefined}
                    data-ay={`${m.year}-${m.month}`}
                    data-guvenilirlik={m.reliability}
                  >
                    <th scope="row">
                      {ayAdi(m)}
                      <small>{guvenilirlikAdi(m.reliability)}</small>
                    </th>
                    <td className={`${s.sag} num ${m.riskyBefore ? "risk" : ""}`} data-baslik="Harcamasız en düşük">{tutar(m.lowestBefore)}</td>
                    <td className={`${s.sag} num ${m.risky ? "risk" : ""}`} data-baslik="Harcamayla en düşük">
                      {tutar(m.lowestAfter)}
                      {m.risky && <span className="gorunmez">, güvenlik payının altında</span>}
                    </td>
                    <td className={`${s.sag} num`} data-baslik="Bu harcamadan">{m.expense > 0 ? tutar(m.expense) : "—"}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {d.months.some((m) => m.reliability === "rough") && (
            <p className={`${s.not} ikincil`}>
              <Etiket>Kaba tahmin</Etiket> ayları yalnız düzenli ödemeler, taksitler ve ortalama harcamayla; ilk 3 ay kadar güvenilir değil.
            </p>
          )}
        </details>
      )}

      {d.payments.length > 0 && (
        <>
          <h3 className={s.altBaslik}>Ödemeler</h3>
          <ul className={s.odemeler} data-odemeler="">
            {d.payments.slice(0, ODEME_SINIRI).map((p, i) => (
              <li key={i}>
                <span>
                  {tarih(p.date, "gunAy")} <span className="ikincil">{p.label}</span>
                </span>
                <span className="num">{tutar(p.amount)}</span>
              </li>
            ))}
          </ul>
          {d.payments.length > ODEME_SINIRI && <p className={`${s.not} ikincil`}>ve {d.payments.length - ODEME_SINIRI} ödeme daha.</p>}
        </>
      )}

      {d.notes.length > 0 && (
        <ul className={s.notlar}>
          {d.notes.map((n) => (
            <li key={n}>{n}</li>
          ))}
        </ul>
      )}
      <details className={s.ayrinti}>
        <summary>Nasıl hesaplandı?</summary>
        <p>{d.explanation}</p>
      </details>
    </div>
  );
}
