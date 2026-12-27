"use client";
import { useEffect, useState } from "react";
import { Alan } from "@/components/Alan";
import { Dugme } from "@/components/Dugme";
import { Etiket } from "@/components/Etiket";
import { BosHal, HataHal, Iskelet } from "@/components/Hal";
import { Kutu } from "@/components/Kutu";
import { Pencere } from "@/components/Pencere";
import { Satir } from "@/components/Satir";
import { TemaSecici } from "@/components/TemaSecici";
import { UyariKutusu } from "@/components/UyariKutusu";
import { Yakinda } from "@/components/Yakinda";
import { tarih, tutar, yuzde } from "@/lib/bicim";
import { GOSTERMELIK } from "@/lib/gostermelik";
import s from "./Stil.module.css";

const RENKLER = [
  "zemin", "kart", "yazi", "ikincil", "cizgi", "mavi", "mavi-yazi", "mavi-zemin",
  "kirmizi", "kirmizi-yazi", "kirmizi-etiket-yazi", "kirmizi-etiket-zemin", "lacivert",
];

function Saglik() {
  const [durum, setDurum] = useState("denetleniyor…");
  useEffect(() => {
    fetch("/api/health")
      .then(async (r) => setDurum(r.ok ? `ulaşıldı (${await r.text()})` : `HTTP ${r.status}`))
      .catch(() => setDurum("ulaşılamadı"));
  }, []);
  return (
    <p>
      Backend (BFF üzerinden <span className={s.kod}>/api/health</span>): <b>{durum}</b>
    </p>
  );
}

