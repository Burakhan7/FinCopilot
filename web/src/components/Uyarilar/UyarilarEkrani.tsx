"use client";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect, useRef } from "react";
import { api } from "@/lib/api/istemci";
import { oku } from "@/lib/bankaIstemcisi";
import { tarih } from "@/lib/bicim";
import { bolumle, nedenMetni, riskMi, type Uyari, uyariIcerigi } from "@/lib/uyarilar";
import { buEkranda, uyariCapasi, uyariHedefi } from "@/lib/uyariHedefleri";
import { DugmeBag } from "../Dugme";
import { Etiket } from "../Etiket";
import { BosHal, HataHal, Iskelet } from "../Hal";
import { Ikon } from "../Ikon";
import { OKUNMAMIS } from "../Kabuk/EsitlemeAlani";
import { SayfaBasligi } from "../SayfaBasligi";
import { TUM_UYARILAR } from "../Bugun/sorgular";
import s from "./Uyarilar.module.css";

/**
 * Uyarılar (W3): "Şimdi ilgilen" (critical, warning), "Bilgi" (info), en altta "Kapananlar" (?include=resolved).
 * Ekranda görünen okunmamış uyarılar tek tek okundu işaretlenir (PUT /alerts/{id}/read); hata ekranı bozmaz, sonraki
 * açılışta yeniden denenir. Zil sayısı işaretlemeyle güncellenir; liste bu açılışta yerinde kalır ("Yeni" etiketiyle).
 */
export function UyarilarEkrani() {
  const liste = useQuery({ queryKey: TUM_UYARILAR, queryFn: () => oku("/alerts", { include: "resolved" }), staleTime: 0 });
  const okundu = useOkunduIsaretle();

  // Adresteki #uyari-… veri gelince bulunur (tarayıcı yüklemede henüz yoktu).
  const kaydirildi = useRef(false);
  useEffect(() => {
    if (!liste.data || kaydirildi.current) return;
    kaydirildi.current = true;
    const id = decodeURIComponent(window.location.hash.slice(1));
    const el = id ? document.getElementById(id) : null;
    if (el) {
      el.scrollIntoView({ block: "start" });
      el.focus({ preventScroll: true });
    }
  }, [liste.data]);

  const b = liste.data ? bolumle(liste.data) : null;
  return (
    <div className={s.ekran}>
      <SayfaBasligi baslik="Uyarılar" alt="Durum düzelince uyarı kendiliğinden kapanır." />
      {liste.isPending ? (
        <Iskelet satir={6} etiket="Uyarılar yükleniyor" />
      ) : liste.isError ? (
        <HataHal metin={liste.error.baslik} tekrar={() => void liste.refetch()} />
      ) : !b!.simdi.length && !b!.bilgi.length && !b!.kapanan.length ? (
        <BosHal simge="zil" baslik="Şu an uyarın yok" metin="Bir ödeme riske girince ya da önemli bir değişiklik olunca burada görürsün." />
      ) : (
        <>
          {!b!.simdi.length && !b!.bilgi.length && <p className="ikincil">Şu an açık uyarın yok.</p>}
          {b!.simdi.length > 0 && (
            <section aria-labelledby="simdi-ilgilen" className={s.bolum}>
              <h2 id="simdi-ilgilen" className="baslik2">
                Şimdi ilgilen
              </h2>
              {b!.simdi.map((u) => (
                <UyariKarti key={u.id} u={u} gozlem={okundu} />
              ))}
            </section>
          )}
          {b!.bilgi.length > 0 && (
            <section aria-labelledby="bilgi" className={s.bolum}>
              <h2 id="bilgi" className="baslik2">
                Bilgi
              </h2>
              {b!.bilgi.map((u) => (
                <UyariKarti key={u.id} u={u} gozlem={okundu} />
              ))}
            </section>
          )}
          {b!.kapanan.length > 0 && (
            <section aria-labelledby="kapananlar" className={s.bolum}>
              <h2 id="kapananlar" className="baslik2">
                Kapananlar
              </h2>
              <ul className={s.kapananlar}>
                {b!.kapanan.map((u) => (
                  <li key={u.id} id={uyariCapasi(u.id)} tabIndex={-1}>
                    <span>{u.title}</span>
                    <span className="ikincil">{tarih(u.resolvedAt, "gunAy")} kapandı</span>
                  </li>
                ))}
              </ul>
            </section>
          )}
        </>
      )}
    </div>
  );
}

