"use client";
import { useQuery } from "@tanstack/react-query";
import { useRouter, useSearchParams } from "next/navigation";
import { oku } from "@/lib/bankaIstemcisi";
import { tarih, tutar } from "@/lib/bicim";
import { esitlemeOzeti } from "@/lib/esitleme";
import {
  DONEMLER,
  type Donem,
  type Tahmin,
  donemAyristir,
  egilimMi,
  enDusuk,
  gorunumRiskleri,
  hesapAyristir,
  planAdresi,
  toplamArtidaHesapEksi,
} from "@/lib/plan";
import { BankaBaglaKarti } from "../Banka/BankaBaglaKarti";
import { DugmeBag } from "../Dugme";
import { Etiket } from "../Etiket";
import { BosHal, HataHal } from "../Hal";
import { useBugun } from "../Hareketler/veri";
import { RIZALAR } from "../Kabuk/EsitlemeAlani";
import { Kutu } from "../Kutu";
import { Aktarimlar } from "./Aktarim";
import { Grafik } from "./Grafik";
import { KmhOzetBolumu } from "./Kmh";
import { SimulasyonBolumu } from "./Simulasyon";
import { useHesaplar, useTahmin } from "./veri";
import s from "./Plan.module.css";

/**
 * Plan (/plan): nakit akışı grafiği (/forecast, 30/60/90 gün, toplam ya da tek hesap; ikisi de adreste `?gun=`, `?hesap=`),
 * önleyici aktarım, "Bu harcamayı kaldırır mıyım?" (/simulate/expense) ve KMH özeti (/kmh). Uyarıdan gelen `?hesap=`
 * o hesabı seçer. Bölümler ayrı yüklenir ve ayrı hata verir. 1024 px üstünde grafiğin altında iki sütun (mock).
 */
export function PlanEkrani() {
  const rizalar = useQuery({
    queryKey: RIZALAR,
    queryFn: () => oku("/consents"),
  });
  const ozet = rizalar.data ? esitlemeOzeti(rizalar.data) : null;
  return (
    <div className={s.ekran}>
      <h1 className={`baslik1 ${s.sayfaBasligi}`}>Plan</h1>
      {rizalar.isPending ? (
        <div className={s.iskeletGrafik} role="status" aria-live="polite">
          <span className="gorunmez">Yükleniyor</span>
        </div>
      ) : rizalar.isError ? (
        <HataHal metin={rizalar.error.baslik} tekrar={() => void rizalar.refetch()} />
      ) : ozet!.baglanti === "yok" ? (
        <BankaBaglaKarti />
      ) : ozet!.baglanti === "kapali" ? (
        <BosHal
          baslik="Banka bağlantıların kapandı"
          metin="Bankanda verdiğin izin bitti ya da kapatıldı; tahmin için güncel bakiyeni göremiyoruz. Yeniden bağlayınca güncellenir."
          eylem={<DugmeBag href="/banka">Yeniden bağla</DugmeBag>}
        />
      ) : ozet!.hepsiIlkYuklemede ? (
        <Kutu tur="yumusak" aria-live="polite">
          <h2 className="baslik2">Hareketlerin bankadan geliyor</h2>
          <p className="ikincil" style={{ margin: 0 }}>
            {ozet!.ilkYukleme.join(", ")} için son 12 ayın hareketleri alınıyor. Plan, düzenli ödemelerin bulununca dolar.
          </p>
        </Kutu>
      ) : (
        <PlanIcerik />
      )}
    </div>
  );
}

function PlanIcerik() {
  const params = useSearchParams();
  const router = useRouter();
  const bugun = useBugun();
  const donem = donemAyristir(params.get("gun"));
  const q = useTahmin(donem);
  const hesaplar = useHesaplar();
  const git = (d: Donem, h: string | null) => router.replace(planAdresi(d, h), { scroll: false });

  if (q.isPending)
    return (
      <div className={s.iskeletGrafik} role="status" aria-live="polite">
        <span className="gorunmez">Tahmin yükleniyor</span>
      </div>
    );
  if (q.isError) return <HataHal baslik="Nakit akışı tahmini alınamadı." metin={q.error.baslik} tekrar={() => void q.refetch()} />;
  const t = q.data;

  if (t.accounts.length === 0) {
    const yalnizDoviz = (hesaplar.data ?? []).length > 0;
    return (
      <div data-plan-bos={yalnizDoviz ? "doviz" : "hesap-yok"}>
        <BosHal
          baslik={yalnizDoviz ? "Tahmin için TL vadesiz hesap gerekiyor" : "Bağlı vadesiz hesabın yok"}
          metin={
            yalnizDoviz
              ? "Bağlı hesapların döviz ya da vadeli hesap. Nakit akışı TL vadesiz hesaplarla tahmin edilir; döviz hesapları TL'ye çevrilmez."
              : "Nakit akışı tahmini için bir TL vadesiz hesap bağla."
          }
          eylem={<DugmeBag href="/banka">Banka bağla</DugmeBag>}
        />
      </div>
    );
  }

  const hesap = hesapAyristir(params.get("hesap"), t);
  return (
    <div className={s.izgara}>
      <section
        className={`${s.alanGrafik} ${s.panel}`}
        aria-labelledby="grafik-baslik"
        data-plan-grafik=""
        data-donem={donem}
        data-hesap={hesap ?? "toplam"}
      >
        <GrafikBasligi t={t} donem={donem} hesap={hesap} git={git} />
        <Grafik t={t} hesap={hesap} donem={donem} />
        <Riskler t={t} hesap={hesap} sec={(h) => git(donem, h)} />
        <Notlar t={t} />
      </section>
      <div className={s.alanSol}>
        {t.transfers.length > 0 && <Aktarimlar liste={t.transfers} donem={donem} />}
        <KmhOzetBolumu />
      </div>
      <div className={s.alanSag}>{bugun && <SimulasyonBolumu bugun={bugun} />}</div>
    </div>
  );
}