export function StilVitrini() {
  const [pencere, setPencere] = useState(false);
  return (
    <main className={s.sayfa}>
      <div className={s.bolum}>
        <h1 className="baslik1">Stil</h1>
        <p className="ikincil">Bileşen vitrini. Yalnız geliştirmede açılır.</p>
        <div className={s.sira}>
          <TemaSecici />
        </div>
        <Saglik />
      </div>

      <section className={s.bolum}>
        <h2>Yazı tipi: Archivo</h2>
        <p className="buyuk-tutar" style={{ fontSize: "clamp(56px, 12vw, 124px)", margin: 0 }}>
          {tutar(225, { kurussuz: true })}
        </p>
        <p style={{ fontStretch: "125%", fontWeight: 800, fontSize: 34, margin: "8px 0" }}>Geniş 125%, 800: Bugün harcayabilirsin</p>
        <p style={{ fontStretch: "100%", fontWeight: 400, fontSize: 20, margin: "4px 0" }}>Normal 100%, 400: Kira 5 gün sonra ödenecek</p>
        <p style={{ fontStretch: "75%", fontWeight: 600, fontSize: 20, margin: "4px 0" }}>Dar 75%, 600: Son ödeme tarihi yaklaşıyor</p>
        <p style={{ fontSize: 22 }}>ĞÜŞİÖÇ ğüşıöç · Iı İi · 1.250,00 ₺ · −2.480,00 ₺</p>
        <p className={s.ornek}>
          tutar(1250) → <span className="num">{tutar(1250)}</span> · tutar(−2480) → <span className="num">{tutar(-2480)}</span> · yuzde(0,0425, 2) →{" "}
          {yuzde(0.0425, 2)} · tarih(&quot;2026-12-27&quot;, &quot;uzun&quot;) → {tarih("2026-12-27", "uzun")}
        </p>
      </section>

      <section className={s.bolum}>
        <h2>Renkler</h2>
        <div className={s.izgara}>
          {RENKLER.map((r) => (
            <div key={r} className={s.renk}>
              <i style={{ background: `var(--${r})` }} />
              <span>--{r}</span>
            </div>
          ))}
        </div>
      </section>

      <section className={s.bolum}>
        <h2>Düğmeler</h2>
        <div className={s.sira}>
          <Dugme>Mavi</Dugme>
          <Dugme tur="kirmizi">Bağlantıyı kaldır</Dugme>
          <Dugme tur="cerceveli">Çerçeveli</Dugme>
          <Dugme boyut="kucuk">Küçük</Dugme>
          <Dugme yukleniyor>Kaydediliyor</Dugme>
          <Dugme disabled>Pasif</Dugme>
        </div>
      </section>

      <section className={s.bolum}>
        <h2>Etiketler</h2>
        <div className={s.sira}>
          <Etiket>Kategorisiz</Etiket>
          <Etiket tur="mavi">Otomatik bulundu</Etiket>
          <Etiket tur="kirmizi">KMH&apos;ye düşer</Etiket>
          <Etiket>3/6 taksit</Etiket>
        </div>
      </section>

      <div className={s.iki}>
        <section className={s.bolum}>
          <h2>Satırlar</h2>
          <Kutu>
            <Satir simge="M" baslik="Migros" alt={<>Market · Marmara kredi kartı</>} deger={tutar(-96.5)} />
            <Satir simge="İ" baslik="IYZICO*Butik" alt={<Etiket>Kategorisiz</Etiket>} deger={tutar(-640)} onClick={() => undefined} />
            <Satir simge="K" baslik="Kira" alt="5 gün sonra · KMH'ye düşer" deger={tutar(-14500)} risk />
          </Kutu>
        </section>
        <section className={s.bolum}>
          <h2>Kutular ve uyarılar</h2>
          <Kutu tur="yumusak">
            <b>Yumuşak kutu.</b> Bilgi ve açıklama için.
          </Kutu>
          <UyariKutusu
            onem="risk"
            baslik="Kira ödemesi Anadolu Bank hesabını eksiye düşürebilir"
            metin="Ege Bank hesabından 2.600,00 ₺ aktarırsan eksiye düşmezsin. Aktarımı bankanın uygulamasından yaparsın."
            neden="Neden: 5 gün içinde bilinen ödemeler bakiyeyi aşıyor."
            eylem={<Dugme boyut="kucuk">Ayrıntı</Dugme>}
          />
          <UyariKutusu onem="bilgi" baslik="Maaşın 2 gün gecikti" metin="Gelince bu uyarı kendiliğinden kapanır." />
        </section>
      </div>

      <div className={s.iki}>
        <section className={s.bolum}>
          <h2>Alan</h2>
          <Alan etiket="Telefon numaran" placeholder="5xx xxx xx xx" inputMode="tel" yardim="SMS ile kod göndereceğiz." />
          <Alan etiket="T.C. kimlik no" defaultValue="1234567890" hata="T.C. kimlik no 11 haneli olmalı." inputMode="numeric" />
        </section>
        <section className={s.bolum}>
          <h2>Pencere</h2>
          <Dugme tur="cerceveli" onClick={() => setPencere(true)}>
            Pencereyi aç
          </Dugme>
          <Pencere
            acik={pencere}
            kapat={() => setPencere(false)}
            baslik="Bu işyerinin hepsine uygulansın mı?"
            eylemler={
              <>
                <Dugme onClick={() => setPencere(false)}>Uygula</Dugme>
                <Dugme tur="cerceveli" onClick={() => setPencere(false)}>
                  Vazgeç
                </Dugme>
              </>
            }
          >
            <p className="ikincil" style={{ margin: 0 }}>
              Geçmişteki hareketler de güncellenir. Kuralı Hesap ekranından silebilirsin.
            </p>
          </Pencere>
        </section>
      </div>

      <section className={s.bolum}>
        <h2>Hâller</h2>
        <div className={s.iki}>
          <Kutu>
            <Iskelet satir={4} />
          </Kutu>
          <Kutu>
            <BosHal baslik="Henüz hareket yok" metin="Banka bağlayınca hareketlerin burada görünür." />
          </Kutu>
          <Kutu>
            <HataHal metin="Sunucuya şu an ulaşılamıyor. Biraz sonra tekrar dene." tekrar={() => undefined} />
          </Kutu>
          <Kutu>
            <h3 className="baslik2">Bildirimler</h3>
            <Yakinda aciklama="Bu ayarlar henüz değiştirilemiyor.">
              {GOSTERMELIK.bildirimAyarlari.map((b) => (
                <p key={b.ad} style={{ margin: "8px 0" }}>
                  {b.ad}: {b.acik ? "Açık" : "Kapalı"}
                </p>
              ))}
            </Yakinda>
          </Kutu>
        </div>
      </section>
    </main>
  );
}
