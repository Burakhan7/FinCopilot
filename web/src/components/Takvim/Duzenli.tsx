"use client";
import { type FormEvent, useId, useState } from "react";
import { tutar } from "@/lib/bicim";
import { tutarAyristir } from "@/lib/kartlar";
import {
  type DuzenliKalem,
  type KalemTuru,
  SECILEBILIR_TURLER,
  SIKLIKLAR,
  type Siklik,
  TUR_ADLARI,
  formHatasi,
  kalemAltMetni,
  kalemEtiketleri,
  kalemGruplari,
  kendiNotu,
  siklikAdi,
  turYonu,
  tutarNotu,
} from "@/lib/takvim";
import { kalemEkle, kalemGuncelle, kalemSil } from "@/lib/takvimIstemcisi";
import { Dugme } from "../Dugme";
import { Etiket } from "../Etiket";
import { HataHal } from "../Hal";
import { Pencere } from "../Pencere";
import p from "../Plan/Plan.module.css";
import { Satir } from "../Satir";
import { TutarAlani } from "../TutarAlani";
import { useDuzenliKalemler, useKalemKaydet } from "./veri";
import s from "./Takvim.module.css";

/**
 * Düzenli ödemeler (/recurring, reddedilenler dahil): gelir ve gider ayrı, kendi hesabına aktarım ayrı ve sakin (D19),
 * reddedilenler kapalı listede (geri alınır). Otomatik bulunana soru sorulmaz (D10), yalnız etiket. Satıra dokununca
 * pencere (adreste `?kalem=`): ad, tür, tutar düzenle; "Bu düzenli değil" (ret); elle eklenmişse sil. "Ekle": elle kalem.
 * Her değişiklikten sonra Bugün, Plan ve Takvim tazelenir (günlük limit ve tahmin değişir).
 */
export function DuzenliBolumu({ kalem, ac, bugun }: { kalem: string | null; ac: (id: string | null) => void; bugun: string | null }) {
  const q = useDuzenliKalemler();
  const [ekle, setEkle] = useState(false);
  const [bildirim, setBildirim] = useState<string | null>(null);
  const kaydet = useKalemKaydet();

  if (q.isPending)
    return (
      <section className={s.bolum}>
        <h2 className="baslik2">Düzenli ödemeler</h2>
        <div className={s.iskeletKucuk} role="status" aria-live="polite">
          <span className="gorunmez">Düzenli ödemeler yükleniyor</span>
        </div>
      </section>
    );
  if (q.isError)
    return (
      <section className={s.bolum}>
        <h2 className="baslik2">Düzenli ödemeler</h2>
        <HataHal baslik="Düzenli ödemeler alınamadı." metin={q.error.baslik} tekrar={() => void q.refetch()} />
      </section>
    );

  const g = kalemGruplari(q.data);
  const secili = kalem ? (q.data.find((k) => k.id === kalem) ?? null) : null;
  const bos = g.gelir.length + g.gider.length + g.kendi.length === 0;

  return (
    <section className={s.bolum} aria-labelledby="duzenli-baslik" data-duzenli-bolumu="">
      <div className={s.bolumUst}>
        <h2 id="duzenli-baslik" className="baslik2">
          Düzenli ödemeler
        </h2>
        <Dugme tur="cerceveli" boyut="kucuk" onClick={() => setEkle(true)} data-ekle="">
          Ekle
        </Dugme>
      </div>
      <p className={s.bildirim} role="status" aria-live="polite" data-bildirim="">
        {bildirim ?? ""}
      </p>
      {bos && <p className="ikincil">Henüz düzenli bir ödeme ya da gelir bulunmadı. Bildiğin bir ödemeyi kendin ekleyebilirsin.</p>}
      <Grup baslik="Gelirler" liste={g.gelir} ac={ac} grup="gelir" />
      <Grup baslik="Giderler" liste={g.gider} ac={ac} grup="gider" />
      {g.kendi.length > 0 && (
        <div className={s.grup} data-grup="kendi">
          <h3 className={s.grupBaslik}>Kendi hesaplarına aktarım</h3>
          <div className={s.satirlar}>
            {g.kendi.map((k) => (
              <div key={k.id} className={s.sakin} data-kalem={k.id} data-tahminde={k.inForecast ? "" : undefined}>
                <Satir simge={k.name} baslik={k.name} alt={`${kalemAltMetni(k)} · ${kendiNotu(k)}`} deger={<span className="num">{tutar(k.expectedAmount)}</span>} onClick={() => ac(k.id)} />
              </div>
            ))}
          </div>
        </div>
      )}
      {g.reddedilen.length > 0 && (
        <details className={p.ayrinti} data-reddedilenler="">
          <summary>Düzenli değil dediklerin ({g.reddedilen.length})</summary>
          <ul className={s.reddedilenler}>
            {g.reddedilen.map((k) => (
              <li key={k.id} data-kalem={k.id}>
                <span>
                  {k.name} <span className="ikincil">· {tutar(k.expectedAmount)}</span>
                </span>
                <Dugme
                  tur="cerceveli"
                  boyut="kucuk"
                  onClick={async () => {
                    const r = await kaydet(() => kalemGuncelle(k.id, { action: "restore" }));
                    setBildirim(r.tamam ? `${k.name} yeniden düzenli ödemelerinde.` : r.hata.baslik);
                  }}
                  data-geri-al={k.id}
                >
                  Geri al
                </Dugme>
              </li>
            ))}
          </ul>
        </details>
      )}

      {secili && <KalemPenceresi key={secili.id} k={secili} kapat={() => ac(null)} bildir={setBildirim} />}
      {ekle && <EklePenceresi kapat={() => setEkle(false)} bildir={setBildirim} bugun={bugun} />}
    </section>
  );
}

