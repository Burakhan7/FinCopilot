import Link from "next/link";
import type { CSSProperties } from "react";
import { tarih, tutar } from "@/lib/bicim";
import { type KartDongusu, type YuzHali, doluluk, gunMetni, kirmiziMi, kismenOdendi, yuzHali, yuzRengi } from "@/lib/kartlar";
import s from "./Kartlar.module.css";

/** Son ödeme durumu metni (kart yüzü ve ekstre özeti ortak). */
export function durumMetni(h: YuzHali): string {
  switch (h.tur) {
    case "ekstreYok":
      return h.ilkKesim ? `Henüz ekstre yok · ilk kesim ${tarih(h.ilkKesim, "gunAy")}` : "Henüz ekstre yok";
    case "gecikme":
      return `Son ödeme ${tarih(h.dueDate, "gunAy")} geçti · asgari ödenmedi`;
    case "faizIsliyor":
      return `Son ödeme ${tarih(h.dueDate, "gunAy")} geçti · kalan borca faiz işliyor`;
    case "yakin":
    case "uzak":
      return `Son ödeme ${tarih(h.dueDate, "gunAy")}, ${gunMetni(h.gun)}`;
    case "odendi":
      return h.fazla ? "Ödendi · fazla ödeme var" : h.sonraki ? `Ödendi · sıradaki son ödeme ${tarih(h.sonraki, "gunAy")}` : "Ödendi";
  }
}

/**
 * Kredi kartı yüzü: sırayla mavi / lacivert (banka rengi, logo yok). Kullanılabilir limit /cards/cycles'tan (öneriyle aynı
 * kaynak); çubuk yalnız görsel. Kırmızı yalnız gecikmede ve borç varken son ödemeye ≤ 3 gün kala.
 */
export function KartYuzu({ d, sira, bugun }: { d: KartDongusu; sira: number; bugun: string }) {
  const h = yuzHali(d, bugun);
  const dolu = doluluk(d);
  return (
    <Link href={`/kartlar/${d.cardId}`} className={s.yuz} data-renk={yuzRengi(sira)} data-kart={d.cardId} data-hal={h.tur}>
      <span className={s.yuzUst}>
        <span className={s.yuzAd}>
          {d.bankName} · {d.cardName}
        </span>
        {d.sonNo && <span className="num">••••&nbsp;{d.sonNo}</span>}
      </span>
      <span className={s.yuzEtiket}>Kullanılabilir limit</span>
      {d.availableLimit !== null ? (
        <span className={`${s.yuzLimit} buyuk-tutar`} style={{ "--n": tutar(d.availableLimit).length } as CSSProperties} data-limit="">
          {tutar(d.availableLimit)}
          {d.limitSource === "calculated" && <span className={s.yuzYaklasik}>yaklaşık</span>}
        </span>
      ) : (
        <span className={s.yuzBilinmiyor}>Limit bilinmiyor</span>
      )}
      {dolu !== null && (
        <span className={s.cubuk} aria-hidden="true">
          <i style={{ width: `${dolu * 100}%` }} />
        </span>
      )}
      <span className={s.yuzAlt}>
        {d.creditLimit !== null && <span className="num">Limit {tutar(d.creditLimit, { kurussuz: true })}</span>}
        {d.nextStatementDate && <span>Kesim {tarih(d.nextStatementDate, "gunAy")}</span>}
      </span>
      {d.remainingDebt > 0 && (
        <span className={`${s.yuzBorc} num`} data-borc="">
          Kalan borç {tutar(d.remainingDebt)}
          {kismenOdendi(d) && <> · ekstre {tutar(d.periodDebt)}</>}
        </span>
      )}
      <span className={[s.yuzDurum, kirmiziMi(h) && s.yuzDurumRisk].filter(Boolean).join(" ")} data-durum={kirmiziMi(h) ? "risk" : "notr"}>
        {durumMetni(h)}
      </span>
    </Link>
  );
}
