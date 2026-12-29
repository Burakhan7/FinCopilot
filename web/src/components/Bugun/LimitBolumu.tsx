"use client";
import Link from "next/link";
import { tutar, tutarParcalari } from "@/lib/bicim";
import { type GunlukLimit, gunCumlesi, kadarIfadesi, limitHali } from "@/lib/bugun";
import { bugundenAcildi } from "./limitGecisi";
import s from "./Bugun.module.css";

/**
 * Büyük sayı ve altındaki cümle (/safe-to-spend). remainingToday 0'ın altına inmediği için hâller ayrı (lib/bugun.ts
 * limitHali); hiçbir fark istemcide hesaplanmaz. Kırmızı yalnız ödemeler nakdi aştığında.
 */
export function LimitBolumu({ limit }: { limit: GunlukLimit }) {
  const hali = limitHali(limit);
  const nasil = (
    <Link href="/gunluk-limit" scroll={false} onClick={bugundenAcildi} className={s.nasil}>
      Nasıl hesaplandı?
    </Link>
  );

  let buyuk: React.ReactNode;
  let cumle: string;
  switch (hali) {
    case "acik":
      buyuk = <BuyukSayi metin={tutar(limit.deficit)} ek="bütçe açığı" risk />;
      cumle = `${kadarIfadesi(limit)} ayrılan ödemeler gün başı nakdini aşıyor.`;
      break;
    case "tampon":
      buyuk = <BuyukMetin metin="Bugün için harcama payı kalmadı" />;
      cumle = `Ödemelerin karşılanıyor, ama güvenlik payından ${tutar(limit.deficit)} eksik kalıyor.`;
      break;
    case "asildi":
      buyuk = <BuyukMetin metin="Bugünkü limitini aştın" />;
      cumle = `Bugün ${tutar(limit.spentToday)} harcadın · günlük limitin ${tutar(limit.dailyLimit)}.`;
      break;
    case "sifir":
      buyuk = <BuyukMetin metin="Bugün için harcama payı kalmadı" />;
      cumle = `Günlük limitin ${tutar(limit.dailyLimit)}.`;
      break;
    case "harcamaYok":
      buyuk = <BuyukSayi metin={tutar(limit.remainingToday)} ek="bugün kaldı" />;
      cumle = `Bugün henüz harcama yok; günlük limitin ${tutar(limit.dailyLimit)}.`;
      break;
    default:
      buyuk = <BuyukSayi metin={tutar(limit.remainingToday)} ek="bugün kaldı" />;
      cumle = `Günlük limitin ${tutar(limit.dailyLimit)}, bugün ${tutar(limit.spentToday)} harcadın.`;
  }

  return (
    <div className={s.limit} data-hal={hali}>
      {buyuk}
      <p className={s.cumle}>
        {cumle} {gunCumlesi(limit)} {nasil}
      </p>
    </div>
  );
}

function BuyukSayi({ metin, ek, risk }: { metin: string; ek: string; risk?: boolean }) {
  // "1.500" öne çıkar, kuruş ve ₺ yarı boyda (gizlenmez). Yazı boyutu genişliğe göre: kuruş kısmı yarım karakter sayılır.
  const [tam, kurus] = tutarParcalari(metin);
  return (
    <p className={s.buyukSatir}>
      <span
        className={[s.buyuk, risk && "risk"].filter(Boolean).join(" ")}
        style={{ "--n": tam.length + kurus.length * 0.5 } as React.CSSProperties}
      >
        {tam}
        <span className={s.kurus}>{kurus}</span>
      </span>
      <span className={s.buyukEk}>{ek}</span>
    </p>
  );
}

function BuyukMetin({ metin }: { metin: string }) {
  return <p className={s.buyukMetin}>{metin}</p>;
}
