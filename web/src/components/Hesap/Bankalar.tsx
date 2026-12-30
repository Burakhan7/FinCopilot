"use client";
import { useState } from "react";
import { type ConsentDto, iptalMetni } from "@/lib/banka";
import {
  KALDIRMA_METNI,
  baglantiGruplari,
  esitlemeMetni,
  izinAdlari,
  kalanGun,
  kalanMetni,
  sonEsitlemeDegeri,
  tamTarih,
  yenilemeGerekli,
  yenilemeMesaji,
} from "@/lib/hesap";
import { baglantiKaldir } from "@/lib/hesapIstemcisi";
import { useBaslat } from "../Banka/useBaslat";
import { Dugme, DugmeBag } from "../Dugme";
import { Etiket } from "../Etiket";
import { HataHal } from "../Hal";
import { Ikon } from "../Ikon";
import { Pencere } from "../Pencere";
import s from "./Hesap.module.css";
import { useHepsiniTazele, useHesaplar, useKartlar, useRizalar } from "./veri";

type Baslat = ReturnType<typeof useBaslat>;

/**
 * Bağlı bankalar (/consents): banka başına bir satır (bağlı izin öncelikli; yenileme beklerken banka bağlı kalır, D23),
 * izin bitişi + kalan gün + son eşitleme; 7 gün ve altında kırmızı etiket ve "İzni yenile". Kapanan bağlantılar kapalı
 * listede, banka hâlâ bağlıysa hiç görünmez. Satıra dokununca ayrıntı (adreste `?banka=`; yenileme dönüşü `&yenileme=`).
 */
export function BankalarBolumu({
  banka,
  yenileme,
  ac,
}: {
  banka: string | null;
  yenileme: string | null;
  ac: (hhsKod: string | null) => void;
}) {
  const q = useRizalar();
  const baslat = useBaslat();
  const [bildirim, setBildirim] = useState<string | null>(null);

  if (q.isPending)
    return (
      <section className={s.bolum}>
        <h2 className="baslik2">Bağlı bankalar</h2>
        <div className={s.iskelet} role="status" aria-live="polite">
          <span className="gorunmez">Bankalar yükleniyor</span>
        </div>
      </section>
    );
  if (q.isError)
    return (
      <section className={s.bolum}>
        <h2 className="baslik2">Bağlı bankalar</h2>
        <HataHal baslik="Bankaların alınamadı." metin={q.error.baslik} tekrar={() => void q.refetch()} />
      </section>
    );

  const g = baglantiGruplari(q.data);
  const secili = banka ? g.acik.find((r) => r.hhsKod === banka && r.rizaDrm === "K") : undefined;
  // Yenileme dönüşünde banka bağlı değilse (bağlantı koptu) pencere yerine bölümde söylenir.
  const koptu = banka && !secili ? yenilemeMesaji(yenileme, undefined) : null;
  const hata = baslat.hata && "metin" in baslat.hata ? baslat.hata.metin : null;

  return (
    <section className={s.bolum} id="bagli-bankalar" aria-labelledby="bankalar-baslik" data-bankalar="">
      <h2 id="bankalar-baslik" className="baslik2">
        Bağlı bankalar
      </h2>
      <p className={[s.bildirim, (koptu || hata) && s.bildirimHata].filter(Boolean).join(" ")} role="status" aria-live="polite" data-bildirim="">
        {koptu?.metin ?? hata ?? bildirim ?? ""}
      </p>
      {g.acik.length === 0 ? (
        <p className="ikincil">Bağlı bankan yok. Banka bağlayınca hesapların ve kartların burada görünür.</p>
      ) : (
        <ul className={s.liste} aria-label="Bağlı bankalar">
          {g.acik.map((r) => (
            <BankaSatiri key={r.hhsKod} r={r} ac={() => ac(r.hhsKod)} baslat={baslat} />
          ))}
        </ul>
      )}
      <DugmeBag href="/banka" tur="cerceveli" genis className={s.ekle}>
        Banka ekle
      </DugmeBag>
      <p className={s.not}>Bankalarına yalnız okuma izniyle bağlıyız; para gönderemeyiz.</p>
      {g.kapali.length > 0 && (
        <details className={s.kapali} data-kapali="">
          <summary>Kapanan bağlantılar ({g.kapali.length})</summary>
          <ul className={s.liste}>
            {g.kapali.map((r) => (
              <li key={r.hhsKod} className={s.banka} data-banka={r.hhsKod}>
                <div className={s.bankaAc} style={{ cursor: "default" }}>
                  <span className={s.simge} aria-hidden="true">
                    <Ikon ad="banka" />
                  </span>
                  <span className={s.ad}>{r.bankName}</span>
                  <span className={s.alt}>{iptalMetni(r)}</span>
                </div>
                <span className={s.eylem}>
                  <Dugme
                    boyut="kucuk"
                    tur="cerceveli"
                    onClick={() => void baslat.baslat(r.hhsKod)}
                    yukleniyor={baslat.ucusta === r.hhsKod}
                    disabled={baslat.ucusta !== null}
                  >
                    Yeniden bağla
                  </Dugme>
                </span>
              </li>
            ))}
          </ul>
        </details>
      )}
      {secili && (
        <BankaAyrintisi
          key={secili.id}
          r={secili}
          yenileme={yenileme}
          kapat={() => ac(null)}
          baslat={baslat}
          kaldirildi={(ad) => {
            ac(null);
            setBildirim(`${ad} bağlantısı kaldırıldı. Kaydedilmiş geçmişin duruyor; bankayı yeniden bağlarsan geri gelir.`);
          }}
        />
      )}
    </section>
  );
}

