"use client";
import { useQuery } from "@tanstack/react-query";
import { useEffect, useRef, useState } from "react";
import { type RecurringItemDto, bankaBaglantilari } from "@/lib/banka";
import { oku } from "@/lib/bankaIstemcisi";
import { sayi } from "@/lib/bicim";
import { GOSTERMELIK } from "@/lib/gostermelik";
import { DugmeBag } from "../Dugme";
import { GirisCercevesi, GirisMesaji } from "../Giris/GirisCercevesi";
import g from "../Giris/Giris.module.css";
import { Ikon } from "../Ikon";
import { Yakinda } from "../Yakinda";
import s from "./Banka.module.css";

export const DUZENLI_ARALIK_MS = 5_000;
export const DUZENLI_SINIR_MS = 2 * 60_000;

/** Maaş günü: düzenli kalemlerdeki maaştan (reddedilmemiş, bitmemiş); yoksa null. */
export function maasGunu(kalemler: readonly RecurringItemDto[]): number | null {
  const m = kalemler.find((k) => k.type === "salary" && k.status !== "rejected" && k.activity !== "inactive");
  if (!m) return null;
  if (m.dayOfMonth) return m.dayOfMonth;
  return m.nextExpectedDate ? Number(m.nextExpectedDate.slice(8, 10)) : null;
}

function sayiMetni(hesap: number, kart: number): string {
  const p = [hesap > 0 && `${hesap} hesap`, kart > 0 && `${kart} kart`].filter(Boolean);
  return p.length ? p.join(" ve ") : "Hesap ya da kart bulunamadı";
}

/**
 * İlk eşitleme: bankanın en yeni bağlantısının lastSync'i (GET /consents 3 sn'de bir). Bitince bulunanlar gerçek
 * veriden: hesap/kart sayısı, maaş günü ve düzenli ödeme sayısı (/recurring; kategorizasyon işi senkrondan sonra
 * çalıştığı için 5 sn'de bir en çok 2 dk aranır, sonra "Plan ekranında görünecek"). Düzenli kalemler kullanıcı
 * düzeyinde ve backend bu bankanın kategorizasyonunun bittiğini söylemiyor: liste ekran açılırken (ilk yükleme sürerken,
 * bu bankanın kalemleri henüz yokken) okunur; zaten doluysa (başka bankadan) dolu olması bulundu sayılmaz, arama
 * süresince tazelenir, sayılar güncellenir. Kullanıcı beklemeden Bugün'e geçebilir.
 */