function Grup({ baslik, liste, ac, grup }: { baslik: string; liste: DuzenliKalem[]; ac: (id: string) => void; grup: string }) {
  if (liste.length === 0) return null;
  return (
    <div className={s.grup} data-grup={grup}>
      <h3 className={s.grupBaslik}>{baslik}</h3>
      <div className={s.satirlar}>
        {liste.map((k) => {
          const etiketler = kalemEtiketleri(k);
          const not = tutarNotu(k);
          const fiyat = k.priceIncrease && k.previousAmount != null;
          return (
            <div key={k.id} data-kalem={k.id} data-fiyat-artisi={fiyat ? "" : undefined} data-degisken={k.amountVariable ? "" : undefined}>
              <Satir
                simge={k.name}
                baslik={k.name}
                alt={
                  <>
                    <span>
                      {TUR_ADLARI[k.type]} · {kalemAltMetni(k)}
                    </span>
                    {not && <span className={s.tutarNotu}>{not}</span>}
                    {etiketler.map((e) => (
                      <Etiket key={e.metin} tur={e.tur}>
                        {e.metin}
                      </Etiket>
                    ))}
                  </>
                }
                deger={<span className={`num ${k.direction === "A" ? s.gelir : ""}`}>{tutar(k.expectedAmount, { yon: k.direction === "A" ? "A" : undefined })}</span>}
                onClick={() => ac(k.id)}
              />
            </div>
          );
        })}
      </div>
    </div>
  );
}

