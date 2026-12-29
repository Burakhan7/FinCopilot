"use client";
import { type UseQueryResult, useQuery } from "@tanstack/react-query";
import Link from "next/link";
import { oku } from "@/lib/bankaIstemcisi";
import {
  type CizgiOlayi,
  type GunlukLimit,
  type Hareket,
  cizgiBasligi,
  cizgiKesik,
  gecmisOlayi,
  gelirOlayi,
  gunEkle,
  gunFarki,
  tahminGunu,
  yukumlulukGunu,
  yukumlulukOlayi,
} from "@/lib/bugun";
import { useDar } from "@/lib/ekran";
import { basarisizMetni, esitlemeOzeti, sonEsitlemeMetni } from "@/lib/esitleme";
import type { ApiHatasi } from "@/lib/hata";
import { BankaBaglaKarti } from "../Banka/BankaBaglaKarti";
import { DugmeBag } from "../Dugme";
import { HataHal } from "../Hal";
import { Kutu } from "../Kutu";
import { RIZALAR } from "../Kabuk/EsitlemeAlani";
import { OzetUclu, SonHareketler, UyariOzeti } from "./Bolumler";
import { LimitBolumu } from "./LimitBolumu";
import { LimitPenceresi } from "./LimitPenceresi";
import { ParaCizgisi } from "./ParaCizgisi";
import {
  ACIK_UYARILAR,
  GENEL,
  LIMIT,
  SON_HAREKETLER,
  gecmisAnahtari,
  tahminAnahtari,
  yukumlulukAnahtari,
} from "./sorgular";
import s from "./Bugun.module.css";

/** Mobil çizginin geçmiş kısmı için en çok bu kadar sayfa (200'er satır) okunur. */
const GECMIS_SAYFA_SINIRI = 5;

/**
 * Bugün (W3). Bağlantı durumu /consents'ten (kabukla aynı sorgu); bölümler ayrı sorgular: biri hata verirse yalnız o
 * bölüm hata gösterir. Yükleme iskeletleri dolu bölümle aynı yükseklikte (sayfa zıplamaz).
 */
export function BugunEkrani({ pencere = false }: { pencere?: boolean }) {
  const rizalar = useQuery({ queryKey: RIZALAR, queryFn: () => oku("/consents") });
  const ozet = rizalar.data ? esitlemeOzeti(rizalar.data) : null;
  const basarisiz = ozet ? basarisizMetni(ozet) : null;

  return (
    <>
      <div className={s.ustBaslik}>
        {/* 760 px üstünde menü sayfayı zaten gösteriyor: başlık yalnız ekran okuyucu için (mock). */}
        <h1 className={`baslik1 ${s.sayfaBasligi}`}>Bugün</h1>
        {/* Dar ekranda üst menüde yer yok: son eşitleme başlığın altında (mock). Başarısız banka gizlenmez. */}
        {ozet && ozet.baglanti === "var" && (
          <p className={s.mobilEsitleme}>
            {sonEsitlemeMetni(ozet)}
            {basarisiz && ` · ${basarisiz}`}
          </p>
        )}
      </div>
      {rizalar.isPending ? (
        <BugunIskeleti />
      ) : rizalar.isError ? (
        <HataHal metin={rizalar.error.baslik} tekrar={() => void rizalar.refetch()} />
      ) : ozet!.baglanti === "yok" ? (
        <BankaBaglaKarti />
      ) : ozet!.baglanti === "kapali" ? (
        <Kutu aria-labelledby="kapali-baslik">
          <h2 id="kapali-baslik" className="baslik2">
            Banka bağlantıların kapandı
          </h2>
          <p className="ikincil" style={{ margin: "0 0 16px" }}>
            Bankanda verdiğin izin bitti ya da kapatıldı; yeni hareketlerini göremiyoruz. Yeniden bağlayınca güncellenir.
          </p>
          <DugmeBag href="/banka">Yeniden bağla</DugmeBag>
        </Kutu>
      ) : ozet!.hepsiIlkYuklemede ? (
        <Kutu tur="yumusak" aria-live="polite">
          <h2 className="baslik2">Hareketlerin bankadan geliyor</h2>
          <p className="ikincil" style={{ margin: 0 }}>
            {ozet!.ilkYukleme.join(", ")} için son 12 ayın hareketleri alınıyor. Birkaç dakika sürebilir; bitince bu sayfa
            kendiliğinden dolar.
          </p>
        </Kutu>
      ) : (
        <>
          {ozet!.ilkYukleme.length > 0 && (
            <p className={s.bilgiSerit} aria-live="polite">
              {ozet!.ilkYukleme.join(", ")} için hareketler hâlâ geliyor; sayılar birazdan güncellenebilir.
            </p>
          )}
          <BugunIcerik />
          {pencere && <LimitPenceresi />}
        </>
      )}
    </>
  );
}

