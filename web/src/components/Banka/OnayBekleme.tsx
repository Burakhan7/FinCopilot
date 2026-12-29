"use client";
import { useQuery } from "@tanstack/react-query";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useRef, useState } from "react";
import { type BekleyenBaglanti, type ConsentDto, bankaHataEylemi, iptalMetni, yenilemeAdresi } from "@/lib/banka";
import { bankaIste, bankaSayfasinaGit, oku } from "@/lib/bankaIstemcisi";
import { Dugme, DugmeBag } from "../Dugme";
import { GirisCercevesi, GirisMesaji } from "../Giris/GirisCercevesi";
import g from "../Giris/Giris.module.css";
import { Ikon } from "../Ikon";
import s from "./Banka.module.css";
import { useBaslat } from "./useBaslat";

export const SORGU_ARALIGI_MS = 3_000;
export const BEKLEME_SINIRI_MS = 5 * 60_000;

type Hal =
  | { tur: "bekliyor" }
  | { tur: "zaman" }
  | { tur: "kapandi"; consent: ConsentDto }
  | { tur: "akis-yok"; metin: string };

/** Bağlantı kapandı (I/S): neden + 08'de kimlik düzeltme. Dönüş ekranıyla ortak. */
export function KapananBaglanti({ consent }: { consent: ConsentDto }) {
  return (
    <GirisCercevesi baslik="Bağlantı tamamlanmadı" alt={iptalMetni(consent)} geri={{ href: "/banka", metin: "Bankalar" }}>
      {consent.rizaIptDtyKod === "08" && (
        <GirisMesaji tur="bilgi">
          Bankaya kayıtlı numaranla aynı olduğundan emin ol. Yanlış girdiysen düzeltip yeniden bağlayabilirsin.
        </GirisMesaji>
      )}
      <div className={g.eylem}>
        {consent.rizaIptDtyKod === "08" ? (
          <DugmeBag href="/banka/kimlik-duzelt" genis>
            Kimlik numaramı düzelt
          </DugmeBag>
        ) : (
          <DugmeBag href="/banka" genis>
            Yeniden başlat
          </DugmeBag>
        )}
      </div>
    </GirisCercevesi>
  );
}

/** Bekleyen bağlantı yok ya da süresi doldu. */
export function AkisYok({ metin }: { metin: string }) {
  return (
    <GirisCercevesi baslik="Bağlantı isteği bulunamadı" alt={metin} geri={{ href: "/banka", metin: "Bankalar" }}>
      <div className={g.eylem}>
        <DugmeBag href="/banka" genis>
          Yeniden başlat
        </DugmeBag>
      </div>
    </GirisCercevesi>
  );
}

const AKIS_YOK_METNI = "Bağlantı isteğinin süresi dolmuş ya da başka bir tarayıcıda başlatılmış.";

/**
 * Banka uygulamasında onay (ayrık GKD): GET /api/banka/durum 3 sn'de bir. Sekme gizliyken sorgu yok, görünür olunca
 * hemen; 5 dk sonra durur ("Tekrar dene"). Sorgular etkileşim sayılmaz (kilidi uzatmaz); kilitlenirse PIN'den sonra
 * bu ekrana dönülür. Geri sayım yok (S7).
 */