function KalemPenceresi({ k, kapat, bildir }: { k: DuzenliKalem; kapat: () => void; bildir: (m: string) => void }) {
  const kaydet = useKalemKaydet();
  const [ad, setAd] = useState(k.name);
  const [tur, setTur] = useState<KalemTuru>(k.type);
  const [tutarMetni, setTutarMetni] = useState(String(k.expectedAmount).replace(".", ","));
  const [hata, setHata] = useState<string | null>(null);
  const [bekliyor, setBekliyor] = useState<"kaydet" | "ret" | "sil" | null>(null);
  const hataId = useId();
  const sonuc = tutarAyristir(tutarMetni);
  const kendi = k.type === "own_transfer";
  const elle = k.status === "manual";
  const yeniTutar = sonuc.tur === "tamam" ? sonuc.deger : null;
  const degisti = ad.trim() !== k.name || tur !== k.type || (yeniTutar !== null && yeniTutar !== k.expectedAmount);

  const yap = async (hangi: "kaydet" | "ret" | "sil") => {
    setHata(null);
    if (hangi === "kaydet") {
      const h = sonuc.tur === "hata" ? sonuc.metin : formHatasi({ ad, tutar: yeniTutar }, null);
      if (h) return setHata(h);
    }
    setBekliyor(hangi);
    const r =
      hangi === "sil"
        ? await kaydet(() => kalemSil(k.id))
        : hangi === "ret"
          ? await kaydet(() => kalemGuncelle(k.id, { action: "reject" }))
          : await kaydet(() =>
              kalemGuncelle(k.id, {
                name: ad.trim() !== k.name ? ad.trim() : undefined,
                type: tur !== k.type ? tur : undefined,
                expectedAmount: yeniTutar !== null && yeniTutar !== k.expectedAmount ? yeniTutar : undefined,
              }),
            );
    setBekliyor(null);
    if (!r.tamam) return setHata(r.hata.baslik);
    bildir(hangi === "sil" ? `${k.name} silindi.` : hangi === "ret" ? `${k.name} düzenli ödemelerinden çıkarıldı.` : "Kaydedildi; günlük limit ve tahmin güncellendi.");
    kapat();
  };

  return (
    <Pencere
      acik
      kapat={kapat}
      baslik={k.name}
      eylemler={
        <div className={s.pencereEylemleri}>
          {!kendi && (
            <Dugme onClick={() => void yap("kaydet")} disabled={!degisti} yukleniyor={bekliyor === "kaydet"} data-kaydet="">
              Kaydet
            </Dugme>
          )}
          {elle ? (
            <Dugme tur="kirmizi" onClick={() => void yap("sil")} yukleniyor={bekliyor === "sil"} data-sil="">
              Sil
            </Dugme>
          ) : (
            <Dugme tur="cerceveli" onClick={() => void yap("ret")} yukleniyor={bekliyor === "ret"} data-reddet="">
              Bu düzenli değil
            </Dugme>
          )}
        </div>
      }
    >
      <div data-kalem-penceresi={k.id}>
        <p className="ikincil">
          {kendi ? kendiNotu(k) : `${siklikAdi(k.periodDays)}${k.nextExpectedDate ? ` · ${kalemAltMetni(k).split(" · ").at(-1)}` : ""}`}
          {k.autoDetected && " · Hareketlerinden otomatik bulundu."}
        </p>
        {tutarNotu(k) && <p className={s.tutarNotu}>{tutarNotu(k)}</p>}
        {!kendi && (
          <div className={p.form}>
            <label className={p.alan}>
              <span>Ad</span>
              <input value={ad} onChange={(e) => setAd(e.target.value)} maxLength={128} />
            </label>
            <label className={p.alan}>
              <span>Tür</span>
              <select value={tur} onChange={(e) => setTur(e.target.value as KalemTuru)}>
                {SECILEBILIR_TURLER.map((t) => (
                  <option key={t} value={t}>
                    {TUR_ADLARI[t]}
                  </option>
                ))}
              </select>
            </label>
            <TutarAlani className={p.alan} deger={tutarMetni} degistir={setTutarMetni} sonuc={sonuc} aciklamaId={hataId} etiket="Tutar" />
          </div>
        )}
        {k.amountVariable && !kendi && <p className="ikincil">Tutarı kendin yazarsan bu tutar kullanılır; değişkenlik hesaba katılmaz.</p>}
        <p id={hataId} className={p.alanHatasi} role="alert" data-pencere-hatasi="">
          {hata ?? (sonuc.tur === "hata" ? sonuc.metin : "")}
        </p>
      </div>
    </Pencere>
  );
}

