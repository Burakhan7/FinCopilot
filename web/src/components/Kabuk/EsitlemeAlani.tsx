"use client";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import Link from "next/link";
import { useCallback, useEffect, useRef, useState } from "react";
import { api } from "@/lib/api/istemci";
import { oku } from "@/lib/bankaIstemcisi";
import { basarisizMetni, esitlemeOzeti, izlenenlerBitti, sonEsitlemeMetni, type Riza } from "@/lib/esitleme";
import { Ikon } from "../Ikon";
import s from "./Kabuk.module.css";

/** İzleme aralığı ve süresi; kategorizasyon ve uyarılar senkrondan sonra ayrı işte: bir kez de gecikmeli tazelenir. */
const IZLEME_MS = 3_000;
const IZLEME_SINIRI_MS = 120_000;
const GECIKMELI_TAZELEME_MS = 30_000;
const MESAJ_MS = 5_000;

export const RIZALAR = ["consents"] as const;
export const OKUNMAMIS = ["alerts", "okunmamis"] as const;

/**
 * Üst menünün sağı: son eşitleme, eşitle düğmesi, uyarı zili.
 *  - Son eşitleme: onaylı bankaların syncedUntil'lerinin en eskisi; son eşitlemesi başarısız olan banka adıyla yazılır.
 *  - Eşitle: POST /sync (backend bağlantı başına 5 dk'da bir; hepsi atlandıysa "Az önce güncellendi"). Kuyruğa alınanlar
 *    /consents'ten izlenir; bitince veriler tazelenir, kategorizasyon ve uyarılar için bir kez de gecikmeli.
 *  - Uygulama açılınca ve kilit açılınca (kabuk yeniden kurulur) bir kez kendiliğinden; eşitleme zaten sürüyorsa
 *    gönderilmez. Sekme gizliyse görünür olana kadar beklenir: ÖHVPS'de kullanıcı tetikli sorgu yalnız kullanıcı
 *    ekrandayken.
 *  - Arka plan istekleri kilidi uzatmaz (yalnız son gerçek etkileşim bildirilir).
 */
