"use client";
import { type CSSProperties, type KeyboardEvent, useId, useRef, useState } from "react";
import { tarih, tutar } from "@/lib/bicim";
import { useDar, useMedya } from "@/lib/ekran";
import { type Donem, type Tahmin, cubuklar, eksenEtiketleri, enDusuk, gunOlaylari, kirmiziAciklamasi, olcek } from "@/lib/plan";
import s from "./Plan.module.css";

/**
 * Gün sonu bakiye çubukları (/forecast `days[]`): toplam ya da seçilen hesap. Eksi günler sıfır çizgisinin altına iner.
 * Kırmızı çubuk yalnız görünümün kendi bakiyesi eksiyken (toplamda toplam, hesapta o hesap); toplam görünümünde bir hesabın
 * eksi olduğu günler eksenin altında küçük kırmızı işaretle. En düşük gün işaretli; tutarı çubukların
 * üstündeki ayrı şeritte (çubuklara binmez). Tarih yazıları çubuğun gerçek gününün ortasında. Fare ya da klavyeyle (oklar,
 * Home/End) gün seçilir; seçili günün bakiyesi ve olayları altta. Ekran okuyucu için aynı veri tabloda.
 * 760 px altında 60/90 gün yatay kayar (30 günlük çubuk genişliği, bugün başta) ve "En düşük güne git" bağlantısı çıkar.
 */