export function Esitleme({ hhsKod }: { hhsKod: string }) {
  const rizalar = useQuery({
    queryKey: ["consents"],
    queryFn: () => oku("/consents"),
    staleTime: 0,
    // Liste ekranından kalan önbellek (bağlanmadan önceki durum) karar vermez: bu ekranda taze okunur.
    refetchOnMount: "always",
    refetchInterval: (q) => {
      const c = q.state.data ? bankaBaglantilari(q.state.data).get(hhsKod) : undefined;
      const st = c?.lastSync?.kind === "backfill" ? c.lastSync.status : null;
      return st === "succeeded" || st === "revoked" || (c && c.rizaDrm !== "K") ? false : 3_000;
    },
  });
  // Önbellekteki liste (ör. aynı bankanın önceki, kapanmış bağlantısı "succeeded"la) ilk taze okumaya kadar kullanılmaz.
  const taze = rizalar.isFetchedAfterMount ? rizalar.data : undefined;
  const riza = taze ? bankaBaglantilari(taze).get(hhsKod) : undefined;
  const ilk = riza?.lastSync?.kind === "backfill" ? riza.lastSync : null;
  const durum = !riza ? null : ilk?.status ?? "running";
  const bitti = durum === "succeeded";

  const hesaplar = useQuery({ queryKey: ["accounts"], queryFn: () => oku("/accounts"), enabled: bitti, staleTime: 0 });
  const kartlar = useQuery({ queryKey: ["cards"], queryFn: () => oku("/cards"), enabled: bitti, staleTime: 0 });

  // Düzenli kalemler: bitince aranır; bulunana ya da süre dolana kadar.
  const [aramaBitti, setAramaBitti] = useState(false);
  // Ekran açılırken liste doluydu mu (başka bankadan ya da önceki bağlantıdan): o zaman dolu olması "bulundu" demek değil.
  const [oncedenDolu, setOncedenDolu] = useState<boolean | null>(null);
  const baslangic = useRef<number | null>(null);
  const duzenli = useQuery({
    queryKey: ["recurring"],
    queryFn: async () => {
      const d = await oku("/recurring");
      setOncedenDolu((v) => v ?? d.length > 0);
      return d;
    },
    staleTime: 0,
    // Önbellekteki (başka ekrandan kalan) liste karar vermez: ilk taze okuma beklenir.
    refetchOnMount: "always",
    refetchInterval: (q) =>
      !bitti || aramaBitti || (oncedenDolu === false && (q.state.data?.length ?? 0) > 0) ? false : DUZENLI_ARALIK_MS,
  });
  // Eşitleme bitince hemen ara (sonra 5 sn'de bir).
  const { refetch: duzenliOku } = duzenli;
  useEffect(() => {
    if (bitti) void duzenliOku();
  }, [bitti, duzenliOku]);
  useEffect(() => {
    if (!bitti || aramaBitti) return;
    baslangic.current ??= performance.now();
    const kalan = DUZENLI_SINIR_MS - (performance.now() - baslangic.current);
    const z = setTimeout(() => setAramaBitti(true), Math.max(0, kalan));
    return () => clearTimeout(z);
  }, [bitti, aramaBitti]);

  const bankaAdi = riza?.bankName ?? "Bankan";
  const kalemler = (duzenli.isFetchedAfterMount ? duzenli.data : undefined) ?? [];
  const bulundu = kalemler.length > 0;
  const guncelleniyor = bulundu && oncedenDolu === true && !aramaBitti;
  const gun = maasGunu(kalemler);
  const odeme = kalemler.filter((k) => k.direction === "A" && k.status !== "rejected" && k.activity !== "inactive").length;
  const araniyor = bitti && !bulundu && !aramaBitti;

  if (rizalar.isSuccess && rizalar.isFetchedAfterMount && !rizalar.isFetching && (!riza || riza.rizaDrm !== "K"))
    return (
      <GirisCercevesi baslik="Bu banka bağlı değil" alt="Bağlantı tamamlanmamış görünüyor." geri={{ href: "/banka", metin: "Bankalar" }}>
        <div className={g.eylem}>
          <DugmeBag href="/banka" genis>
            Bankalara dön
          </DugmeBag>
        </div>
      </GirisCercevesi>
    );

  const alt =
    durum === "failed"
      ? `${bankaAdi} bağlandı ama hareketler şu an alınamadı; birazdan kendiliğinden yeniden denenecek.`
      : durum === "quota"
        ? `${bankaAdi} bağlandı. Bankanın günlük sorgu sınırı doldu; hareketler sonraki uygun saatte gelecek.`
        : durum === "revoked"
          ? `${bankaAdi} bağlantısı bankada kapatıldı; hareketler alınamadı.`
          : bitti
            ? `${bankaAdi} bağlandı. Son 12 ayın hareketleri geldi.`
            : `${bankaAdi} bağlandı. Son 12 ay çekiliyor; bu sırada uygulamayı kullanabilirsin.`;

  return (
    <GirisCercevesi baslik={bitti ? "Hareketlerin geldi" : "Hareketlerin geliyor"} alt={alt}>
      {durum === "failed" || durum === "quota" || durum === "revoked" ? (
        <GirisMesaji tur={durum === "revoked" ? "hata" : "bilgi"}>
          {durum === "revoked" ? "Yeniden bağlamak için bankalara dön." : "Bu ekranı kapatabilirsin; hazır olunca Bugün'de görünür."}
        </GirisMesaji>
      ) : (
        <>
          <div
            className={[s.ilerleme, bitti && s.bitti].filter(Boolean).join(" ")}
            role="progressbar"
            aria-label="İlk eşitleme"
            aria-valuetext={bitti ? "Tamamlandı" : "Sürüyor"}
          >
            <i />
          </div>
          {/* Örnek sayaç (S2) yalnız eşitleme sürerken; bitince "hazırlanıyor" yanlış olur. */}
          {!bitti && (
            <div className={s.sayac}>
              <Yakinda aciklama="Hareket sayacı yakında" satirIci>
                <p className={s.sayacYazi}>
                  {sayi(GOSTERMELIK.hareketSayaci.islenen)} / {sayi(GOSTERMELIK.hareketSayaci.toplam)} hareket, kategoriler hazırlanıyor
                </p>
              </Yakinda>
            </div>
          )}
        </>
      )}
      <section className={s.panel} aria-labelledby="bulunan-baslik" aria-live="polite">
        <h2 id="bulunan-baslik" className={s.panelBaslik}>
          Şimdiye kadar bulunanlar
        </h2>
        {!bitti ? (
          <div className={s.madde}>
            <Ikon ad="saat" />
            <span className={s.ikincil}>Hesapların ve kartların aranıyor</span>
          </div>
        ) : (
          <>
            <div className={s.madde}>
              <Ikon ad="tamam" />
              <span>
                {hesaplar.data && kartlar.data
                  ? sayiMetni(
                      hesaplar.data.filter((h) => h.hhsKod === hhsKod).length,
                      kartlar.data.filter((k) => k.hhsKod === hhsKod).length,
                    )
                  : "Hesapların sayılıyor"}
              </span>
            </div>
            {araniyor ? (
              <>
                <div className={s.madde}>
                  <Ikon ad="saat" />
                  <span className={s.ikincil}>Maaş günün ve düzenli ödemeler aranıyor</span>
                </div>
                <div className={s.iskelet} style={{ width: "80%" }} aria-hidden="true" />
                <div className={s.iskelet} style={{ width: "55%" }} aria-hidden="true" />
              </>
            ) : bulundu ? (
              <>
                <div className={s.madde}>
                  <Ikon ad={gun ? "tamam" : "saat"} />
                  <span className={gun ? undefined : s.ikincil}>
                    {gun ? `Maaş günün: her ayın ${gun}'${gunEki(gun)}` : "Maaş günü bulunamadı"}
                  </span>
                </div>
                <div className={s.madde}>
                  <Ikon ad="tamam" />
                  <span>{odeme > 0 ? `${odeme} düzenli ödeme` : "Düzenli ödeme bulunamadı"}</span>
                </div>
                {guncelleniyor && (
                  <div className={s.madde}>
                    <Ikon ad="saat" />
                    <span className={s.ikincil}>Bu bankadaki düzenli ödemeler de aranıyor; sayılar güncellenebilir</span>
                  </div>
                )}
              </>
            ) : (
              <div className={s.madde}>
                <Ikon ad="saat" />
                <span className={s.ikincil}>Maaş günü ve düzenli ödemeler hazır olunca Plan ekranında görünecek</span>
              </div>
            )}
          </>
        )}
      </section>
      <div className={g.eylem}>
        <DugmeBag href={durum === "revoked" ? "/banka" : "/"} genis>
          {durum === "revoked" ? "Bankalara dön" : "Bugün'e geç"}
        </DugmeBag>
      </div>
    </GirisCercevesi>
  );
}

/** "15'i", "1'i", "3'ü", "6'sı", "9'u", "10'u" (tr). */
export function gunEki(n: number): string {
  const son = n % 10;
  const onlar = Math.floor(n / 10) % 10;
  if (son === 0) return ["", "u", "si", "u"][onlar] ?? "u";
  return ["", "i", "si", "ü", "ü", "i", "sı", "si", "i", "u"][son]!;
}
