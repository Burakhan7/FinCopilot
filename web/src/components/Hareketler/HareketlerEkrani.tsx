"use client";
import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { useCallback, useEffect, useMemo, useState } from "react";
import { ARAMA_BEKLEME_MS, ARAMA_EN_AZ, ARAMA_EN_COK, type Filtre, filtreOku, filtreYaz } from "@/lib/hareketler";
import { BaglantiKapisi } from "../BaglantiKapisi";
import { Ikon } from "../Ikon";
import { AyOzeti } from "./AyOzeti";
import { DuzeltmeSaglayici } from "./Baglam";
import { Filtreler } from "./Filtreler";
import { HareketListesi } from "./HareketListesi";
import s from "./Hareketler.module.css";

/**
 * Hareketler (/hareketler): sol liste, sağda (geniş ekranda) bu ayın dağılımı. Yerleşimde durur: ayrıntı ve kategori
 * pencereleri (children) açılıp kapanınca liste, yüklenen sayfalar ve kaydırma yerinde kalır. Filtreler adreste,
 * arama metni yalnız bellekte (adrese, depolamaya yazılmaz).
 */
export function HareketlerEkrani({ children }: { children: React.ReactNode }) {
  const router = useRouter();
  const params = useSearchParams();
  const filtre = useMemo(() => filtreOku(params), [params]);
  const [yazilan, setYazilan] = useState("");
  const [aranan, setAranan] = useState("");

  useEffect(() => {
    const t = setTimeout(() => setAranan(yazilan), ARAMA_BEKLEME_MS);
    return () => clearTimeout(t);
  }, [yazilan]);

  const degistir = useCallback(
    (f: Filtre) => router.replace(`/hareketler${filtreYaz(f)}`, { scroll: false }),
    [router],
  );
  const temizle = useCallback(() => {
    setYazilan("");
    setAranan("");
    degistir({});
  }, [degistir]);

  const kisa = yazilan.trim().length > 0 && yazilan.trim().length < ARAMA_EN_AZ;

  return (
    <DuzeltmeSaglayici>
      <h1 className={`baslik1 ${s.sayfaBasligi}`}>Hareketler</h1>
      <Bolumler aktif="liste" />
      <BaglantiKapisi beklemeMetni="Hareketlerin gelince burada listelenir.">
      <div className={s.izgara}>
        <section className={s.sol} aria-label="Hareket listesi">
          <div className={s.arama}>
            <Ikon ad="ara" />
            <input
              type="search"
              value={yazilan}
              onChange={(e) => setYazilan(e.target.value)}
              maxLength={ARAMA_EN_COK}
              placeholder="İşyeri ya da açıklama"
              aria-label="Hareketlerde ara: işyeri ya da açıklama"
              aria-describedby={kisa ? "arama-ipucu" : undefined}
              autoComplete="off"
              spellCheck={false}
            />
          </div>
          {kisa && (
            <p id="arama-ipucu" className={s.ipucu}>
              Aramak için en az {ARAMA_EN_AZ} karakter yaz.
            </p>
          )}
          <Filtreler filtre={filtre} degistir={degistir} />
          <HareketListesi filtre={filtre} aranan={aranan} temizle={temizle} />
        </section>
        <aside className={s.sag} aria-label="Bu ayın harcama özeti">
          <AyOzeti />
        </aside>
      </div>
      </BaglantiKapisi>
      {children}
    </DuzeltmeSaglayici>
  );
}

/** Liste / Dağılım geçişi (dar ekranda; geniş ekranda dağılım sağ panelde). */
export function Bolumler({ aktif, her }: { aktif: "liste" | "dagilim"; her?: boolean }) {
  return (
    <nav className={[s.bolumler, her && s.herZaman].filter(Boolean).join(" ")} aria-label="Hareketler bölümleri">
      <Link href="/hareketler" aria-current={aktif === "liste" ? "page" : undefined}>
        Liste
      </Link>
      <Link href="/hareketler/dagilim" aria-current={aktif === "dagilim" ? "page" : undefined}>
        Dağılım
      </Link>
    </nav>
  );
}