export function OnayBekleme({ bekleyen }: { bekleyen: BekleyenBaglanti | null }) {
  const router = useRouter();
  const bankalar = useQuery({ queryKey: ["banks"], queryFn: () => oku("/banks") });
  const banka = bankalar.data?.find((b) => b.hhsKod === bekleyen?.hhsKod)?.name ?? "Banka";
  const [hal, setHal] = useState<Hal>({ tur: "bekliyor" });
  const [tur, setTur] = useState(0);
  const [uyari, setUyari] = useState<string | null>(null);
  const { baslat, hata, ucusta } = useBaslat();
  const ilerledi = useRef(false);

  const hhsKod = bekleyen?.hhsKod;
  const yontem = bekleyen?.yontem;
  const yenile = bekleyen?.yenile === true;
  /** Yenilemede geri ve vazgeç Hesap'ta bankanın ayrıntısına (eski izin sürer). */
  const geri = yenile && hhsKod ? { href: yenilemeAdresi(hhsKod, "iptal"), metin: "Hesap" } : { href: "/banka", metin: "Bankalar" };

  useEffect(() => {
    if (!hhsKod || yontem !== "A") return;
    const baslangic = performance.now();
    let zaman: ReturnType<typeof setTimeout> | null = null;
    let soruluyor = false;
    let bitti = false;

    const planla = (ms: number) => {
      if (zaman) clearTimeout(zaman);
      zaman = bitti || document.hidden ? null : setTimeout(() => void sor(), ms);
    };
    const sor = async () => {
      if (bitti || soruluyor || document.hidden) return;
      if (performance.now() - baslangic > BEKLEME_SINIRI_MS) {
        bitti = true;
        setHal({ tur: "zaman" });
        return;
      }
      soruluyor = true;
      const r = await bankaIste<ConsentDto>("durum", undefined, true);
      soruluyor = false;
      if (bitti) return;
      if (r.tamam) {
        setUyari(null);
        const c = r.veri;
        if (c.rizaDrm === "K") {
          bitti = true;
          if (!ilerledi.current) {
            ilerledi.current = true;
            router.replace(yenile ? yenilemeAdresi(hhsKod, "tamam") : `/banka/esitleme/${encodeURIComponent(hhsKod)}`);
          }
          return;
        }
        if (c.rizaDrm === "I" || c.rizaDrm === "S") {
          bitti = true;
          if (yenile && !ilerledi.current) {
            // Yenileme bankada kapandı (vazgeçildi, süre aşımı): eski izin sürer, sonuç Hesap'ta.
            ilerledi.current = true;
            router.replace(yenilemeAdresi(hhsKod, "iptal"));
          } else setHal({ tur: "kapandi", consent: c });
          return;
        }
      } else {
        const e = bankaHataEylemi(r.hata);
        if (e.tur === "oturum") {
          bitti = true;
          return;
        }
        if (e.tur === "yeniden") {
          bitti = true;
          setHal({ tur: "akis-yok", metin: e.metin });
          return;
        }
        // Ağ, sunucu ya da banka geçici hatası: sorgu sürer.
        setUyari("metin" in e && e.metin ? e.metin : null);
      }
      planla(SORGU_ARALIGI_MS);
    };
    const gorunurluk = () => {
      if (document.hidden) {
        if (zaman) clearTimeout(zaman);
        zaman = null;
      } else void sor().then(() => undefined);
    };
    document.addEventListener("visibilitychange", gorunurluk);
    void sor();
    return () => {
      bitti = true;
      if (zaman) clearTimeout(zaman);
      document.removeEventListener("visibilitychange", gorunurluk);
    };
  }, [hhsKod, yontem, yenile, router, tur]);

  if (!bekleyen) return <AkisYok metin={AKIS_YOK_METNI} />;
  if (hal.tur === "kapandi") return <KapananBaglanti consent={hal.consent} />;
  if (hal.tur === "akis-yok") return <AkisYok metin={hal.metin} />;

  if (bekleyen.yontem === "Y")
    return (
      <GirisCercevesi baslik="Bankada onay" alt={`Onayı ${banka} sayfasında vereceksin.`} geri={geri}>
        <div className={g.eylem}>
          <Dugme genis onClick={() => bankaSayfasinaGit()}>
            Banka sayfasına git
          </Dugme>
          <div className={g.ortala}>
            <button type="button" className={g.bagDugme} onClick={() => void baslat(bekleyen.hhsKod, undefined, yenile)} disabled={ucusta !== null}>
              Baştan başla
            </button>
          </div>
        </div>
      </GirisCercevesi>
    );

  return (
    <GirisCercevesi
      baslik="Onay bekleniyor"
      alt={`${banka} uygulamasına bildirim gönderdik. Orada "Onayla"ya bas; bu ekran kendiliğinden ilerler.`}
      geri={geri}
    >
      <ol className={s.adimlar}>
        <li className={`${s.adim} ${s.tamam}`}>
          <span className={s.adimNo}>
            <Ikon ad="tamam" boyut={20} />
          </span>
          <div>
            <b>İzin isteği bankaya iletildi</b>
          </div>
        </li>
        <li className={`${s.adim} ${s.simdiki}`} aria-current="step">
          <span className={s.adimNo}>2</span>
          <div>
            <b>Banka uygulamasında onay</b>
            <span>{hal.tur === "zaman" ? "Onay henüz gelmedi." : "Onay bekleniyor"}</span>
          </div>
        </li>
        <li className={s.adim}>
          <span className={s.adimNo}>3</span>
          <div>
            <b>Hesaplar ve hareketler gelir</b>
            <span>Genelde bir dakikadan kısa</span>
          </div>
        </li>
      </ol>
      {hal.tur === "zaman" && (
        <GirisMesaji tur="bilgi">5 dakikadır onay gelmedi. Bankanın uygulamasında onayladıysan yeniden kontrol et.</GirisMesaji>
      )}
      {uyari && hal.tur === "bekliyor" && <GirisMesaji tur="bilgi">{uyari}</GirisMesaji>}
      {hata && "metin" in hata && <GirisMesaji tur="hata">{hata.metin}</GirisMesaji>}
      <div className={g.eylem}>
        {hal.tur === "zaman" && (
          <Dugme
            genis
            onClick={() => {
              setHal({ tur: "bekliyor" });
              setTur((t) => t + 1);
            }}
          >
            Tekrar dene
          </Dugme>
        )}
        <Dugme
          genis
          tur="cerceveli"
          onClick={() => void baslat(bekleyen.hhsKod, "Y", yenile)}
          yukleniyor={ucusta !== null}
        >
          Bildirim gelmedi, bağlantıyla aç
        </Dugme>
        <div className={g.ortala}>
          <Link href={geri.href} className={g.bag}>
            Vazgeç
          </Link>
        </div>
      </div>
    </GirisCercevesi>
  );
}