function BankaSatiri({ r, ac, baslat }: { r: ConsentDto; ac: () => void; baslat: Baslat }) {
  if (r.rizaDrm !== "K")
    return (
      <li className={s.banka} data-banka={r.hhsKod} data-durum="bekliyor">
        <div className={s.bankaAc} style={{ cursor: "default" }}>
          <span className={s.simge} aria-hidden="true">
            <Ikon ad="banka" />
          </span>
          <span className={s.ad}>{r.bankName}</span>
          <span className={s.alt}>Bankada onay bekliyor</span>
        </div>
        <span className={s.eylem}>
          <DugmeBag href="/banka" boyut="kucuk" tur="cerceveli">
            Devam et
          </DugmeBag>
        </span>
      </li>
    );
  const gun = kalanGun(r.erisimIzniSonTrh);
  const bitiyor = yenilemeGerekli(gun);
  const izin = bitiyor && gun !== null ? (gun < 0 ? "İzin süresi doldu" : `${gun === 0 ? "Bugün" : `${gun} gün sonra`} bitiyor`) : `${tamTarih(r.erisimIzniSonTrh)} tarihine kadar`;
  return (
    <li className={s.banka} data-banka={r.hhsKod} data-bitiyor={bitiyor ? "" : undefined}>
      <button type="button" className={s.bankaAc} onClick={ac}>
        <span className={[s.simge, bitiyor && s.simgeRisk].filter(Boolean).join(" ")} aria-hidden="true">
          <Ikon ad="banka" />
        </span>
        <span className={s.ad}>
          {r.bankName}
          <span className="gorunmez"> ayrıntısı</span>
        </span>
        <span className={s.alt}>
          {izin}, {esitlemeMetni(r)}
        </span>
      </button>
      <span className={s.eylem}>
        {bitiyor && gun !== null ? (
          <>
            <Etiket tur="kirmizi">{kalanMetni(gun)}</Etiket>
            <Dugme
              boyut="kucuk"
              onClick={() => void baslat.baslat(r.hhsKod, undefined, true)}
              yukleniyor={baslat.ucusta === r.hhsKod}
              disabled={baslat.ucusta !== null}
              data-yenile={r.hhsKod}
            >
              İzni yenile
            </Dugme>
          </>
        ) : (
          <Etiket tur="mavi">Bağlı</Etiket>
        )}
      </span>
    </li>
  );
}

/**
 * Bankanın izni: kapsam (sade Türkçe, kod yok), başlangıç ve bitiş, bağlı hesaplar ve kartlar. "İzni yenile" W2 onay
 * akışıyla (renew: eski izin onaya kadar çalışır); "Bağlantıyı kaldır" onay adımıyla, metin olanı söyler.
 */
