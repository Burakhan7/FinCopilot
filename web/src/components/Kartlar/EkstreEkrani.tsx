"use client";
import Link from "next/link";
import { tarih, tutar } from "@/lib/bicim";
import { apiHatasiMi } from "@/lib/hata";
import { type OdemePlani, gunMetni, kismenOdendi, planHali, siradakiTaksitler, yaklasiklar, yuzHali } from "@/lib/kartlar";
import { DugmeBag } from "../Dugme";
import { Etiket } from "../Etiket";
import { BosHal, HataHal, Iskelet } from "../Hal";
import { Ikon } from "../Ikon";
import { useBugun } from "../Hareketler/veri";
import { useDonguler, usePlan, useTaksitler } from "./veri";
import s from "./Kartlar.module.css";

/**
 * Ekstre ve ödeme seçenekleri (/kartlar/{id}): /cards/{id}/payment-plan. Hâl tablosu `planHali` (paid nötr, full mavi,
 * aktarım gerekiyorsa "Aktarımla…", full_after_income sakin, partial/shortfall kırmızı, gecikme ayrı kırmızı şerit). Adımlar
 * aynen; ödemeyi kullanıcı bankanın uygulamasından yapar (düğme yok). KMH ve nakit avans seçenek değildir. Kart başkasının
 * ya da yoksa 404 → "Bu kart bulunamadı".
 */
