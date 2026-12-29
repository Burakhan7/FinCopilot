"use client";
import { type Filtre, aySecenekleri, filtreBos } from "@/lib/hareketler";
import { Yakinda } from "../Yakinda";
import { useBugun, useKaynakAdi, useKategoriler } from "./veri";
import s from "./Hareketler.module.css";

/**
 * Görünür filtre çipleri (mobilde de): ay, Kategorisiz, Tahmini, hesap/kart, kategori. Seçimler adrese yazılır.
 * Bekleyen ve Transferler backend'de liste filtresi olmadığı için "Yakında" (tıklanmaz).
 */
export function Filtreler({ filtre, degistir }: { filtre: Filtre; degistir: (f: Filtre) => void }) {
  const bugun = useBugun();
  const { duz } = useKategoriler();
  const { hesaplar, kartlar } = useKaynakAdi();
  const ay = bugun ? aySecenekleri(bugun, filtre) : null;
  const kaynak = filtre.hesap ? `h:${filtre.hesap}` : filtre.kart ? `k:${filtre.kart}` : "";
  // Adresteki kategori listede yoksa (eski adres) seçenek olarak yine görünür.
  const kategoriVar = filtre.kategori === undefined || !duz || duz.some((k) => k.id === filtre.kategori);

  return (
    <div className={s.cipler} role="group" aria-label="Filtreler">
      <label className={[s.cip, s.secim, ay?.secili && s.secili].filter(Boolean).join(" ")}>
        <span className="gorunmez">Ay</span>
        <select
          value={ay?.secili ?? ""}
          onChange={(e) => {
            const sec = ay?.secenekler.find((x) => x.deger === e.target.value);
            degistir({ ...filtre, bas: sec?.bas, bit: sec?.bit });
          }}
        >
          {(ay?.secenekler ?? [{ deger: "", etiket: "Tüm aylar" }]).map((x) => (
            <option key={x.deger} value={x.deger}>
              {x.etiket}
            </option>
          ))}
        </select>
      </label>
      <button
        type="button"
        className={[s.cip, filtre.kategorisiz && s.secili].filter(Boolean).join(" ")}
        aria-pressed={!!filtre.kategorisiz}
        onClick={() => degistir({ ...filtre, kategorisiz: !filtre.kategorisiz || undefined, kategori: undefined })}
      >
        Kategorisiz
      </button>
      <button
        type="button"
        className={[s.cip, filtre.tahmini && s.secili].filter(Boolean).join(" ")}
        aria-pressed={!!filtre.tahmini}
        onClick={() => degistir({ ...filtre, tahmini: !filtre.tahmini || undefined })}
      >
        Tahmini
      </button>
      <label className={[s.cip, s.secim, kaynak && s.secili].filter(Boolean).join(" ")}>
        <span className="gorunmez">Hesap ya da kart</span>
        <select
          value={kaynak}
          onChange={(e) => {
            const v = e.target.value;
            degistir({ ...filtre, hesap: v.startsWith("h:") ? v.slice(2) : undefined, kart: v.startsWith("k:") ? v.slice(2) : undefined });
          }}
        >
          <option value="">Tüm hesap ve kartlar</option>
          {kaynak && !hesaplar.some((h) => `h:${h.id}` === kaynak) && !kartlar.some((k) => `k:${k.id}` === kaynak) && (
            <option value={kaynak}>Seçili hesap</option>
          )}
          {hesaplar.length > 0 && (
            <optgroup label="Hesaplar">
              {hesaplar.map((h) => (
                <option key={h.id} value={`h:${h.id}`}>
                  {h.bankName}, {h.name ?? h.hspNoMasked ?? "hesap"}
                </option>
              ))}
            </optgroup>
          )}
          {kartlar.length > 0 && (
            <optgroup label="Kartlar">
              {kartlar.map((k) => (
                <option key={k.id} value={`k:${k.id}`}>
                  {k.bankName}, {k.name ?? "kart"}
                  {k.sonNo ? ` •• ${k.sonNo}` : ""}
                </option>
              ))}
            </optgroup>
          )}
        </select>
      </label>
      <label className={[s.cip, s.secim, filtre.kategori !== undefined && s.secili].filter(Boolean).join(" ")}>
        <span className="gorunmez">Kategori</span>
        <select
          value={filtre.kategori ?? ""}
          onChange={(e) =>
            degistir({ ...filtre, kategori: e.target.value ? +e.target.value : undefined, kategorisiz: undefined })
          }
        >
          <option value="">Tüm kategoriler</option>
          {!kategoriVar && <option value={filtre.kategori}>Seçili kategori</option>}
          {duz?.map((k) => (
            <option key={k.id} value={k.id}>
              {k.ust ? `${k.ust} › ${k.ad}` : k.ad}
            </option>
          ))}
        </select>
      </label>
      <Yakinda satirIci>
        <span className={s.cip}>Bekleyen</span>
        <span className={s.cip}>Transferler</span>
      </Yakinda>
      {!filtreBos(filtre) && (
        <button type="button" className={`${s.temizle} bag-yalin`} onClick={() => degistir({})}>
          Filtreleri temizle
        </button>
      )}
    </div>
  );
}
