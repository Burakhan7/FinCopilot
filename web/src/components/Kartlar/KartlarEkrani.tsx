"use client";
import Link from "next/link";
import { tutar } from "@/lib/bicim";
import { type Kart, type KartDongusu, bankaKartlari, kartlariAyir, yaklasiklar, yuzHali } from "@/lib/kartlar";
import { BaglantiKapisi } from "../BaglantiKapisi";
import { DugmeBag } from "../Dugme";
import { Etiket } from "../Etiket";
import { BosHal, HataHal, Iskelet } from "../Hal";
import { useBugun } from "../Hareketler/veri";
import { KartYuzu, durumMetni } from "./KartYuzu";
import { Oneri } from "./Oneri";
import { useDonguler, useKartlar } from "./veri";
import s from "./Kartlar.module.css";

/**
 * Kartlar (/kartlar): kredi kartı yüzleri ve ekstre özetleri /cards/cycles'tan (ekstresiz ve sanal kartlar dahil), banka
 * kartları /cards'tan, öneri /cards/recommend'den. Her uç kendi bölümünde yüklenir ve hata verir. 1024 px ve üstünde iki
 * sütun (solda kartlar + ekstreler, sağda öneri); altında kartlar → öneri → ekstreler.
 */
export function KartlarEkrani() {
  return (
    <div className={s.ekran}>
      <h1 className={`baslik1 ${s.sayfaBasligi}`}>Kartlar</h1>
      <BaglantiKapisi beklemeMetni="Kartların ve ekstrelerin eşitleme bitince görünür.">
        <KartlarIcerik />
      </BaglantiKapisi>
    </div>
  );
}

function KartlarIcerik() {
  const bugun = useBugun();
  const dongu = useDonguler();
  const kartlar = useKartlar();
  const { asil, sanal } = kartlariAyir(dongu.data ?? []);
  const banka = bankaKartlari(kartlar.data ?? []);
  const hicKartYok = dongu.isSuccess && kartlar.isSuccess && dongu.data.length === 0 && banka.length === 0;

  if (hicKartYok)
    return (
      <BosHal
        baslik="Bağlı kartın yok"
        metin="Bağlı bankalarında kredi kartı ya da banka kartı bulunamadı. Kartın başka bir bankadaysa o bankayı bağla."
        eylem={<DugmeBag href="/banka">Banka bağla</DugmeBag>}
      />
    );

  return (
      <div className={s.izgara}>
        <section className={s.alanKartlar} aria-label="Kredi kartları">
          {dongu.isPending || !bugun ? (
            <Iskelet satir={4} etiket="Kartlar yükleniyor" />
          ) : dongu.isError ? (
            <HataHal baslik="Kredi kartların alınamadı." metin={dongu.error.baslik} tekrar={() => void dongu.refetch()} />
          ) : asil.length === 0 ? (
            <p className={s.kartYok}>{sanal.length > 0 ? "Yalnız sanal kartın var." : "Kredi kartın yok."} Öneri ve ekstre için bağlı bir kredi kartı gerekir.</p>
          ) : (
            <div className={s.yuzler}>
              {asil.map((d, i) => (
                <KartYuzu key={d.cardId} d={d} sira={i} bugun={bugun} />
              ))}
            </div>
          )}
          {sanal.length > 0 && <Sanallar liste={sanal} />}
          <BankaKartlari sorgu={kartlar} liste={banka} />
        </section>

        <div className={s.alanOneri}>{bugun && dongu.isSuccess && asil.length > 0 ? <Oneri bugun={bugun} /> : null}</div>

        {bugun && dongu.isSuccess && asil.some((d) => d.hasStatement) && (
          <section className={s.alanEkstre} aria-labelledby="ekstreler-baslik">
            <h2 id="ekstreler-baslik" className="gorunmez">
              Ekstreler
            </h2>
            {asil
              .filter((d) => d.hasStatement)
              .map((d) => (
                <EkstreOzeti key={d.cardId} d={d} bugun={bugun} />
              ))}
          </section>
        )}
      </div>
  );
}

