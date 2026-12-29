"use client";
import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { tarih, tutar } from "@/lib/bicim";
import { apiHatasiMi } from "@/lib/hata";
import type { Hareket, HareketTuru } from "@/lib/hareketler";
import { kategoriNedeni } from "@/lib/kategoriNedeni";
import { Dugme } from "../Dugme";
import { Etiket } from "../Etiket";
import { HataHal, Iskelet } from "../Hal";
import { Pencere } from "../Pencere";
import { useSonDuzeltme } from "./Baglam";
import { icerdenAcildi, icerdenMi, kapandi } from "./gecis";
import { useHareket, useKaynakAdi } from "./veri";
import s from "./Hareketler.module.css";

/** Pencereyi kapat: içeriden açıldıysa geri (geçmişte iz kalmaz), değilse üstteki adrese geç. */
export function useKapat(yol: string, ust: string) {
  const router = useRouter();
  return () => {
    if (icerdenMi(yol)) {
      kapandi(yol);
      router.back();
    } else router.replace(ust, { scroll: false });
  };
}

/** Hareket ayrıntısı (/hareketler/{kind}/{id}): listenin üstünde; geri tuşu kapatır, liste yerinde kalır. */
export function HareketPenceresi({ kind, id }: { kind: HareketTuru; id: string }) {
  const p = useSearchParams().toString();
  const ek = p ? `?${p}` : "";
  const yol = `/hareketler/${kind}/${id}`;
  const kapat = useKapat(yol, `/hareketler${ek}`);
  const h = useHareket(kind, id);
  const { son } = useSonDuzeltme();
  const yok = apiHatasiMi(h.error) && h.error.durum === 404;

  return (
    <Pencere
      acik
      kapat={kapat}
      baslik={h.data?.title ?? (yok ? "Hareket bulunamadı" : "Hareket")}
      eylemler={
        <Dugme genis tur="cerceveli" onClick={kapat}>
          Kapat
        </Dugme>
      }
    >
      {h.data ? (
        <Ayrinti h={h.data} kategoriYolu={`${yol}/kategori${ek}`} ek={ek} kaydedildi={son && son.kind === kind && son.id === id ? son.updated : null} />
      ) : h.isPending ? (
        <Iskelet satir={6} etiket="Hareket yükleniyor" />
      ) : yok ? (
        <p className="ikincil">Bu hareket artık yok ya da listede gösterilmiyor.</p>
      ) : (
        <HataHal baslik="Hareket alınamadı." metin={h.error?.baslik} tekrar={() => void h.refetch()} />
      )}
    </Pencere>
  );
}

function Ayrinti({ h, kategoriYolu, ek, kaydedildi }: { h: Hareket; kategoriYolu: string; ek: string; kaydedildi: number | null }) {
  const { ad } = useKaynakAdi();
  const buyuk = tutar(h.amount, { yon: h.direction, paraBirimi: h.currency });
  const iadeYolu = h.refundOf ? `/hareketler/${h.refundOf.kind}/${h.refundOf.id}${ek}` : null;
  return (
    <div className={s.ayrinti}>
      <p className="ikincil">
        {tarih(h.occurredAt, "tarihSaat")}, {ad(h)}
      </p>
      <p className={`${s.ayrintiTutar} buyuk-tutar`} style={{ "--n": buyuk.length } as React.CSSProperties}>
        {buyuk}
        <span className="gorunmez">{h.direction === "A" ? " gelen" : " giden"}</span>
      </p>
      {(h.isProvisional || h.installment || h.isRefund || h.isTransfer) && (
        <div className={s.ayrintiNotlar}>
          {h.installment && (
            <p>
              <Etiket tur="mavi">{h.installment.label}</Etiket> {h.installment.count} taksitli alışverişin {h.installment.no}. taksidi
              {h.installment.total !== null && <>, toplam {tutar(h.installment.total, { paraBirimi: h.currency })}</>}.
            </p>
          )}
          {h.isProvisional && (
            <p>
              <Etiket>Bekliyor</Etiket> Banka henüz kesinleştirmedi (provizyon); kesinleşince tutar değişebilir.
            </p>
          )}
          {h.isRefund && (
            <p>
              <Etiket tur="mavi">İade</Etiket>{" "}
              {iadeYolu ? (
                <Link href={iadeYolu} scroll={false} onClick={() => icerdenAcildi(iadeYolu)}>
                  İade edilen alışverişi gör
                </Link>
              ) : (
                "İade edilen alışveriş bulunamadı; harcamadan düşülmedi."
              )}
            </p>
          )}
          {h.isTransfer && <p>Transfer: harcamana ve gelirine sayılmaz.</p>}
        </div>
      )}
      {kaydedildi !== null && (
        <p className={s.kaydedildi} role="status">
          Kaydedildi{kaydedildi > 0 ? `, ${kaydedildi} hareket daha güncellendi` : ""}.
        </p>
      )}
      <dl className={s.alanlar}>
        <div>
          <dt>Kategori</dt>
          <dd>
            <span className={!h.category ? "ikincil" : undefined}>{h.category?.name ?? "Kategorisiz"}</span>{" "}
            <Link href={kategoriYolu} scroll={false} className="bag-yalin" onClick={() => icerdenAcildi(kategoriYolu)}>
              Değiştir<span className="gorunmez"> (kategori)</span>
            </Link>
          </dd>
        </div>
        <div>
          <dt>Neden bu kategori</dt>
          <dd>
            {kategoriNedeni(h)} {h.lowConfidence && h.category && <Etiket>Tahmini</Etiket>}
          </dd>
        </div>
        {h.description && (
          <div>
            <dt>Banka metni</dt>
            <dd className={s.bankaMetni}>{h.description}</dd>
          </div>
        )}
        {h.spendingAmount !== null && (
          <div>
            <dt>Harcamaya giren</dt>
            <dd className="num">
              {tutar(h.spendingAmount, { paraBirimi: h.currency })}
              {h.installment ? " (bu dönemin taksidi)" : h.spendingAmount < 0 ? " (harcamadan düşüldü)" : ""}
            </dd>
          </div>
        )}
      </dl>
    </div>
  );
}