export function EkstreEkrani({ id }: { id: string }) {
  const bugun = useBugun();
  const plan = usePlan(id);
  const dongu = useDonguler();
  const d = dongu.data?.find((x) => x.cardId === id) ?? null;

  if (plan.isError && apiHatasiMi(plan.error) && plan.error.durum === 404)
    return (
      <>
        <Geri />
        <h1 className={`baslik1 ${s.sayfaBasligi}`}>Ekstre</h1>
        <BosHal
          baslik="Bu kart bulunamadı"
          metin="Kart bağlantısı kaldırılmış ya da bu kart sana ait değil."
          eylem={<DugmeBag href="/kartlar">Kartlara dön</DugmeBag>}
        />
      </>
    );
  if (plan.isError)
    return (
      <>
        <Geri />
        <h1 className={`baslik1 ${s.sayfaBasligi}`}>Ekstre</h1>
        <HataHal baslik="Ödeme planı alınamadı." metin={plan.error.baslik} tekrar={() => void plan.refetch()} />
      </>
    );
  if (plan.isPending || !bugun)
    return (
      <>
        <Geri />
        <h1 className={`baslik1 ${s.sayfaBasligi}`}>{d ? `${d.cardName} ekstresi` : "Ekstre"}</h1>
        <Iskelet satir={6} etiket="Ödeme planı yükleniyor" />
      </>
    );

  const p = plan.data;
  const hal = planHali(p);
  const yuz = d ? yuzHali(d, bugun) : null;
  const gecti = !!p.dueDate && p.dueDate < bugun && p.remainingDebt > 0;
  const borcVar = p.remainingDebt > 0;
  const tutarMetni = tutar(p.remainingDebt);

  return (
    <div className={s.ekstre} data-plan={p.status}>
      <Geri />
      <h1 className={`baslik1 ${s.sayfaBasligi}`}>{p.cardName} ekstresi</h1>
      <p className="ikincil">
        {p.bankName}
        {p.sonNo && <> ••&nbsp;{p.sonNo}</>}
        {p.dueDate && (
          <>
            {" "}
            · son ödeme {tarih(p.dueDate, "gunAy")}
            {!gecti && borcVar && d?.daysUntilDue != null && d.upcomingDueDate === p.dueDate && <>, {gunMetni(d.daysUntilDue)} kaldı</>}
          </>
        )}
      </p>

      {p.statementDate && (
        <>
          <p className={`${s.buyukTutar} buyuk-tutar`} style={{ "--n": tutarMetni.length } as React.CSSProperties} data-kalan-borc="">
            {tutarMetni}
          </p>
          <p className="ikincil">
            Kalan borç
            {kismenOdendi(p) && <> · ekstre borcu {tutar(p.periodDebt)}</>}
            {p.periodDebt < 0 && <> · ekstre borcu {tutar(p.periodDebt)} (fazla ödeme)</>}
            {borcVar && (
              <>
                {" "}
                · asgari {tutar(p.minPayment)}
                {p.remainingMinPayment !== p.minPayment && <>, kalan asgari {tutar(p.remainingMinPayment)}</>}
              </>
            )}
          </p>
        </>
      )}

      {p.overdue ? (
        <p className={`${s.serit} ${s.seritRisk}`} role="alert" data-serit="gecikme">
          <Ikon ad="uyari" /> Son ödeme günü geçti; asgari ödeme yapılmadı.
        </p>
      ) : (
        gecti && (
          <p className={s.serit} data-serit="faiz">
            Son ödeme günü geçti; asgari ödendi, kalan borca faiz işliyor.
          </p>
        )
      )}

      <section className={[s.hal, s[`hal_${hal.renk}`]].join(" ")} data-hal={hal.tur} data-renk={hal.renk} aria-labelledby="plan-baslik">
        <h2 id="plan-baslik" className={s.halBaslik}>
          {hal.baslik}
        </h2>
        {p.status === "full_after_income" && <p className={s.halTarih}>{tarih(p.payFrom, "uzun")} tarihinden sonra öde.</p>}
        <p>{p.explanation}</p>
        <HalTutarlari p={p} />
        {p.steps.length > 0 && (
          <ol className={s.adimlar} aria-label="Ödeme adımları">
            {p.steps.map((a, i) => (
              <li key={`${a.accountId}-${i}`} data-aktarim={a.transfer ? "" : undefined}>
                {a.text}
                {a.transfer && (
                  <>
                    {" "}
                    <Etiket tur="mavi">Aktarım</Etiket>
                  </>
                )}
              </li>
            ))}
          </ol>
        )}
        {hal.tur !== "paid" && hal.tur !== "ekstreYok" && (
          <p className={s.bankadan}>Ödemeyi bankanın uygulamasından yaparsın; FinCopilot para göndermez.</p>
        )}
      </section>

      {borcVar && (
        <section aria-labelledby="secenekler-baslik" className={s.bolum} data-secenekler="">
          <h2 id="secenekler-baslik" className="baslik2">
            Seçenekler
          </h2>
          <dl className={s.satirlar}>
            <div data-secenek="tamami">
              <dt>
                Tamamını öde <span className="ikincil num">{tutarMetni}</span>
              </dt>
              <dd>Faiz yok</dd>
            </div>
            {p.remainingMinPayment > 0 ? (
              <>
                <div data-secenek="asgari">
                  <dt>
                    Yalnız asgari <span className="ikincil num">{tutar(p.remainingMinPayment)}</span>
                  </dt>
                  <dd className="num">
                    {p.interestIfMinPaid ? <>yaklaşık {tutar(p.interestIfMinPaid.total)} faiz</> : "—"}
                  </dd>
                </div>
                <div data-secenek="hic">
                  <dt>Hiç ödeme</dt>
                  <dd>Gecikme faizi işler, kredi notunu etkileyebilir.</dd>
                </div>
              </>
            ) : (
              // Asgari ödenmiş: gecikme yok; kalanı ödememenin bedeli akdi faiz.
              <div data-secenek="asgari">
                <dt>Asgari ödendi, kalanı sonra</dt>
                <dd className="num">
                  {p.interestIfMinPaid ? <>yaklaşık {tutar(p.interestIfMinPaid.total)} faiz</> : "Kalan borca faiz işler"}
                </dd>
              </div>
            )}
          </dl>
          {p.interestIfMinPaid && <p className={s.dipnot}>{p.interestIfMinPaid.explanation}</p>}
        </section>
      )}

      {p.notes.length > 0 && (
        <ul className={s.notlar} aria-label="Notlar" data-notlar="">
          {p.notes.map((n) => (
            <li key={n}>{n}</li>
          ))}
        </ul>
      )}

      <section aria-labelledby="yeni-donem-baslik" className={s.bolum}>
        <h2 id="yeni-donem-baslik" className="baslik2">
          Sıradaki ekstre
        </h2>
        <dl className={s.satirlar}>
          <div>
            <dt>Yeni dönem harcaması (bekleyenler dahil)</dt>
            <dd className="num" data-yeni-donem="">
              {tutar(p.openPeriodKnown)}
            </dd>
          </div>
          {p.nextStatementDate && (
            <div>
              <dt>Sıradaki kesim</dt>
              <dd>{tarih(p.nextStatementDate, "uzun")}</dd>
            </div>
          )}
        </dl>
        <Taksitler id={id} />
      </section>

      {d && yaklasiklar(d).length > 0 && (
        <ul className={s.yaklasikNotlar} aria-label="Yaklaşık değerler">
          {yaklasiklar(d).map((x) => (
            <li key={x.alan}>{x.metin}</li>
          ))}
        </ul>
      )}
      {yuz?.tur === "ekstreYok" && d?.explanation && <p className="ikincil">{d.explanation}</p>}

      <p className={s.bagSatiri}>
        <Link href={`/hareketler?kart=${id}`} className={s.bag}>
          Kart hareketleri
        </Link>
      </p>
    </div>
  );
}

