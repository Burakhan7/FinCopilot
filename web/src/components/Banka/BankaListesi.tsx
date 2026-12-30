"use client";
import { useQuery } from "@tanstack/react-query";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { type BekleyenBaglanti, IZIN_GUN, bankaBaglantilari, bankaDurumu, iptalMetni } from "@/lib/banka";
import { bankaSayfasinaGit, oku } from "@/lib/bankaIstemcisi";
import { tarih } from "@/lib/bicim";
import { Dugme } from "../Dugme";
import { Etiket } from "../Etiket";
import { GirisMesaji } from "../Giris/GirisCercevesi";
import g from "../Giris/Giris.module.css";
import { HataHal, Iskelet } from "../Hal";
import { Ikon } from "../Ikon";
import s from "./Banka.module.css";
import { useBaslat } from "./useBaslat";

/** Bağlanmadan önce neyin görüleceği (mock.html banka-sec güven paneli). */
export function GuvenPaneli({ bitis }: { bitis: string }) {
  return (
    <section className={s.panel} aria-labelledby="guven-baslik">
      <h2 id="guven-baslik" className={s.panelBaslik}>
        Neyi göreceğiz?
      </h2>
      <div className={s.madde}>
        <Ikon ad="tamam" />
        <span>
          <b>Hesaplar ve bakiyeler</b>
          <span>Ne kadar paran olduğunu göstermek için</span>
        </span>
      </div>
      <div className={s.madde}>
        <Ikon ad="tamam" />
        <span>
          <b>Son 12 ayın hareketleri</b>
          <span>Kategori, abonelik ve maaş gününü bulmak için</span>
        </span>
      </div>
      <div className={s.madde}>
        <Ikon ad="tamam" />
        <span>
          <b>Kredi kartı ekstre ve taksitleri</b>
          <span>Son ödeme ve faiz uyarıları için</span>
        </span>
      </div>
      <div className={`${s.madde} ${s.olumsuz}`}>
        <Ikon ad="yok" />
        <span>
          <b>Para gönderemeyiz, ödeme yapamayız</b>
          <span>İzin yalnızca okuma içindir</span>
        </span>
      </div>
      <p className={s.kucuk}>
        İzin 6 ay geçerli (bugün bağlarsan {bitis} tarihine kadar). İstediğin an Hesap ekranından kaldırırsın.
      </p>
    </section>
  );
}

/** Bugünden IZIN_GUN gün sonrası (backend'in erisimIzniSonTrh'si ile aynı hesap). */
export function izinBitisi(bugunIso: string): string {
  return tarih(new Date(Date.parse(bugunIso) + IZIN_GUN * 86_400_000), "gunAyYil");
}

/**
 * Banka listesi: her bankanın en yeni bağlantısı karar verir. K "Bağlı"; B/Y "Onay bekliyor" (bu tarayıcıda başlatılan
 * bekleyen bağlantı varsa "Devam et", her zaman "Baştan başla"); diğerleri "Bağla". Logo yok, genel banka simgesi.
 */
export function BankaListesi({
  bekleyen,
  ilk,
  sureDoldu,
  bugun,
}: {
  bekleyen: BekleyenBaglanti | null;
  ilk: boolean;
  sureDoldu: boolean;
  bugun: string;
}) {
  const router = useRouter();
  const bankalar = useQuery({ queryKey: ["banks"], queryFn: () => oku("/banks") });
  const rizalar = useQuery({ queryKey: ["consents"], queryFn: () => oku("/consents"), staleTime: 0 });
  const me = useQuery({ queryKey: ["me"], queryFn: () => oku("/me") });
  const { baslat, hata, ucusta } = useBaslat();

  const bagla = (hhsKod: string) => {
    // Kimlik numarası bir kez sorulur; /me okunamadıysa backend tckn_required ile söyler.
    if (me.data && !me.data.hasTckn) router.push(`/banka/kimlik/${encodeURIComponent(hhsKod)}`);
    else void baslat(hhsKod);
  };
  const devam = (yontem: "A" | "Y") => {
    if (yontem === "Y") bankaSayfasinaGit();
    else router.push("/banka/onay");
  };

  if (bankalar.isPending || rizalar.isPending) return <Iskelet satir={4} etiket="Bankalar yükleniyor" />;
  if (bankalar.isError || rizalar.isError)
    return (
      <HataHal
        metin="Banka listesi alınamadı."
        tekrar={() => {
          void bankalar.refetch();
          void rizalar.refetch();
        }}
      />
    );

  const son = bankaBaglantilari(rizalar.data);
  return (
    <>
      {sureDoldu && <GirisMesaji tur="bilgi">Bağlantı isteğinin süresi doldu. Bankanı yeniden seç.</GirisMesaji>}
      {hata && (
        <GirisMesaji tur="hata">
          {hata.tur === "mesaj" || hata.tur === "tekrar" || hata.tur === "yeniden" ? hata.metin : "Bir şeyler ters gitti."}
        </GirisMesaji>
      )}
      <ul className={s.liste} aria-label="Bankalar">
        {bankalar.data.map((b) => {
          const r = son.get(b.hhsKod);
          const d = bankaDurumu(r);
          const buTarayicida = bekleyen?.hhsKod === b.hhsKod;
          const kapali = r && (r.rizaDrm === "I" || r.rizaDrm === "S") && r.rizaIptDtyKod !== "01" ? r : null;
          return (
            <li
              key={b.hhsKod}
              className={[s.banka, d === "bekliyor" && buTarayicida && s.ikiEylem].filter(Boolean).join(" ")}
              data-banka={b.hhsKod}
            >
              <span className={s.simge} aria-hidden="true">
                <Ikon ad="banka" />
              </span>
              <span className={s.ad}>{b.name}</span>
              <span className={s.durum}>
                {d === "bagli" && r?.erisimIzniSonTrh
                  ? `İzin ${tarih(r.erisimIzniSonTrh, "gunAyYil")} tarihine kadar`
                  : d === "bekliyor"
                    ? "Onay bekliyor"
                    : kapali
                      ? iptalMetni(kapali)
                      : "Hesap ve kartlar"}
                {kapali?.rizaIptDtyKod === "08" && (
                  <>
                    {" "}
                    <Link href="/banka/kimlik-duzelt" className={g.bag}>
                      Kimlik numaramı düzelt
                    </Link>
                  </>
                )}
              </span>
              <span className={s.eylem}>
                {d === "bagli" ? (
                  <Etiket tur="mavi">Bağlı</Etiket>
                ) : d === "bekliyor" ? (
                  <>
                    {buTarayicida && (
                      <Dugme boyut="kucuk" onClick={() => devam(bekleyen.yontem)} disabled={ucusta !== null}>
                        Devam et
                      </Dugme>
                    )}
                    <Dugme
                      boyut="kucuk"
                      tur="cerceveli"
                      onClick={() => bagla(b.hhsKod)}
                      yukleniyor={ucusta === b.hhsKod}
                      disabled={ucusta !== null}
                    >
                      Baştan başla
                    </Dugme>
                  </>
                ) : (
                  <Dugme boyut="kucuk" onClick={() => bagla(b.hhsKod)} yukleniyor={ucusta === b.hhsKod} disabled={ucusta !== null}>
                    Bağla
                  </Dugme>
                )}
              </span>
            </li>
          );
        })}
      </ul>
      <GuvenPaneli bitis={izinBitisi(bugun)} />
      {ilk && (
        <div className={`${g.eylem} ${g.ortala}`}>
          <Link href="/" className={g.bag}>
            Şimdilik geç
          </Link>
        </div>
      )}
    </>
  );
}