function EklePenceresi({ kapat, bildir, bugun }: { kapat: () => void; bildir: (m: string) => void; bugun: string | null }) {
  const kaydet = useKalemKaydet();
  const [ad, setAd] = useState("");
  const [tur, setTur] = useState<KalemTuru>("subscription");
  const [yon, setYon] = useState<"A" | "B">("B");
  const [tutarMetni, setTutarMetni] = useState("");
  const [siklik, setSiklik] = useState<Siklik>(30);
  const [sonraki, setSonraki] = useState("");
  const [hata, setHata] = useState<string | null>(null);
  const [bekliyor, setBekliyor] = useState(false);
  const hataId = useId();
  const sonuc = tutarAyristir(tutarMetni);

  const gonder = async (e: FormEvent) => {
    e.preventDefault();
    const deger = sonuc.tur === "tamam" ? sonuc.deger : null;
    const h = sonuc.tur === "hata" ? sonuc.metin : formHatasi({ ad, tutar: deger, sonraki }, bugun);
    if (h) return setHata(h);
    setBekliyor(true);
    const r = await kaydet(() => kalemEkle({ name: ad.trim(), type: tur, amount: deger!, periodDays: siklik, nextExpectedDate: sonraki, direction: yon }));
    setBekliyor(false);
    if (!r.tamam) return setHata(r.hata.baslik);
    bildir(`${ad.trim()} eklendi; günlük limit ve tahmin güncellendi.`);
    kapat();
  };

  return (
    <Pencere
      acik
      kapat={kapat}
      baslik="Düzenli ödeme ekle"
      eylemler={
        <Dugme type="submit" form="kalem-ekle" yukleniyor={bekliyor} data-ekle-kaydet="">
          Ekle
        </Dugme>
      }
    >
      <form id="kalem-ekle" className={p.form} onSubmit={(e) => void gonder(e)} noValidate data-ekle-formu="">
        <label className={`${p.alan} ${s.tamSatir}`}>
          <span>Ad</span>
          <input value={ad} onChange={(e) => setAd(e.target.value)} maxLength={128} placeholder="Spor salonu" />
        </label>
        <label className={p.alan}>
          <span>Tür</span>
          <select
            value={tur}
            onChange={(e) => {
              const t = e.target.value as KalemTuru;
              setTur(t);
              setYon(turYonu(t));
            }}
          >
            {SECILEBILIR_TURLER.map((t) => (
              <option key={t} value={t}>
                {TUR_ADLARI[t]}
              </option>
            ))}
          </select>
        </label>
        <label className={p.alan}>
          <span>Yön</span>
          <select value={yon} onChange={(e) => setYon(e.target.value as "A" | "B")}>
            <option value="B">Gider (çıkan para)</option>
            <option value="A">Gelir (gelen para)</option>
          </select>
        </label>
        <TutarAlani className={p.alan} deger={tutarMetni} degistir={setTutarMetni} sonuc={sonuc} aciklamaId={hataId} placeholder="900" />
        <label className={p.alan}>
          <span>Sıklık</span>
          <select value={siklik} onChange={(e) => setSiklik(Number(e.target.value) as Siklik)}>
            {SIKLIKLAR.map((x) => (
              <option key={x.gun} value={x.gun}>
                {x.ad}
              </option>
            ))}
          </select>
        </label>
        <label className={`${p.alan} ${s.tamSatir}`}>
          <span>Sonraki tarih</span>
          <input type="date" value={sonraki} min={bugun ?? undefined} onChange={(e) => setSonraki(e.target.value)} />
        </label>
        <p className={`ikincil ${s.tamSatir}`}>
          {siklik === 30 || siklik === 90 || siklik === 365
            ? "Tarihin günü korunur: ayın 31'i kısa aylarda ayın son gününe düşer."
            : "Tarihten itibaren her hafta aynı gün."}
        </p>
        <p id={hataId} className={`${p.alanHatasi} ${s.tamSatir}`} role="alert" data-pencere-hatasi="">
          {hata ?? (sonuc.tur === "hata" ? sonuc.metin : "")}
        </p>
      </form>
    </Pencere>
  );
}
