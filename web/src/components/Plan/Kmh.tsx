"use client";
import Link from "next/link";
import { tarih, tutar } from "@/lib/bicim";
import { type KmhHesabi, type KmhOzeti, donemMetni, gecmisTutari, kmhHali, odenenDonemi } from "@/lib/plan";
import { BaglantiKapisi } from "../BaglantiKapisi";
import { Etiket } from "../Etiket";
import { HataHal, Iskelet } from "../Hal";
import { useKmh } from "./veri";
import s from "./Plan.module.css";

/** KMH limiti ÖHVPS yanıtında yok (S33): kalan limit yazılamaz. */
const LIMIT_NOTU = "KMH limitin bankadan gelmiyor; bu yüzden limitine ne kadar kaldığını gösteremiyoruz.";

/** Plan'daki kısa KMH özeti: şu an KMH'deki hesaplar ve son 12 ayda ödenen faiz; ayrıntı /plan/kmh. */
export function KmhOzetBolumu() {
  const q = useKmh();
  return (
    <section className={s.bolum} aria-labelledby="kmh-ozet-baslik" data-kmh-ozet="">
      <div className={s.bolumUst}>
        <h2 id="kmh-ozet-baslik" className="baslik2">
          KMH
        </h2>
        <Link href="/plan/kmh" className="bag-yalin">
          Detay
        </Link>
      </div>
      {q.isPending ? (
        <Iskelet satir={2} etiket="KMH özeti yükleniyor" />
      ) : q.isError ? (
        <HataHal baslik="KMH özeti alınamadı." metin={q.error.baslik} tekrar={() => void q.refetch()} />
      ) : (
        <KmhOzetIcerik k={q.data} />
      )}
    </section>
  );
}

function KmhOzetIcerik({ k }: { k: KmhOzeti }) {
  const hal = kmhHali(k);
  if (hal === "hic") return <p className="ikincil">Son 12 ayda KMH kullanmadın; ödediğin KMH faizi yok.</p>;
  return (
    <dl className={s.lv}>
      {k.inKmh.map((a) => (
        <div key={a.accountId} data-kmh-simdi={a.accountId}>
          <dt>{`${a.bankName} ${a.accountName} şu an KMH'de`}</dt>
          <dd className="num risk">{tutar(a.kmhUsed)}</dd>
        </div>
      ))}
      <div>
        <dt>Son 12 ayda ödenen faiz{k.paidIncludesEstimate && " (tahmini dahil)"}</dt>
        <dd className="num">{tutar(k.paidTotal)}</dd>
      </div>
    </dl>
  );
}

/**
 * KMH ayrıntısı (/plan/kmh, GET /kmh): son 12 ayda ödenen faiz ve dönemi; şu an KMH'deki hesapta borç, eksi gün sayısı,
 * bu dönemin tahmini faizi ve kurtarma önerisi (adımlar aynen); geçmiş dönemlerde bankanın tahakkuku varsa o, yoksa
 * "tahmini". Hiç kullanılmamışsa kısa, sakin metin (sıfırlarla dolu tablo yok).
 */
export function KmhEkrani() {
  return (
    <div className={s.dar}>
      <p className={s.geri}>
        <Link href="/plan" className="bag-yalin">
          ← Plan
        </Link>
      </p>
      <h1 className={`baslik1 ${s.sayfaBasligi}`}>KMH</h1>
      <BaglantiKapisi beklemeMetni="KMH geçmişin eşitleme bitince görünür.">
        <KmhGovde />
      </BaglantiKapisi>
    </div>
  );
}

function KmhGovde() {
  const q = useKmh();
  return (
    <>
      {q.isPending ? (
        <Iskelet satir={6} etiket="KMH yükleniyor" />
      ) : q.isError ? (
        <HataHal baslik="KMH bilgisi alınamadı." metin={q.error.baslik} tekrar={() => void q.refetch()} />
      ) : (
        <KmhIcerik k={q.data} />
      )}
    </>
  );
}

