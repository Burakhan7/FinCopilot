"use client";
import Link from "next/link";
import type { components } from "@/lib/api/sema";
import { tarih, tutar } from "@/lib/bicim";
import type { Hareket } from "@/lib/bugun";
import { oneCikanlar, riskMi, type Uyari, uyariIcerigi } from "@/lib/uyarilar";
import { uyariHedefi } from "@/lib/uyariHedefleri";
import { DugmeBag } from "../Dugme";
import { Etiket } from "../Etiket";
import { Ikon } from "../Ikon";
import { UyariKutusu } from "../UyariKutusu";
import s from "./Bugun.module.css";

type Genel = components["schemas"]["OverviewDto"];

/** Özet üçlü (/overview): TL nakit (diğer para birimleri ayrı, çevrilmez), kart borcu, KMH. */
export function OzetUclu({ genel }: { genel: Genel }) {
  const tl = genel.cash.find((c) => c.paraBirimi === "TRY");
  const diger = genel.cash.filter((c) => c.paraBirimi !== "TRY");
  return (
    <dl className={s.uclu}>
      <div>
        <dt>Nakit</dt>
        <dd className="num">{tl ? tutar(tl.total) : <span className="ikincil">TL hesap yok</span>}</dd>
        {diger.map((c) => (
          <dd key={c.paraBirimi} className={`${s.dovizSatir} num`}>
            {tutar(c.total, { paraBirimi: c.paraBirimi })}
          </dd>
        ))}
      </div>
      <div>
        <dt>Kart borcu</dt>
        <dd className="num">{tutar(genel.cardDebt)}</dd>
        {(genel.cardFutureInstallments ?? 0) > 0 && (
          <dd className={s.ucluNot}>
            <Link href="/takvim#taksitler" className="bag-yalin" data-gelecek-taksit="">
              Gelecek taksitler hariç
            </Link>
          </dd>
        )}
      </div>
      <div>
        <dt>KMH</dt>
        <dd className="num">{tutar(genel.kmhUsed)}</dd>
      </div>
    </dl>
  );
}

/** Son hareketler (/transactions?limit=6). Satırlar tıklanmaz (düzeltme ve ayrıntı W4). Kategorisiz gri, soru yok (D10). */
export function SonHareketler({ satirlar }: { satirlar: Hareket[] }) {
  if (!satirlar.length) return <p className="ikincil">Henüz hareket yok.</p>;
  return (
    <ul className={s.hareketler}>
      {satirlar.map((h) => (
        <li key={`${h.kind}:${h.id}`} className={s.hareket}>
          <span className={s.hareketSimge} aria-hidden="true">
            {h.title.slice(0, 1).toLocaleUpperCase("tr-TR")}
          </span>
          <span className={s.hareketAd}>
            <b>{h.title}</b>
            {(h.isProvisional || h.installment || h.isRefund) && (
              <span className={s.etiketler2}>
                {h.isProvisional && <Etiket>Bekliyor</Etiket>}
                {h.installment && <Etiket tur="mavi">{h.installment.label}</Etiket>}
                {h.isRefund && <Etiket tur="mavi">İade</Etiket>}
              </span>
            )}
          </span>
          <span className={[s.hareketKategori, !h.category && "ikincil"].filter(Boolean).join(" ")}>
            {h.category?.name ?? "Kategorisiz"}
          </span>
          <span className={`${s.hareketTarih} ikincil`}>{tarih(h.occurredAt, "gunAy")}</span>
          <span className={`${s.hareketTutar} num`}>
            {tutar(h.amount, { yon: h.direction, paraBirimi: h.currency })}
            <span className="gorunmez">{h.direction === "A" ? " gelen" : " giden"}</span>
          </span>
        </li>
      ))}
    </ul>
  );
}

/**
 * Bugün'ün uyarı bölümü: en yüksek şiddetli (eşitse en yeni) öne çıkar. Web'de altında en çok iki diğeri; mobilde
 * yalnız öne çıkan ve "Diğer uyarılar (n)" bağlantısı. Uyarı yoksa sakin bir metin.
 */
export function UyariOzeti({ uyarilar, mobil }: { uyarilar: Uyari[]; mobil: boolean }) {
  const { one, digerleri, digerSayisi } = oneCikanlar(uyarilar);
  if (!one) return <p className={s.sakin}>Şu an ilgilenmen gereken bir şey yok.</p>;
  const icerik = uyariIcerigi(one);
  const hedef = uyariHedefi(one);
  const risk = riskMi(one);
  return (
    <>
      <UyariKutusu
        onem={risk ? "risk" : "bilgi"}
        baslik={one.title}
        metin={icerik.bolumler[0]?.metin ?? undefined}
        eylem={
          <DugmeBag href={hedef.href} tur={risk ? "kirmizi" : "cerceveli"}>
            {hedef.etiket}
          </DugmeBag>
        }
      />
      {mobil
        ? digerSayisi > 0 && (
            <p className={s.digerBag}>
              <Link href="/uyarilar" className="bag-yalin">
                Diğer uyarılar ({digerSayisi})
              </Link>
            </p>
          )
        : digerleri.length > 0 && (
            <div className={s.diger}>
              <div className={s.bolumBaslik}>
                <h3 className={s.h3}>Diğer uyarılar</h3>
                <Link href="/uyarilar" className="bag-yalin">
                  Tümü
                </Link>
              </div>
              <ul className={s.digerListe}>
                {digerleri.map((u) => {
                  const i = uyariIcerigi(u);
                  const h = uyariHedefi(u);
                  const alt = i.bolumler[0]?.metin ?? (i.ayrintilar[0] ? `${i.ayrintilar[0].ad}: ${i.ayrintilar[0].deger}` : null);
                  return (
                    <li key={u.id} className={s.digerSatir}>
                      <span className={s.digerSimge} aria-hidden="true">
                        <Ikon ad={riskMi(u) ? "uyari" : "zil"} />
                      </span>
                      <span className={s.digerMetin}>
                        <b>{u.title}</b>
                        {alt && <small>{alt}</small>}
                      </span>
                      <Link href={h.href} aria-label={`${h.etiket}: ${u.title}`} className="bag-yalin">
                        Gör
                      </Link>
                    </li>
                  );
                })}
              </ul>
            </div>
          )}
    </>
  );
}