function GrafikBasligi({ t, donem, hesap, git }: { t: Tahmin; donem: Donem; hesap: string | null; git: (d: Donem, h: string | null) => void }) {
  const a = hesap ? t.accounts.find((x) => x.accountId === hesap)! : null;
  const low = enDusuk(t, hesap);
  return (
    <div className={s.grafikUst}>
      <div>
        <h2 id="grafik-baslik" className="baslik2">
          Önümüzdeki {donem} gün
        </h2>
        <p className="ikincil" data-gorunum="">
          {a ? `${a.bankName} ${a.name}` : "Tüm TL vadesiz hesaplarının toplamı"} · en düşük gün {tarih(low.gun, "gunAy")},{" "}
          <span className={`num ${low.bakiye < 0 ? "risk" : ""}`}>{tutar(low.bakiye)}</span>
        </p>
      </div>
      <div className={s.secimler}>
        <div className={s.seg} role="group" aria-label="Dönem">
          {DONEMLER.map((d) => (
            <button key={d} type="button" aria-pressed={d === donem} onClick={() => git(d, hesap)} data-donem-dugme={d}>
              {d} gün
            </button>
          ))}
        </div>
        <label className={s.hesapSecimi}>
          <span className="gorunmez">Hesap</span>
          <select value={hesap ?? ""} onChange={(e) => git(donem, e.target.value || null)} data-hesap-secimi="">
            <option value="">Toplam</option>
            {t.accounts.map((x) => (
              <option key={x.accountId} value={x.accountId}>
                {x.bankName} {x.name}
              </option>
            ))}
          </select>
        </label>
      </div>
    </div>
  );
}

/** Risk metinleri aynen; yalnız harcama hızından olanlar etiketli (aktarım önerilmez). Toplam artıdayken eksiye düşen hesap ayrıca söylenir. */
function Riskler({ t, hesap, sec }: { t: Tahmin; hesap: string | null; sec: (h: string) => void }) {
  const riskler = gorunumRiskleri(t, hesap);
  const gizli = toplamArtidaHesapEksi(t, hesap);
  if (riskler.length === 0 && !t.firstNegative)
    return (
      <p className={s.sakin} data-risk-yok="">
        {hesap ? "Bu dönemde bu hesap eksiye düşmüyor." : "Bu dönemde toplamın da hesaplarının da eksiye düşmüyor."}
      </p>
    );
  return (
    <div className={s.riskler} data-riskler="">
      {!hesap && t.firstNegative && (
        <p className={s.riskSatiri} data-toplam-eksi={t.firstNegative}>
          <b className="risk">Toplam bakiyen {tarih(t.firstNegative, "gunAy")} tarihinde eksiye düşüyor.</b> Bu tarihte bütün hesaplarındaki para
          ödemelere yetmiyor; aktarım çözmez.
        </p>
      )}
      {gizli.length > 0 && (
        <p className={s.riskSatiri}>Toplamın bu dönem artıda kalıyor ama bazı hesapların eksiye düşüyor; çubuklar o günleri kırmızı gösteriyor.</p>
      )}
      <ul className={s.riskListesi}>
        {riskler.map((r) => (
          <li key={r.accountId} data-risk={r.accountId} data-egilim={egilimMi(t, r) ? "" : undefined}>
            {egilimMi(t, r) && <Etiket>Bu hızla harcarsan</Etiket>} {r.text}
            {!hesap && (
              <button type="button" className={s.bagDugme} onClick={() => sec(r.accountId)}>
                Bu hesabı göster
              </button>
            )}
          </li>
        ))}
      </ul>
    </div>
  );
}

/** Notlar ve açıklama aynen; açıklama kısa tutulur, açılır. Tahminin neyi kapsamadığı burada (düzensiz gelir girmez). */
function Notlar({ t }: { t: Tahmin }) {
  return (
    <div className={s.notlarAlani}>
      {t.notes.length > 0 && (
        <ul className={s.notlar} data-notlar="">
          {t.notes.map((n) => (
            <li key={n}>{n}</li>
          ))}
        </ul>
      )}
      <p className={`${s.not} ikincil`}>
        Tahmine yalnız düzenli gelirlerin girer; düzensiz gelen paralar (serbest iş, tek seferlik ödemeler) hesaba katılmaz.
      </p>
      <details className={s.ayrinti}>
        <summary>Nasıl hesaplandı?</summary>
        <p data-aciklama="">{t.explanation}</p>
      </details>
    </div>
  );
}