function KmhIcerik({ k }: { k: KmhOzeti }) {
  const hal = kmhHali(k);
  const donem = odenenDonemi(k);
  if (hal === "hic")
    return (
      <div data-kmh-hal="hic">
        <p className="ikincil">
          Son 12 ayda hiçbir hesabın eksiye düşmedi; KMH faizi ödemedin. Bir hesap eksiye düşerse borcu ve işleyen faizi burada görürsün.
        </p>
        <p className={`${s.not} ikincil`}>{LIMIT_NOTU}</p>
      </div>
    );
  return (
    <div data-kmh-hal={hal}>
      <p className="ikincil">
        {hal === "simdi" ? `${k.inKmh.length === 1 ? "Bir hesabın" : `${k.inKmh.length} hesabın`} şu an eksi.` : "Şu an hiçbir hesabın eksi değil."}
      </p>
      <p className={`${s.buyukTutar} buyuk-tutar num`} data-odenen={k.paidTotal}>
        {tutar(k.paidTotal)}
      </p>
      <p className="ikincil">
        son 12 ayda ödediğin KMH faizi, vergiler dahil
        {donem && ` (${donemMetni(donem.from, donem.to)})`}
        {k.paidIncludesEstimate && <> · bir kısmı tahmini: hesapta bankanın faiz satırı yok</>}
      </p>
      {k.parametersApproximate && (
        <p className={`${s.not} ikincil`}>Faiz oranlarının bugün için güncel değeri yok; en yakın değerlerle hesaplandı.</p>
      )}

      {[...k.inKmh, ...k.pastUse].map((a) => (
        <KmhHesapKarti key={a.accountId} a={a} />
      ))}

      <details className={s.ayrinti}>
        <summary>Faiz nasıl hesaplanıyor?</summary>
        <p>{k.formula}</p>
      </details>
      <p className={`${s.not} ikincil`}>{LIMIT_NOTU}</p>
    </div>
  );
}

function KmhHesapKarti({ a }: { a: KmhHesabi }) {
  const gecmis = a.history.filter((h) => gecmisTutari(h).tutar > 0 || h.estimate.negativeDays > 0);
  return (
    <section
      className={s.kmhHesap}
      aria-label={`${a.bankName} ${a.accountName}`}
      data-kmh-hesap={a.accountId}
      data-kmh-simdi={a.inKmh ? "" : undefined}
    >
      <h2 className="baslik2">
        {a.bankName} {a.accountName}
      </h2>
      {a.inKmh ? (
        <>
          <dl className={s.lv}>
            <div>
              <dt>KMH borcu</dt>
              <dd className="num risk">{tutar(a.kmhUsed)}</dd>
            </div>
            {a.negativeStreakDays > 0 && (
              <div>
                <dt>Kaç gündür eksi</dt>
                <dd className="num">{a.negativeStreakDays} gün</dd>
              </div>
            )}
            <div>
              <dt>
                Bu dönem tahmini faiz <small className="ikincil">{donemMetni(a.current.from, a.current.to)}</small>
              </dt>
              <dd className="num">{tutar(a.current.total)}</dd>
            </div>
          </dl>
          {a.current.note && <p className={`${s.not} ikincil`}>{a.current.note}</p>}
          {a.rescue && a.rescue.kind !== "hidden" && (
            <div className={s.kurtarma} data-kurtarma={a.rescue.kind}>
              <p>{a.rescue.explanation}</p>
              {a.rescue.steps.length > 0 && (
                <>
                  <ol className={s.adimlar}>
                    {a.rescue.steps.map((x, i) => (
                      <li key={i}>{x.text}</li>
                    ))}
                  </ol>
                  <p className={`${s.not} ikincil`}>Aktarımı bankanın uygulamasından yaparsın.</p>
                </>
              )}
            </div>
          )}
        </>
      ) : (
        <p className="ikincil">Şu an eksi değil. Son 12 ayda ödenen faiz {tutar(a.paid.total)}.</p>
      )}
      <p className={`${s.not} ikincil`}>{a.explanation}</p>
      {a.approximateReason && <p className={`${s.not} ikincil`}>{a.approximateReason}</p>}

      {gecmis.length > 0 && (
        <>
          <h3 className={s.altBaslik}>Geçmiş dönemler</h3>
          <ul className={s.gecmis} data-kmh-gecmis="">
            {gecmis.map((h) => {
              const g = gecmisTutari(h);
              return (
                <li key={h.estimate.from} data-kaynak={g.kaynak}>
                  <span>
                    {donemMetni(h.estimate.from, h.estimate.to)}
                    <small className="ikincil">
                      {h.estimate.negativeDays} gün eksi
                      {h.estimate.approximate && " · yaklaşık"}
                    </small>
                    {h.estimate.note && <small className="ikincil">{h.estimate.note}</small>}
                  </span>
                  <span className="num">
                    {tutar(g.tutar)} {g.kaynak === "tahmini" ? <Etiket>Tahmini</Etiket> : <small className="ikincil">bankanın tahakkuku</small>}
                  </span>
                </li>
              );
            })}
          </ul>
        </>
      )}
      {a.paid.source === "estimate" && (
        <p className={`${s.not} ikincil`}>
          Bu hesapta bankanın faiz satırı yok; ödenen faiz {tarih(a.paid.from, "gunAy")} – {tarih(a.paid.to, "gunAy")} gün sonu bakiyelerinden tahmin.
        </p>
      )}
    </section>
  );
}