function EkstreOzeti({ d, bugun }: { d: KartDongusu; bugun: string }) {
  const y = yaklasiklar(d);
  const yaklasik = (alan: string) => y.some((x) => x.alan === alan) && <Etiket>yaklaşık</Etiket>;
  return (
    <article className={s.ozet} data-ozet={d.cardId}>
      <div className={s.ozetUst}>
        <h3 className="baslik2">{d.cardName} ekstresi</h3>
        <Link href={`/kartlar/${d.cardId}`} className={s.bag}>
          Ödeme seçenekleri
        </Link>
      </div>
      <p className={`ikincil ${s.ozetDurum}`}>
        {d.bankName}
        {d.sonNo && <> ••&nbsp;{d.sonNo}</>} · {durumMetni(yuzHali(d, bugun))}
      </p>
      <dl className={s.satirlar}>
        <div>
          <dt>Kalan borç {yaklasik("kalan")}</dt>
          <dd className="num" data-kalan="">
            {tutar(d.remainingDebt)}
          </dd>
        </div>
        {d.periodDebt !== d.remainingDebt && (
          <div>
            <dt>Ekstre borcu{d.periodDebt !== null && d.periodDebt < 0 && " (fazla ödeme)"}</dt>
            <dd className="num">{tutar(d.periodDebt)}</dd>
          </div>
        )}
        <div>
          <dt>Asgari ödeme {yaklasik("asgari")}</dt>
          <dd className="num" data-asgari="">
            {tutar(d.minPayment)}
          </dd>
        </div>
        {d.remainingDebt > 0 && d.remainingMinPayment !== d.minPayment && (
          <div>
            <dt>Kalan asgari</dt>
            <dd className="num">{tutar(d.remainingMinPayment)}</dd>
          </div>
        )}
        <div>
          <dt>Yeni dönem harcaması (bekleyenler dahil)</dt>
          <dd className="num" data-yeni-donem="">
            {tutar(d.openPeriodKnown)}
          </dd>
        </div>
      </dl>
      {y.length > 0 && (
        <ul className={s.yaklasikNotlar} aria-label="Yaklaşık değerler">
          {y.map((x) => (
            <li key={x.alan}>{x.metin}</li>
          ))}
        </ul>
      )}
    </article>
  );
}

function Sanallar({ liste }: { liste: KartDongusu[] }) {
  return (
    <div className={s.kucukListe} data-sanallar="">
      <h2 className={s.altBaslik}>Sanal kartlar</h2>
      <p className="ikincil">Asıl kartınla limiti ve borcu paylaşabilir; tutarlar asıl kartta görünür.</p>
      <ul>
        {liste.map((d) => (
          <li key={d.cardId}>
            <span>
              {d.cardName} <span className="ikincil">{d.bankName}</span>
            </span>
            <span className="num">{d.sonNo && <>••&nbsp;{d.sonNo}</>}</span>
            <Etiket>Sanal</Etiket>
          </li>
        ))}
      </ul>
    </div>
  );
}

function BankaKartlari({ sorgu, liste }: { sorgu: ReturnType<typeof useKartlar>; liste: Kart[] }) {
  if (sorgu.isPending) return null;
  if (sorgu.isError)
    return (
      <div className={s.kucukListe}>
        <HataHal baslik="Banka kartların alınamadı." metin={sorgu.error?.baslik} tekrar={() => void sorgu.refetch()} />
      </div>
    );
  if (liste.length === 0) return null;
  return (
    <div className={s.kucukListe} data-banka-kartlari="">
      <h2 className={s.altBaslik}>Banka kartları</h2>
      <ul>
        {liste.map((k) => (
          <li key={k.id}>
            <span>
              {k.name ?? "Banka kartı"} <span className="ikincil">{k.bankName}</span>
            </span>
            <span className="num">{k.sonNo && <>••&nbsp;{k.sonNo}</>}</span>
            {k.kartTipi === "P" ? <Etiket>Ön ödemeli</Etiket> : <span />}
          </li>
        ))}
      </ul>
    </div>
  );
}