function BugunIcerik() {
  const mobil = useDar();
  const genel = useQuery({ queryKey: GENEL, queryFn: () => oku("/overview") });
  const limit = useQuery({ queryKey: LIMIT, queryFn: () => oku("/safe-to-spend") });
  const hareketler = useQuery({ queryKey: SON_HAREKETLER, queryFn: () => oku("/transactions", { limit: 6 }) });
  const uyarilar = useQuery({ queryKey: ACIK_UYARILAR, queryFn: () => oku("/alerts") });

  return (
    <div className={s.izgara}>
      <section className={s.alanLimit} aria-label="Günlük limit">
        {/* TL vadesiz hesap yoksa backend /overview'da dailyLimit'i null verir; /overview hata verirse limit yine gösterilir. */}
        <Bolum
          sorgu={limit.isError ? limit : limit.isPending || genel.isPending ? "yukleniyor" : "tamam"}
          iskelet={s.iskeletLimit}
          hata="Günlük limit alınamadı."
        >
          {genel.data?.dailyLimit === null ? (
            <div className={s.limit} data-hal="hesapYok">
              <p className={s.buyukMetin}>Günlük limit için TL hesabın yok</p>
              <p className={s.cumle}>Günlük limit TL vadesiz hesaplarından hesaplanır; bağlı bankalarında TL vadesiz hesap bulunamadı.</p>
            </div>
          ) : (
            limit.data && <LimitBolumu limit={limit.data} />
          )}
        </Bolum>
      </section>

      <section className={s.alanOzet} aria-label="Özet">
        <Bolum sorgu={genel.isPending ? "yukleniyor" : genel.isError ? genel : "tamam"} iskelet={s.iskeletOzet} hata="Nakit, kart borcu ve KMH alınamadı.">
          {genel.data && <OzetUclu genel={genel.data} />}
        </Bolum>
      </section>

      <section className={s.alanCizgi} aria-label="Ödemeler">
        <CizgiBolumu limitSorgusu={limit} mobil={mobil} />
      </section>

      <section className={s.alanHareket} aria-labelledby="son-hareketler">
        <div className={s.bolumBaslik}>
          <h2 id="son-hareketler" className="baslik2">
            Son hareketler
          </h2>
          <Link href="/hareketler" className="bag-yalin">
            Tümü
          </Link>
        </div>
        <Bolum
          sorgu={hareketler.isPending ? "yukleniyor" : hareketler.isError ? hareketler : "tamam"}
          iskelet={s.iskeletHareket}
          hata="Son hareketler alınamadı."
        >
          {hareketler.data && <SonHareketler satirlar={hareketler.data.items.slice(0, 6)} />}
        </Bolum>
      </section>

      <section className={s.alanUyari} aria-labelledby="bugun-uyarilar">
        <h2 id="bugun-uyarilar" className={`baslik2 ${s.uyariBaslik}`}>
          {uyarilar.data?.some((u) => !u.resolvedAt && (u.severity === "critical" || u.severity === "warning"))
            ? "Şimdi ilgilen"
            : "Uyarılar"}
        </h2>
        <Bolum sorgu={uyarilar.isPending ? "yukleniyor" : uyarilar.isError ? uyarilar : "tamam"} iskelet={s.iskeletUyari} hata="Uyarılar alınamadı.">
          {uyarilar.data && <UyariOzeti uyarilar={uyarilar.data} mobil={mobil} />}
        </Bolum>
      </section>
    </div>
  );
}

type Sorgu = { error: ApiHatasi | null; refetch: () => unknown };

/** Bölümün yükleniyor/hata/dolu hâli; iskelet dolu bölümle aynı yükseklikte (CSS sınıfı). Hata metni bölüme özel. */
function Bolum({
  sorgu,
  iskelet,
  hata,
  children,
}: {
  sorgu: "yukleniyor" | "tamam" | Sorgu;
  iskelet: string | undefined;
  hata: string;
  children: React.ReactNode;
}) {
  if (sorgu === "yukleniyor")
    return (
      <div className={`${s.iskelet} ${iskelet ?? ""}`} role="status" aria-live="polite" data-iskelet="">
        <span className="gorunmez">Yükleniyor</span>
      </div>
    );
  if (sorgu !== "tamam")
    return (
      <div className={s.bolumHata} role="alert" data-bolum-hata="">
        <p>{hata}</p>
        <button type="button" className={s.tekrar} onClick={() => void sorgu.refetch()}>
          Tekrar dene
        </button>
      </div>
    );
  return <>{children}</>;
}