export function Grafik({ t, hesap, donem }: { t: Tahmin; hesap: string | null; donem: Donem }) {
  const dar = useDar();
  const dokunmatik = useMedya("(hover: none)");
  const c = cubuklar(t, hesap);
  const o = olcek(c);
  const low = enDusuk(t, hesap);
  const eksen = eksenEtiketleri(
    c.map((x) => x.gun),
    dar,
  );
  const kirmizi = kirmiziAciklamasi(c, hesap);
  const [secili, setSecili] = useState<number | null>(null);
  const kaydirma = useRef<HTMLDivElement>(null);
  const tabloId = useId();
  const n = c.length;
  const kayar = dar && donem > 30;
  const sec = secili !== null && secili < n ? secili : null;
  const gun = sec !== null ? c[sec]! : null;
  const olaylar = gun ? gunOlaylari(t, gun.gun, hesap) : [];

  const tus = (e: KeyboardEvent) => {
    const simdiki = sec ?? low.sira;
    const yeni =
      e.key === "ArrowRight"
        ? Math.min(n - 1, simdiki + 1)
        : e.key === "ArrowLeft"
          ? Math.max(0, simdiki - 1)
          : e.key === "Home"
            ? 0
            : e.key === "End"
              ? n - 1
              : null;
    if (yeni === null) return;
    e.preventDefault();
    setSecili(yeni);
    gorunur(yeni);
  };
  /** Kayan grafikte seçilen çubuk görünür alana gelir. */
  const gorunur = (i: number) => {
    const k = kaydirma.current;
    if (!k || k.scrollWidth <= k.clientWidth) return;
    const x = ((i + 0.5) / n) * k.scrollWidth;
    if (x < k.scrollLeft + 24 || x > k.scrollLeft + k.clientWidth - 24)
      k.scrollTo({
        left: Math.max(0, x - k.clientWidth / 2),
        behavior: "smooth",
      });
  };
  const yuzde = (i: number) => `${(((i + 0.5) / n) * 100).toFixed(3)}%`;
  // En düşük tutar yazısı kenarlara taşmasın: soldaki/sağdaki çubuklarda yazı içeri hizalanır.
  const lowHiza = low.sira < n * 0.12 ? s.hizaSol : low.sira > n * 0.88 ? s.hizaSag : s.hizaOrta;

  return (
    <div className={s.grafik} data-grafik="" data-gun-sayisi={n}>
      {kayar && (
        <p className={s.kaydirmaNotu}>
          <button
            type="button"
            className={s.bagDugme}
            onClick={() => {
              setSecili(low.sira);
              gorunur(low.sira);
            }}
            data-en-dusuge-git=""
          >
            En düşük güne git
          </button>
        </p>
      )}
      <div ref={kaydirma} className={kayar ? s.kaydirma : undefined} data-kayan={kayar ? "" : undefined}>
        <div className={s.cizimAlani} style={kayar ? ({ width: `${(n / 30) * 100}%` } as CSSProperties) : undefined}>
          <div className={s.enDusukSerit} aria-hidden="true">
            <span className={`${s.enDusukYazi} ${lowHiza} num`} style={{ left: yuzde(low.sira) }} data-en-dusuk-yazi="">
              En düşük {tutar(low.bakiye)}
            </span>
          </div>
          <div
            className={s.cubuklar}
            role="group"
            aria-label="Günlük bakiye grafiği. Gün seçmek için sol ve sağ ok tuşları."
            aria-describedby={tabloId}
            tabIndex={0}
            onKeyDown={tus}
            onMouseLeave={() => setSecili(null)}
            data-cubuklar=""
          >
            <span className={s.sifirCizgisi} style={{ top: `${(o.sifir * 100).toFixed(3)}%` }} aria-hidden="true" />
            {c.map((x, i) => {
              const k = o.kenar(x.bakiye);
              return (
                <span
                  key={x.gun}
                  className={s.sutun}
                  onMouseEnter={() => setSecili(i)}
                  onClick={() => setSecili(i)}
                  aria-hidden="true"
                  data-gun={x.gun}
                  data-risk={x.risk ? "" : undefined}
                  data-en-dusuk={i === low.sira ? "" : undefined}
                  data-secili={i === sec ? "" : undefined}
                >
                  <i
                    className={[s.cubuk, x.bakiye < 0 && s.cubukEksi, x.risk && s.cubukRisk, i === sec && s.cubukSecili].filter(Boolean).join(" ")}
                    style={{
                      top: `${(k.ust * 100).toFixed(3)}%`,
                      bottom: `${((1 - k.alt) * 100).toFixed(3)}%`,
                    }}
                  />
                  {i === low.sira && <b className={s.enDusukIsaret} style={{ top: `${(k.alt * 100).toFixed(3)}%` }} />}
                </span>
              );
            })}
          </div>
          {c.some((x) => x.hesapEksi) && (
            <div className={s.hesapSerit} aria-hidden="true">
              {c.map((x, i) => x.hesapEksi && <i key={x.gun} style={{ left: yuzde(i) }} data-hesap-eksi={x.gun} />)}
            </div>
          )}
          <div className={s.eksen} aria-hidden="true">
            {eksen.map((e) => (
              <span key={e.gun} style={{ left: yuzde(e.sira) }} data-eksen={e.gun}>
                {e.metin}
              </span>
            ))}
          </div>
        </div>
      </div>

      <div className={s.seciliGun} aria-live="polite" data-secili-gun={gun?.gun ?? ""}>
        {gun ? (
          <>
            <p className={s.seciliBaslik}>
              <b>{tarih(gun.gun, "uzun")}</b>
              <span className={`num ${gun.bakiye < 0 ? "risk" : ""}`}>gün sonu {tutar(gun.bakiye)}</span>
            </p>
            {olaylar.length > 0 ? (
              <ul className={s.olaylar}>
                {olaylar.map((e, i) => (
                  <li key={i}>
                    <span>{e.label}</span>
                    <span className="num">
                      {tutar(e.amount, { isaret: true })}
                      {e.estimated !== 0 && <small className="ikincil"> ({tutar(e.estimated)} tahmini)</small>}
                    </span>
                  </li>
                ))}
              </ul>
            ) : (
              <p className="ikincil">Bu gün bilinen bir ödeme ya da gelir yok.</p>
            )}
          </>
        ) : (
          <p className="ikincil">
            {dokunmatik
              ? "Bir güne dokun; o günün bakiyesi ve ödemeleri burada görünür."
              : "Bir günün üstüne gel ya da grafiği seçip ok tuşlarını kullan; o günün bakiyesi ve ödemeleri burada görünür."}
          </p>
        )}
      </div>

      {kirmizi && (
        <p className={s.lejant} data-lejant="">
          <span className={c.some((x) => x.risk) ? s.lejantKare : s.lejantNokta} aria-hidden="true" /> {kirmizi}
        </p>
      )}

      <div className="gorunmez">
        <table id={tabloId} data-grafik-tablosu="">
          <caption>Günlük bakiye tahmini ({hesap ? "seçilen hesap" : "toplam"})</caption>
          <thead>
            <tr>
              <th scope="col">Gün</th>
              <th scope="col">Gün sonu bakiye</th>
              <th scope="col">Ödemeler ve gelirler</th>
            </tr>
          </thead>
          <tbody>
            {c.map((x, i) => (
              <tr key={x.gun}>
                <th scope="row">{tarih(x.gun, "gunAy")}</th>
                <td>
                  {tutar(x.bakiye)}
                  {x.risk && ", eksi"}
                  {x.hesapEksi && ", bir hesabın eksi"}
                  {i === low.sira && ", en düşük gün"}
                </td>
                <td>
                  {gunOlaylari(t, x.gun, hesap)
                    .map((e) => `${e.label} ${tutar(e.amount, { isaret: true })}`)
                    .join("; ")}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}
