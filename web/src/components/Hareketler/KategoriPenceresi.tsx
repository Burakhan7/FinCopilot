"use client";
import { useRouter, useSearchParams } from "next/navigation";
import { useId, useMemo, useState } from "react";
import { tarih, tutar } from "@/lib/bicim";
import { apiHatasiMi } from "@/lib/hata";
import { type Hareket, type HareketTuru, type KategoriSecenegi, hareketYonu, kategoriAra, yoneUygunlar } from "@/lib/hareketler";
import { Dugme } from "../Dugme";
import { HataHal, Iskelet } from "../Hal";
import { Pencere } from "../Pencere";
import { useSonDuzeltme } from "./Baglam";
import { kapandi } from "./gecis";
import { useKapat } from "./HareketPenceresi";
import { kategoriRef, useHareket, useKategoriDuzelt, useKategoriler } from "./veri";
import s from "./Hareketler.module.css";

type Durum = { tur: "bos" } | { tur: "kaydediyor" } | { tur: "kuralYok" } | { tur: "yok" } | { tur: "hata"; metin: string };

/**
 * Kategori seç (/hareketler/{kind}/{id}/kategori): yalnız kullanıcı açınca (D10: soru yok, öneri yok). Seçenekler
 * satırın yönüne göre; "Bu işyerinin hepsine uygula" kapalı başlar. Kayıt iyimser: satır hemen değişir, hata olursa
 * geri döner. Kaydedince ayrıntıya dönülür ("Kaydedildi, N hareket daha güncellendi").
 */
export function KategoriPenceresi({ kind, id }: { kind: HareketTuru; id: string }) {
  const router = useRouter();
  const p = useSearchParams().toString();
  const ek = p ? `?${p}` : "";
  const yol = `/hareketler/${kind}/${id}/kategori`;
  const ayrinti = `/hareketler/${kind}/${id}`;
  const kapat = useKapat(yol, `${ayrinti}${ek}`);
  const h = useHareket(kind, id);
  const { agac, duz, sorgu } = useKategoriler();
  const duzelt = useKategoriDuzelt();
  const { bildir } = useSonDuzeltme();
  const formId = useId();

  // undefined: kullanıcı henüz seçmedi (satırın kategorisi seçili görünür).
  const [secim, setSecim] = useState<number | null | undefined>(undefined);
  const [hepsine, setHepsine] = useState(false);
  const [durum, setDurum] = useState<Durum>({ tur: "bos" });
  const satir = h.data;
  const secili = secim === undefined ? (satir?.category?.id ?? null) : secim;
  const degisti = !!satir && secili !== null && (secili !== satir.category?.id || hepsine);

  const kaydet = async (tumu: boolean) => {
    if (!satir || !agac || secili === null) return;
    const ref = kategoriRef(agac, secili);
    if (!ref) return;
    setDurum({ tur: "kaydediyor" });
    const r = await duzelt(satir, ref, tumu);
    if (r.tamam) {
      bildir({ kind, id, updated: r.updated });
      kapat();
      return;
    }
    if (r.kod === "no_rule_key") setDurum({ tur: "kuralYok" });
    else if (r.kod === "transaction_not_found") setDurum({ tur: "yok" });
    else setDurum({ tur: "hata", metin: r.hata.baslik });
  };

  const listeye = () => {
    kapandi(yol);
    kapandi(ayrinti);
    router.replace(`/hareketler${ek}`, { scroll: false });
  };

  const hazir = satir && agac && duz && durum.tur !== "yok";
  return (
    <Pencere
      acik
      kapat={kapat}
      baslik={satir ? satir.title : "Kategori seç"}
      eylemler={
        durum.tur === "yok" ? (
          <Dugme genis onClick={listeye}>
            Listeye dön
          </Dugme>
        ) : hazir ? (
          // Sabit alt bölüm: liste ne kadar uzun olursa olsun "hepsine uygula" ve sonuç mesajı düğmenin hemen üstünde.
          <div className={s.kategoriEylem}>
            <Hepsine
              hepsine={hepsine}
              degis={(v) => {
                setHepsine(v);
                if (durum.tur !== "kaydediyor") setDurum({ tur: "bos" });
              }}
            />
            {durum.tur === "kuralYok" && (
              <div className={s.kategoriSonuc} role="alert">
                <p>Bu hareketin işyeri ya da açıklaması belli olmadığı için hepsine uygulanamıyor.</p>
                <Dugme
                  tur="cerceveli"
                  onClick={() => {
                    setHepsine(false);
                    void kaydet(false);
                  }}
                >
                  Yalnız bu harekete uygula
                </Dugme>
              </div>
            )}
            {durum.tur === "hata" && (
              <p className={s.kategoriHata} role="alert">
                {durum.metin}
              </p>
            )}
            <Dugme type="submit" form={formId} genis disabled={!degisti} yukleniyor={durum.tur === "kaydediyor"}>
              Kategoriyi kaydet
            </Dugme>
          </div>
        ) : undefined
      }
    >
      {durum.tur === "yok" ? (
        <p role="alert">Bu hareket artık yok; liste yenilendi.</p>
      ) : hazir ? (
        <Secim
          formId={formId}
          h={satir}
          secenekler={duz}
          secili={secili}
          sec={(k) => {
            setSecim(k);
            if (durum.tur !== "kaydediyor") setDurum({ tur: "bos" });
          }}
          gonder={() => void kaydet(hepsine)}
        />
      ) : h.isError || sorgu.isError ? (
        apiHatasiMi(h.error) && h.error.durum === 404 ? (
          <p className="ikincil">Bu hareket artık yok ya da listede gösterilmiyor.</p>
        ) : (
          <HataHal baslik="Kategoriler alınamadı." metin={(h.error ?? sorgu.error)?.baslik} tekrar={() => void (h.isError ? h.refetch() : sorgu.refetch())} />
        )
      ) : (
        <Iskelet satir={6} etiket="Kategoriler yükleniyor" />
      )}
    </Pencere>
  );
}