/** Para çizgisi: /obligations (maaştan önceki son güne kadar), gelir /forecast'tan, mobilde geçmiş /transactions'tan. */
function CizgiBolumu({
  limitSorgusu,
  mobil,
}: {
  limitSorgusu: UseQueryResult<GunlukLimit>;
  mobil: boolean;
}) {
  const l = limitSorgusu.data;
  const ufuk = l ? yukumlulukGunu(l) : 0;
  const tg = l ? tahminGunu(l) : 30;
  const yuk = useQuery({ queryKey: yukumlulukAnahtari(ufuk), queryFn: () => oku("/obligations", { days: ufuk }), enabled: !!l });
  const tahmin = useQuery({ queryKey: tahminAnahtari(tg), queryFn: () => oku("/forecast", { days: tg }), enabled: !!l });

  // Ödeme yoksa çizgi çizilmez (yalnız Bugün ve gelir noktası boş görünüyordu); başlık tek satır "… bilinen ödeme yok."
  const bos = yuk.data?.items.length === 0;
  const bugun = yuk.data?.from ?? null;
  const bit = l && bugun ? (cizgiKesik(l) ? yuk.data!.to : l.until) : null;
  const gecmisBasla = bugun && bit ? gunEkle(bugun, -gunFarki(bugun, bit)) : null;
  const gecmis = useQuery({
    queryKey: gecmisAnahtari(gecmisBasla ?? "", bugun ?? ""),
    queryFn: () => gecmisOku(gecmisBasla!, bugun!),
    enabled: mobil && !bos && !!gecmisBasla && !!bugun,
  });

  const sorgu: "yukleniyor" | "tamam" | Sorgu = limitSorgusu.isError
    ? limitSorgusu
    : !l || yuk.isPending
      ? "yukleniyor"
      : yuk.isError
        ? yuk
        : "tamam";

  let olaylar: CizgiOlayi[] = [];
  if (yuk.data && bugun && bit) {
    olaylar = yuk.data.items.map(yukumlulukOlayi);
    const gelirler = (tahmin.data?.events ?? []).filter((e) => e.kind === "income" && e.date >= bugun && e.date <= bit);
    olaylar.push(...gelirler.map(gelirOlayi));
    if (mobil && gecmis.data) olaylar.push(...gecmis.data.filter((h) => gecmisOlayi(h).gun < bugun).map(gecmisOlayi));
  }

  return (
    <>
      <p className={s.cizgiBasligi} data-cizgi-basligi="">
        {l && yuk.data ? cizgiBasligi(l, yuk.data.totalKnown, yuk.data.items.length) : " "}
      </p>
      <Bolum sorgu={sorgu} iskelet={s.iskeletCizgi} hata="Yaklaşan ödemeler alınamadı.">
        {bugun && bit && !bos && (
          <>
            <ParaCizgisi
              olaylar={olaylar}
              basla={mobil ? gecmisBasla! : bugun}
              bit={bit}
              bugun={bugun}
              mobil={mobil}
            />
            {tahmin.isError && <p className={s.cizgiNot}>Gelir bilgisi şu an alınamadı; çizgide yalnız ödemeler var.</p>}
            {mobil && gecmis.isError && <p className={s.cizgiNot}>Geçmiş ödemeler şu an alınamadı.</p>}
          </>
        )}
      </Bolum>
    </>
  );
}

/** Düzenli kaleme bağlı geçmiş hareketler (sayfalı; /transactions'ta bu süzgeç yok, istemcide seçilir). */
async function gecmisOku(basla: string, bit: string): Promise<Hareket[]> {
  const sonuc: Hareket[] = [];
  let imlec: string | undefined;
  for (let i = 0; i < GECMIS_SAYFA_SINIRI; i++) {
    const sayfa = await oku("/transactions", { from: basla, to: bit, limit: 200, ...(imlec ? { cursor: imlec } : {}) });
    // Kendi hesapları arası düzenli aktarım (D19) geçmiş ödeme sayılmaz: para kendi hesabına gidiyor (eski davranış).
    sonuc.push(...sayfa.items.filter((h) => h.recurringItemId && h.category?.slug !== "kendi-hesaplari-arasi"));
    if (!sayfa.nextCursor) break;
    imlec = sayfa.nextCursor;
  }
  return sonuc;
}

function BugunIskeleti() {
  return (
    <div className={s.izgara} role="status" aria-live="polite" data-iskelet="">
      <span className="gorunmez">Yükleniyor</span>
      {(
        [
          [s.alanLimit, s.iskeletLimit],
          [s.alanOzet, s.iskeletOzet],
          [s.alanCizgi, s.iskeletCizgi],
          [s.alanHareket, s.iskeletHareket],
          [s.alanUyari, s.iskeletUyari],
        ] as const
      ).map(([alan, boy]) => (
        <div key={alan} className={alan}>
          <div className={`${s.iskelet} ${boy}`} />
        </div>
      ))}
    </div>
  );
}
