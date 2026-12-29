"use client";
import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { GOSTERMELIK } from "@/lib/gostermelik";
import { hhsKodMu, telefonBicimi } from "@/lib/hesap";
import { CikisOnayi } from "../Giris/BaskaHesap";
import { TemaSecici } from "../TemaSecici";
import { Yakinda } from "../Yakinda";
import { BankalarBolumu } from "./Bankalar";
import { KurallarBolumu } from "./Kurallar";
import s from "./Hesap.module.css";
import { useBen } from "./veri";

/**
 * Hesap (/hesap). Mock "ben" (web): profil satırı, iki sütun (solda bağlı bankalar, sağda kategori kuralları + hesap),
 * 760 px altında alt alta. Adreste `?banka=` bankanın ayrıntısını açar (uyarıdan ve yenileme dönüşünden de böyle gelinir).
 */
export function HesapEkrani() {
  const params = useSearchParams();
  const router = useRouter();
  const banka = params.get("banka");
  const ac = (k: string | null) => router.replace(k ? `/hesap?banka=${encodeURIComponent(k)}` : "/hesap", { scroll: false });
  return (
    <div className={s.ekran}>
      <h1 className={`baslik1 ${s.sayfaBasligi}`}>Hesap</h1>
      <Profil />
      <div className={s.izgara}>
        <div className={s.sol}>
          <BankalarBolumu banka={hhsKodMu(banka) ? banka : null} yenileme={params.get("yenileme")} ac={ac} />
        </div>
        <div className={s.sag}>
          <KurallarBolumu />
          <HesapAyarlari />
        </div>
      </div>
    </div>
  );
}

function Profil() {
  const me = useBen();
  if (!me.data) return <div className={s.profil} style={{ minHeight: 56 }} aria-hidden="true" />;
  const ad = me.data.fullName?.trim() || "Adın kayıtlı değil";
  return (
    <div className={s.profil} data-profil="">
      <span className={s.avatar} aria-hidden="true">
        {ad.slice(0, 1).toLocaleUpperCase("tr-TR")}
      </span>
      <span className={s.profilAd}>{ad}</span>
      <span className={s.profilAlt}>{telefonBicimi(me.data.phone)}</span>
    </div>
  );
}

/**
 * Salt okunur profil, PIN değiştirme (mevcut SMS ile sıfırlama akışı; oturum açıkken de çalışır, sonunda bütün
 * oturumlar kapanır), göstermelik bildirim ayarları (kaydeden uç yok), görünüm ve oturum (S13).
 */
function HesapAyarlari() {
  const me = useBen();
  return (
    <section className={s.bolum} aria-labelledby="hesap-baslik" data-hesap-ayarlari="">
      <h2 id="hesap-baslik" className="baslik2">
        Hesap ayarları
      </h2>
      <dl className={s.ayarlar}>
        <div>
          <dt>Ad</dt>
          <dd>{me.data?.fullName ?? "—"}</dd>
        </div>
        <div>
          <dt>Telefon</dt>
          <dd>{me.data ? telefonBicimi(me.data.phone) : "—"}</dd>
        </div>
        <div>
          <dt>T.C. kimlik no</dt>
          <dd data-tckn="">{me.data ? (me.data.tcknMasked ?? "Kayıtlı değil") : "—"}</dd>
        </div>
        <div>
          <dt>PIN</dt>
          <dd>
            <Link href="/pin-sifirla" className="bag-yalin">
              SMS kodu ile değiştir
            </Link>
          </dd>
        </div>
      </dl>
      <p className={s.not}>PIN&apos;ini değiştirdiğinde bütün cihazlardaki oturumların kapanır; yeni PIN&apos;inle yeniden girersin.</p>

      <h3 className={s.kucukBaslik}>Bildirimler</h3>
      <Yakinda aciklama="Bu ayarlar henüz değiştirilemiyor.">
        <div className={s.anahtarlar}>
          {GOSTERMELIK.bildirimAyarlari.map((b) => (
            <div key={b.ad} className={s.anahtar}>
              <b>{b.ad}</b>
              <span>{b.aciklama}</span>
              <i />
            </div>
          ))}
        </div>
      </Yakinda>

      <h3 className={s.kucukBaslik}>Görünüm</h3>
      <TemaSecici />

      <h3 className={s.kucukBaslik}>Oturum</h3>
      <div className={s.oturum}>
        <CikisOnayi
          dugme="Çıkış yap"
          baslik="Çıkış yapılsın mı?"
          metin="Bu tarayıcıdaki oturumun kapanır. Tekrar girmek için telefon numaran, SMS kodu ve PIN'in gerekir."
        />
      </div>
    </section>
  );
}
