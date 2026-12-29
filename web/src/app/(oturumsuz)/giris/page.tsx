import type { Metadata } from "next";
import Link from "next/link";
import { DugmeBag } from "@/components/Dugme";
import { GirisCercevesi, GirisMesaji } from "@/components/Giris/GirisCercevesi";
import s from "@/components/Giris/Giris.module.css";
import { Ikon } from "@/components/Ikon";
import { cookies } from "next/headers";
import { ayarlar } from "@/bff/ayarlar";
import { bankaHali } from "@/bff/banka";
import { donuslu } from "@/lib/donus";
import { NEDEN_METNI } from "@/lib/kimlikIstemcisi";
import { type Sorgu, sorguDegeri } from "@/lib/sorgu";

export const metadata: Metadata = { title: "Hoş geldin" };

/** Karşılama: kayıt ve giriş aynı yoldan (telefon → SMS → numara kayıtlıysa PIN, değilse ad + PIN). */
export default async function Karsilama({ searchParams }: { searchParams: Sorgu }) {
  const donus = await sorguDegeri(searchParams, "donus");
  const neden = await sorguDegeri(searchParams, "neden");
  const ileri = donuslu("/giris/telefon", donus);
  const banka = bankaHali(await cookies(), ayarlar()).donusVar;
  return (
    <GirisCercevesi
      baslik="Bütün bankaların tek ekranda."
      alt="Kart son ödemelerini, abonelikleri ve önümüzdeki 30 günü senin için hesaplar."
      buyukBaslik
      cizgi
    >
      {neden && NEDEN_METNI[neden] && <GirisMesaji tur="bilgi">{NEDEN_METNI[neden]}</GirisMesaji>}
      {banka && <GirisMesaji tur="bilgi">Oturumun kapanmış. Banka onayını tamamlamak için giriş yap; sonra kaldığın yerden sürer.</GirisMesaji>}
      <ol className={s.adimlar}>
        <li className={s.adim}>
          <span className={s.adimNo}>1</span>
          <div>
            <b>Telefonunla kayıt ol</b>
            <span>SMS kodu ve 6 haneli PIN</span>
          </div>
        </li>
        <li className={s.adim}>
          <span className={s.adimNo}>2</span>
          <div>
            <b>Bankanda onay ver</b>
            <span>Açık bankacılıkla, bankanın kendi ekranında</span>
          </div>
        </li>
        <li className={s.adim}>
          <span className={s.adimNo}>3</span>
          <div>
            <b>Son 12 ayın hareketleri gelsin</b>
            <span>Genelde bir dakikadan kısa sürer</span>
          </div>
        </li>
      </ol>
      <p className={s.guvence}>
        <Ikon ad="kilit" />
        <span>
          <b>Yalnızca okuruz.</b> FinCopilot para gönderemez, ödeme yapamaz, banka şifreni görmez.
        </span>
      </p>
      <div className={s.eylem}>
        <DugmeBag href={ileri} genis>
          Başla
        </DugmeBag>
        <div className={s.ortala}>
          <Link href={ileri} className={s.bag}>
            Hesabım var, giriş yap
          </Link>
        </div>
      </div>
    </GirisCercevesi>
  );
}