function BankaAyrintisi({
  r,
  yenileme,
  kapat,
  baslat,
  kaldirildi,
}: {
  r: ConsentDto;
  yenileme: string | null;
  kapat: () => void;
  baslat: Baslat;
  kaldirildi: (ad: string) => void;
}) {
  const hesaplar = useHesaplar();
  const kartlar = useKartlar();
  const tazele = useHepsiniTazele();
  const [onay, setOnay] = useState(false);
  const [bekliyor, setBekliyor] = useState(false);
  const [hata, setHata] = useState<string | null>(null);
  const gun = kalanGun(r.erisimIzniSonTrh);
  const bitiyor = yenilemeGerekli(gun);
  const mesaj = yenilemeMesaji(yenileme, r);
  const benimHesaplar = (hesaplar.data ?? []).filter((h) => h.hhsKod === r.hhsKod);
  const benimKartlar = (kartlar.data ?? []).filter((k) => k.hhsKod === r.hhsKod);
  const yenileHata = baslat.hata && "metin" in baslat.hata ? baslat.hata.metin : null;

  async function kaldir() {
    setBekliyor(true);
    setHata(null);
    const sonuc = await baglantiKaldir(r.id);
    setBekliyor(false);
    if (!sonuc.tamam) {
      setHata(sonuc.hata.baslik);
      return;
    }
    void tazele();
    kaldirildi(r.bankName);
  }

  if (onay)
    return (
      <Pencere
        acik
        kapat={() => !bekliyor && setOnay(false)}
        baslik={`${r.bankName} bağlantısı kaldırılsın mı?`}
        eylemler={
          <>
            <Dugme tur="cerceveli" onClick={() => setOnay(false)} disabled={bekliyor}>
              Vazgeç
            </Dugme>
            <Dugme tur="kirmizi" onClick={() => void kaldir()} yukleniyor={bekliyor} data-kaldir-onay="">
              Bağlantıyı kaldır
            </Dugme>
          </>
        }
      >
        <ul className={s.madde}>
          {KALDIRMA_METNI.map((m) => (
            <li key={m}>{m}</li>
          ))}
        </ul>
        {hata && (
          <p className={`${s.bildirim} ${s.bildirimHata}`} role="alert">
            {hata}
          </p>
        )}
      </Pencere>
    );

  return (
    <Pencere
      acik
      kapat={kapat}
      baslik={r.bankName}
      eylemler={
        <Dugme
          onClick={() => void baslat.baslat(r.hhsKod, undefined, true)}
          yukleniyor={baslat.ucusta === r.hhsKod}
          disabled={baslat.ucusta !== null}
          tur={bitiyor ? "mavi" : "cerceveli"}
          data-yenile-ayrinti=""
        >
          İzni yenile
        </Dugme>
      }
    >
      <p className={s.ayrintiAlt} data-ayrinti={r.hhsKod}>
        İzin {tamTarih(r.erisimIzniSonTrh)} tarihinde bitiyor
        {gun !== null && <span className={bitiyor ? s.risk : undefined}>, {kalanMetni(gun).toLocaleLowerCase("tr-TR")}</span>}.
      </p>
      {(mesaj || yenileHata) && (
        <p className={[s.bildirim, (yenileHata || mesaj?.tur === "hata") && s.bildirimHata].filter(Boolean).join(" ")} role="status" data-yenileme-mesaji="">
          {yenileHata ?? mesaj?.metin}
        </p>
      )}
      <dl className={s.bilgiler}>
        <div>
          <dt>Son eşitleme</dt>
          <dd>{sonEsitlemeDegeri(r)}</dd>
        </div>
        <div>
          <dt>İzin verildi</dt>
          <dd>{tamTarih(r.createdAt)}</dd>
        </div>
        <div>
          <dt>İzin bitişi</dt>
          <dd>{tamTarih(r.erisimIzniSonTrh)}</dd>
        </div>
        <div>
          <dt>Erişim</dt>
          <dd>Yalnız okuma, para gönderemeyiz</dd>
        </div>
      </dl>
      <h3 className={s.kucukBaslik}>Verdiğin izinler</h3>
      <ul className={s.madde} data-izinler="">
        {izinAdlari(r.izinTurleri).map((a) => (
          <li key={a}>{a}</li>
        ))}
      </ul>
      <h3 className={s.kucukBaslik}>Bağlı hesaplar ve kartlar</h3>
      {hesaplar.isPending || kartlar.isPending ? (
        <p className="ikincil">Yükleniyor…</p>
      ) : hesaplar.isError || kartlar.isError ? (
        <p className="ikincil">Hesaplar ve kartlar şu an alınamadı.</p>
      ) : benimHesaplar.length + benimKartlar.length === 0 ? (
        <p className="ikincil">Bu bankadan henüz hesap ya da kart gelmedi.</p>
      ) : (
        <ul className={s.madde} data-kapsam="">
          {benimHesaplar.map((h) => (
            <li key={h.id}>
              {h.name ?? "Hesap"}
              {h.hspNoMasked && <span className="ikincil"> · {h.hspNoMasked}</span>}
            </li>
          ))}
          {benimKartlar.map((k) => (
            <li key={k.id}>
              {k.name ?? "Kart"}
              {k.sonNo && <span className="ikincil"> · •••• {k.sonNo}</span>}
            </li>
          ))}
        </ul>
      )}
      <div className={s.kaldirKutusu}>
        <b>Bağlantıyı kaldırırsan</b>
        <p>Yeni hareket gelmez ve bankanın izni iptal edilir. Kaydedilmiş geçmişin silinmez.</p>
        <button type="button" className={s.kirmiziBag} onClick={() => setOnay(true)} data-kaldir="">
          Bağlantıyı kaldır
        </button>
      </div>
    </Pencere>
  );
}
