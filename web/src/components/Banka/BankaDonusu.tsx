"use client";
import { useRouter } from "next/navigation";
import { useCallback, useEffect, useRef, useState } from "react";
import { type BekleyenBaglanti, type ConsentDto, bankaHataEylemi, yenilemeAdresi } from "@/lib/banka";
import { bankaIste, bankaSayfasinaGit } from "@/lib/bankaIstemcisi";
import { Dugme, DugmeBag } from "../Dugme";
import { GirisCercevesi, GirisMesaji } from "../Giris/GirisCercevesi";
import g from "../Giris/Giris.module.css";
import { Iskelet } from "../Hal";
import { AkisYok, KapananBaglanti } from "./OnayBekleme";
import { useBaslat } from "./useBaslat";

type Hal =
  | { tur: "gonderiliyor" }
  | { tur: "tekrar"; metin: string }
  | { tur: "yeniden"; metin: string }
  | { tur: "kapandi"; consent: ConsentDto }
  | { tur: "beklemede"; consent: ConsentDto }
  /** D23: yenilemede onay verildi ama yeni izin tamamlanamadı; banka onayla eski izni kapattığı için bağlantı koptu. */
  | { tur: "koptu" };

/**
 * Bankadan dönüş: kodlar şifreli çerezde; istemci POST /api/banka/donus'u bir kez gönderir (BFF de aynı dönüşü iki
 * sekmeden bir kez iletir). Bağlandıysa eşitleme ekranına.
 */
export function BankaDonusu({
  bekleyen,
  donusVar,
}: {
  bekleyen: BekleyenBaglanti | null;
  donusVar: boolean;
}) {
  const router = useRouter();
  const [hal, setHal] = useState<Hal>({ tur: "gonderiliyor" });
  const gitti = useRef(false);
  const yenile = bekleyen?.yenile === true;
  const { baslat, ucusta } = useBaslat();

  const gonder = useCallback(async () => {
    setHal({ tur: "gonderiliyor" });
    const r = await bankaIste<ConsentDto>("donus", {});
    if (r.tamam) {
      const c = r.veri;
      // D23 yenileme: sonuç Hesap'ta bankanın ayrıntısında (vazgeçildiyse eski izin sürer ya da bağlantı koptu).
      if (yenile && (c.rizaDrm === "K" || c.rizaDrm === "I" || c.rizaDrm === "S"))
        router.replace(yenilemeAdresi(c.hhsKod, c.rizaDrm === "K" ? "tamam" : "iptal"));
      else if (c.rizaDrm === "K") router.replace(`/banka/esitleme/${encodeURIComponent(c.hhsKod)}`);
      else if (c.rizaDrm === "I" || c.rizaDrm === "S") setHal({ tur: "kapandi", consent: c });
      else setHal({ tur: "beklemede", consent: c });
      return;
    }
    if (r.hata.kod === "bank_error") {
      // BFF durumu okudu: bağlantı hâlâ bekliyor (ya da durum okunamadı), dönüş çerezi duruyor; aynı dönüş yeniden denenebilir.
      const kod = r.hata.bankaKodu ? ` (kod ${r.hata.bankaKodu})` : "";
      setHal(
        yenile
          ? { tur: "koptu" }
          : { tur: "tekrar", metin: `Banka onayı şu an tamamlayamadı${kod}. Biraz sonra tekrar dene; olmazsa baştan başla.` },
      );
      return;
    }
    const e = bankaHataEylemi(r.hata);
    if (e.tur === "oturum") return;
    if (e.tur === "tekrar") setHal({ tur: "tekrar", metin: e.metin });
    else setHal({ tur: "yeniden", metin: "metin" in e && e.metin ? e.metin : r.hata.baslik });
  }, [router, yenile]);

  useEffect(() => {
    // Geliştirmede React efekti iki kez çalıştırır; istek bir kez.
    if (!bekleyen || gitti.current) return;
    gitti.current = true;
    void gonder();
  }, [bekleyen, gonder]);

  if (!bekleyen)
    return (
      <AkisYok
        metin={
          donusVar
            ? "Bankadan döndün ama bağlantı isteği bu tarayıcıda bulunamadı (süresi dolmuş olabilir)."
            : "Bağlantı isteğinin süresi dolmuş ya da başka bir tarayıcıda başlatılmış."
        }
      />
    );
  if (hal.tur === "kapandi") return <KapananBaglanti consent={hal.consent} />;
  if (hal.tur === "yeniden") return <AkisYok metin={hal.metin} />;
  if (hal.tur === "koptu")
    return (
      <GirisCercevesi
        baslik="Bağlantı koptu"
        alt="Banka onayınla eski izni kapattı ama yeni izin tamamlanamadı. Bu bankadan yeni hareket gelmez; kaydedilmiş geçmişin silinmedi, yeniden bağlayınca geri gelir."
        geri={{ href: yenilemeAdresi(bekleyen.hhsKod), metin: "Hesap" }}
      >
        <div className={g.eylem}>
          <Dugme genis onClick={() => void baslat(bekleyen.hhsKod, undefined, true)} yukleniyor={ucusta !== null}>
            Yeniden bağla
          </Dugme>
          <div className={g.ortala}>
            <button type="button" className={g.bagDugme} onClick={() => void gonder()} disabled={ucusta !== null}>
              Tekrar dene
            </button>
          </div>
        </div>
      </GirisCercevesi>
    );
  if (hal.tur === "beklemede")
    return (
      <GirisCercevesi baslik="Bankadan onay gelmedi" alt="Bankadan dönüş bilgisi bize ulaşmadı. Bankanın sayfasına dönüp onayı tamamlayabilir ya da baştan başlayabilirsin." geri={{ href: "/banka", metin: "Bankalar" }}>
        <div className={g.eylem}>
          {bekleyen.yontem === "Y" ? (
            <Dugme genis onClick={() => bankaSayfasinaGit()}>
              Banka sayfasına dön
            </Dugme>
          ) : (
            <DugmeBag href="/banka/onay" genis>
              Onayı bekle
            </DugmeBag>
          )}
          <div className={g.ortala}>
            <DugmeBag href="/banka" tur="cerceveli">
              Baştan başla
            </DugmeBag>
          </div>
        </div>
      </GirisCercevesi>
    );
  return (
    <GirisCercevesi baslik="Banka onayı tamamlanıyor" alt="Bankadan döndün; bağlantıyı tamamlıyoruz.">
      {hal.tur === "gonderiliyor" ? (
        <Iskelet satir={2} etiket="Bağlantı tamamlanıyor" />
      ) : (
        <>
          <GirisMesaji tur="hata">{hal.metin}</GirisMesaji>
          <div className={g.eylem}>
            <Dugme genis onClick={() => void gonder()}>
              Tekrar dene
            </Dugme>
            <div className={g.ortala}>
              <DugmeBag href="/banka" tur="cerceveli">
                Baştan başla
              </DugmeBag>
            </div>
          </div>
        </>
      )}
    </GirisCercevesi>
  );
}