function Secim({
  formId,
  h,
  secenekler,
  secili,
  sec,
  gonder,
}: {
  formId: string;
  h: Hareket;
  secenekler: KategoriSecenegi[];
  secili: number | null;
  sec: (id: number) => void;
  gonder: () => void;
}) {
  const [ara, setAra] = useState("");
  const uygun = useMemo(() => yoneUygunlar(secenekler, hareketYonu(h)), [secenekler, h]);
  const gorunen = useMemo(() => kategoriAra(uygun, ara), [uygun, ara]);
  const grupAdi = useId();

  return (
    <form
      id={formId}
      className={s.kategoriFormu}
      onSubmit={(e) => {
        e.preventDefault();
        gonder();
      }}
    >
      <p className="ikincil">
        {tutar(h.amount, { yon: h.direction, paraBirimi: h.currency })}, {tarih(h.occurredAt, "gunAy")} · şu an{" "}
        {h.category?.name ?? "Kategorisiz"}
      </p>
      <label className={s.kategoriAra}>
        <span className="gorunmez">Kategori ara</span>
        <input type="search" value={ara} onChange={(e) => setAra(e.target.value)} placeholder="Kategori ara" autoComplete="off" />
      </label>
      <fieldset className={s.secenekler}>
        <legend className="gorunmez">Kategori</legend>
        {gorunen.length === 0 && <p className="ikincil">Bu adla kategori yok.</p>}
        {gorunen.map((k) => (
          <label key={k.id} className={[s.secenek, k.ust && s.altSecenek, secili === k.id && s.seciliSecenek].filter(Boolean).join(" ")}>
            <input type="radio" name={grupAdi} value={k.id} checked={secili === k.id} onChange={() => sec(k.id)} />
            <span>
              {k.ad}
              {k.ust && <span className="gorunmez"> ({k.ust} altında)</span>}
            </span>
          </label>
        ))}
      </fieldset>
    </form>
  );
}

function Hepsine({ hepsine, degis }: { hepsine: boolean; degis: (v: boolean) => void }) {
  const notId = useId();
  return (
    <label className={s.hepsine}>
      <input type="checkbox" checked={hepsine} onChange={(e) => degis(e.target.checked)} aria-describedby={notId} />
      <span>
        <b>Bu işyerinin hepsine uygula</b>
        <small id={notId}>Geçmiş işlemlere de uygulanır, tek tek değiştirdiklerin korunur.</small>
      </span>
    </label>
  );
}