function HalTutarlari({ p }: { p: OdemePlani }) {
  if (p.status === "partial")
    return (
      <dl className={s.halTutar}>
        <div>
          <dt>En çok ödenebilir</dt>
          <dd className="num">{tutar(p.payAmount)}</dd>
        </div>
        <div>
          <dt>Kalan</dt>
          <dd className="num">{tutar(p.remainingAfter)}</dd>
        </div>
        {p.interest && (
          <div>
            <dt>Tahmini faiz</dt>
            <dd className="num">{tutar(p.interest.total)}</dd>
          </div>
        )}
      </dl>
    );
  if (p.status === "shortfall")
    return (
      <dl className={s.halTutar}>
        <div>
          <dt>Asgariden eksik</dt>
          <dd className="num">{tutar(p.shortfall)}</dd>
        </div>
        {p.lateInterest !== null && (
          <div>
            <dt>Tahmini gecikme faizi</dt>
            <dd className="num">{tutar(p.lateInterest)}</dd>
          </div>
        )}
      </dl>
    );
  return null;
}

function Taksitler({ id }: { id: string }) {
  const q = useTaksitler();
  if (q.isPending) return <Iskelet satir={2} etiket="Taksitler yükleniyor" />;
  if (q.isError) return <HataHal baslik="Taksitler alınamadı." metin={q.error.baslik} tekrar={() => void q.refetch()} />;
  const d = siradakiTaksitler(q.data, id);
  return (
    <div className={s.taksitler} data-taksitler="">
      <h3 className={s.altBaslik}>Sıradaki ekstreye girecek taksitler{d && <> (kesim {tarih(d.statementDate, "gunAy")})</>}</h3>
      {!d || d.lines.length === 0 ? (
        <p className="ikincil">Sıradaki ekstreye girecek taksit yok.</p>
      ) : (
        <>
          <ul className={s.taksitListe}>
            {d.lines.map((l) => (
              <li key={l.purchaseId}>
                <span>
                  {l.merchant}, {l.no}/{l.count}
                </span>
                <span className="num">{tutar(l.amount)}</span>
              </li>
            ))}
          </ul>
          <p className="ikincil">
            Toplam <span className="num">{tutar(d.total)}</span>
            {d.source === "calculated" && " (alışverişlerden hesaplandı)"}
          </p>
          {d.unexplainedNote && <p className="ikincil">{d.unexplainedNote}</p>}
        </>
      )}
    </div>
  );
}

function Geri() {
  return (
    <p className={s.geri}>
      <Link href="/kartlar" className={s.bag}>
        ← Kartlar
      </Link>
    </p>
  );
}