type Gozlem = (el: Element | null, u: Uyari) => void;

/**
 * Görünen (en az yarısı) okunmamış açık uyarıları sırayla işaretler. Kayıtlı öğeler gözlemci her kurulduğunda yeniden
 * gözlenir (geliştirme modunda efekt iki kez çalışır).
 */
function useOkunduIsaretle(): Gozlem {
  const qc = useQueryClient();
  const gonderilen = useRef(new Set<string>());
  const sira = useRef(Promise.resolve());
  const gozlemci = useRef<IntersectionObserver | null>(null);
  const kayitli = useRef(new Map<Element, string>());

  useEffect(() => {
    const g = new IntersectionObserver(
      (girdiler) => {
        for (const e of girdiler) {
          if (!e.isIntersecting) continue;
          const id = kayitli.current.get(e.target);
          g.unobserve(e.target);
          if (!id || gonderilen.current.has(id)) continue;
          gonderilen.current.add(id);
          sira.current = sira.current.then(async () => {
            try {
              const { response } = await api.PUT("/alerts/{id}/read", { params: { path: { id } } });
              if (response.ok) void qc.invalidateQueries({ queryKey: OKUNMAMIS });
            } catch {
              // Ağ hatası: ekran bozulmaz; sonraki açılışta yeniden denenir.
            }
          });
        }
      },
      { threshold: 0.5 },
    );
    gozlemci.current = g;
    for (const [el, id] of kayitli.current) if (!gonderilen.current.has(id)) g.observe(el);
    return () => {
      g.disconnect();
      gozlemci.current = null;
    };
  }, [qc]);

  return (el, u) => {
    if (!el || u.readAt || u.resolvedAt || kayitli.current.has(el)) return;
    kayitli.current.set(el, u.id);
    gozlemci.current?.observe(el);
  };
}

function UyariKarti({ u, gozlem }: { u: Uyari; gozlem: Gozlem }) {
  const risk = riskMi(u);
  const icerik = uyariIcerigi(u);
  const neden = nedenMetni(u);
  const hedef = uyariHedefi(u);
  return (
    <article
      id={uyariCapasi(u.id)}
      tabIndex={-1}
      ref={(el) => gozlem(el, u)}
      className={[s.kart, risk && s.risk].filter(Boolean).join(" ")}
      aria-labelledby={`${uyariCapasi(u.id)}-baslik`}
      data-uyari={u.type}
    >
      <span className={s.simge}>
        <Ikon ad={risk ? "uyari" : "bilgi"} etiket={risk ? (u.severity === "critical" ? "Acil uyarı" : "Uyarı") : "Bilgi"} />
      </span>
      <div className={s.govde}>
        <h3 id={`${uyariCapasi(u.id)}-baslik`} className={s.baslik}>
          {u.title}
          {!u.readAt && (
            <span className={s.yeni}>
              <Etiket tur="mavi">Yeni</Etiket>
            </span>
          )}
        </h3>
        {icerik.bolumler.map((b, i) => (
          <div key={i} className={s.metinBolumu}>
            {b.metin && <p>{b.metin}</p>}
            {b.adimlar.length > 0 && (
              <ol className={s.adimlar}>
                {b.adimlar.map((a, j) => (
                  <li key={j}>{a}</li>
                ))}
              </ol>
            )}
          </div>
        ))}
        {icerik.ayrintilar.length > 0 && (
          <dl className={s.ayrintilar}>
            {icerik.ayrintilar.map((a) => (
              <div key={a.ad}>
                <dt>{a.ad}</dt>
                <dd className="num">{a.deger}</dd>
              </div>
            ))}
          </dl>
        )}
        {neden && <p className={s.neden}>{neden}</p>}
        {!buEkranda(hedef) && (
          <div className={s.eylem}>
            <DugmeBag href={hedef.href} tur={risk ? "kirmizi" : "cerceveli"}>
              {hedef.etiket}
            </DugmeBag>
          </div>
        )}
      </div>
    </article>
  );
}