export function EsitlemeAlani() {
  const qc = useQueryClient();
  const [izlenen, setIzlenen] = useState<{ onceki: Map<string, string | null>; bitis: number } | null>(null);
  const [mesaj, setMesaj] = useState<string | null>(null);
  const [gonderiliyor, setGonderiliyor] = useState(false);

  const gecikmeli = useRef<ReturnType<typeof setTimeout> | null>(null);
  const tazele = useCallback(() => {
    const veri = { predicate: (q: { queryKey: readonly unknown[] }) => q.queryKey[0] !== "consents" };
    void qc.invalidateQueries(veri);
    if (gecikmeli.current) clearTimeout(gecikmeli.current);
    gecikmeli.current = setTimeout(() => void qc.invalidateQueries(veri), GECIKMELI_TAZELEME_MS);
  }, [qc]);
  useEffect(() => () => void (gecikmeli.current && clearTimeout(gecikmeli.current)), []);

  // İzleme sorgu işlevinde denetlenir (yanıt geldiğinde): bittiyse ya da süre dolduysa veriler tazelenir.
  const izlenenRef = useRef<typeof izlenen>(null);
  const izle = useCallback((v: typeof izlenen) => {
    izlenenRef.current = v;
    setIzlenen(v);
  }, []);
  const rizalar = useQuery({
    queryKey: RIZALAR,
    queryFn: async () => {
      const r = await oku("/consents");
      const i = izlenenRef.current;
      if (i && (izlenenlerBitti(r, i.onceki) || Date.now() > i.bitis)) {
        izle(null);
        tazele();
      }
      return r;
    },
    refetchInterval: (q) => (izlenen || (q.state.data && esitlemeOzeti(q.state.data).suruyor) ? IZLEME_MS : false),
  });
  const okunmamis = useQuery({ queryKey: OKUNMAMIS, queryFn: () => oku("/alerts", { unread: true }) });
  const ozet = rizalar.data ? esitlemeOzeti(rizalar.data) : null;

  // Eşitleme (ilk yükleme ya da zamanlı) bitince de tazele.
  const oncekiSuruyor = useRef<boolean | null>(null);
  useEffect(() => {
    if (!ozet) return;
    if (oncekiSuruyor.current && !ozet.suruyor && !izlenen) tazele();
    oncekiSuruyor.current = ozet.suruyor;
  }, [ozet, izlenen, tazele]);

  const mesajZamani = useRef<ReturnType<typeof setTimeout> | null>(null);
  const goster = useCallback((m: string) => {
    setMesaj(m);
    if (mesajZamani.current) clearTimeout(mesajZamani.current);
    mesajZamani.current = setTimeout(() => setMesaj(null), MESAJ_MS);
  }, []);
  useEffect(() => () => void (mesajZamani.current && clearTimeout(mesajZamani.current)), []);

  const esitle = useCallback(
    async (kendiliginden: boolean) => {
      const once = qc.getQueryData<Riza[]>(RIZALAR) ?? [];
      setGonderiliyor(true);
      try {
        const { data, response } = await api.POST("/sync");
        if (!response.ok || !data) {
          if (!kendiliginden) goster("Şu an eşitlenemedi. Biraz sonra tekrar dene.");
          return;
        }
        if (!data.queued.length) {
          if (!kendiliginden) goster(data.skipped.length ? "Az önce güncellendi" : "Eşitlenecek bağlı banka yok");
          return;
        }
        const onceki = new Map(data.queued.map((id) => [id, once.find((r) => r.id === id)?.lastSync?.startedAt ?? null]));
        izle({ onceki, bitis: Date.now() + IZLEME_SINIRI_MS });
        void qc.invalidateQueries({ queryKey: RIZALAR });
      } catch {
        if (!kendiliginden) goster("Şu an eşitlenemedi. Biraz sonra tekrar dene.");
      } finally {
        setGonderiliyor(false);
      }
    },
    [qc, goster, izle],
  );

  // Açılışta bir kez, ilk /consents yanıtına göre: onaylı banka varsa ve eşitleme sürmüyorsa (ilk yükleme ya da zamanlı
  // senkron zaten veri getiriyor). Yalnız sekme görünürken; gizliyse görünür olunca.
  const otomatik = useRef<"bekliyor" | "bekletildi" | "bitti">("bekliyor");
  const otomatikUygun = ozet ? ozet.baglanti === "var" && !ozet.suruyor : null;
  useEffect(() => {
    if (otomatik.current !== "bekliyor" || otomatikUygun === null) return;
    if (!otomatikUygun) {
      otomatik.current = "bitti";
      return;
    }
    const gonder = () => {
      if (document.visibilityState !== "visible" || otomatik.current === "bitti") return;
      otomatik.current = "bitti";
      document.removeEventListener("visibilitychange", gonder);
      void esitle(true);
    };
    otomatik.current = "bekletildi";
    if (document.visibilityState === "visible") gonder();
    else document.addEventListener("visibilitychange", gonder);
    return () => {
      document.removeEventListener("visibilitychange", gonder);
      if (otomatik.current === "bekletildi") otomatik.current = "bekliyor";
    };
  }, [otomatikUygun, esitle]);

  const mesgul = gonderiliyor || !!izlenen || !!ozet?.suruyor;
  const yeni = okunmamis.data?.length ?? 0;
  const basarisiz = ozet ? basarisizMetni(ozet) : null;

  return (
    <div className={s.sag}>
      <span className={s.esitleme} data-esitleme="">
        {ozet ? sonEsitlemeMetni(ozet) : "Son eşitleme —"}
        {basarisiz && (
          <span className={s.basarisiz} title={ozet!.basarisiz.join(", ")}>
            {" · "}
            {basarisiz}
          </span>
        )}
      </span>
      <span className={s.mesaj} role="status" aria-live="polite">
        {mesaj}
      </span>
      <button
        type="button"
        className={[s.simgeDugme, mesgul && s.donuyor].filter(Boolean).join(" ")}
        aria-label={mesgul ? "Eşitleniyor" : "Şimdi eşitle"}
        aria-busy={mesgul || undefined}
        disabled={mesgul || ozet?.baglanti !== "var"}
        onClick={() => void esitle(false)}
      >
        <Ikon ad="esitle" />
      </button>
      <Link href="/uyarilar" className={s.simgeDugme} aria-label={yeni ? `Uyarılar, ${yeni} yeni` : "Uyarılar"}>
        <Ikon ad="zil" />
        {yeni > 0 && (
          <span className={s.zilSayi} aria-hidden="true">
            {yeni > 9 ? "9+" : yeni}
          </span>
        )}
      </Link>
    </div>
  );
}
