"use client";
import { type InfiniteData, type QueryClient, useQuery, useQueryClient } from "@tanstack/react-query";
import { useCallback, useMemo, useSyncExternalStore } from "react";
import { oku } from "@/lib/bankaIstemcisi";
import { istanbulGunu } from "@/lib/bugun";
import { kategoriDuzelt } from "@/lib/hareketIstemcisi";
import {
  type Hareket,
  type HareketSayfasi,
  type HareketTuru,
  type KategoriDugumu,
  type KategoriRef,
  kaynakAdi,
  kategorileriDuzle,
} from "@/lib/hareketler";
import { hareketOku } from "@/lib/hareketIstemcisi";
import { BANKALAR, HESAPLAR, KARTLAR, KATEGORILER, LISTE, TEK, tekAnahtari } from "./sorgular";

// ---------------------------------------------------------------- bugün (İstanbul)

const bugunAbone = (bildir: () => void) => {
  const t = setInterval(bildir, 60_000);
  return () => clearInterval(t);
};

/** İstanbul günü; sunucuda ve hidrasyonda null (tarihe bağlı metin yalnız istemcide). Gün dönünce güncellenir. */
export function useBugun(): string | null {
  return useSyncExternalStore(
    bugunAbone,
    () => istanbulGunu(new Date().toISOString()),
    () => null,
  );
}

// ---------------------------------------------------------------- kategoriler, hesaplar

export function useKategoriler() {
  const q = useQuery({ queryKey: KATEGORILER, queryFn: () => oku("/categories"), staleTime: 10 * 60_000 });
  const duz = useMemo(() => (q.data ? kategorileriDuzle(q.data) : null), [q.data]);
  return { agac: q.data ?? null, duz, sorgu: q };
}

/** Kategori kimliği → satırdaki CategoryRefDto (iyimser güncelleme için). */
export function kategoriRef(agac: KategoriDugumu[], id: number): KategoriRef | null {
  for (const d of agac) {
    if (d.id === id) return { id: d.id, slug: d.slug, name: d.name, icon: d.icon, parentId: null };
    for (const c of d.children) if (c.id === id) return { id: c.id, slug: c.slug, name: c.name, icon: c.icon, parentId: d.id };
  }
  return null;
}

export function useKaynakAdi() {
  const hesaplar = useQuery({ queryKey: HESAPLAR, queryFn: () => oku("/accounts") });
  const kartlar = useQuery({ queryKey: KARTLAR, queryFn: () => oku("/cards") });
  const bankalar = useQuery({ queryKey: BANKALAR, queryFn: () => oku("/banks"), staleTime: 10 * 60_000 });
  const v = useMemo(
    () => ({ hesaplar: hesaplar.data, kartlar: kartlar.data, bankalar: bankalar.data }),
    [hesaplar.data, kartlar.data, bankalar.data],
  );
  const ad = useCallback((h: Pick<Hareket, "kind" | "accountId" | "cardId" | "bankCode">) => kaynakAdi(h, v), [v]);
  return { ad, hesaplar: hesaplar.data ?? [], kartlar: kartlar.data ?? [] };
}

// ---------------------------------------------------------------- tek hareket

type ListeVerisi = InfiniteData<HareketSayfasi, string | null>;

/** Listede yüklü satır (ayrıntı önce buradan açılır, sonra tek hareket ucu tazeler). */
function listedeBul(qc: QueryClient, kind: string, id: string): { h: Hareket; zaman: number } | null {
  for (const q of qc.getQueryCache().findAll({ queryKey: LISTE })) {
    const d = q.state.data as ListeVerisi | undefined;
    const h = d?.pages.flatMap((p) => p.items).find((x) => x.kind === kind && x.id === id);
    if (h) return { h, zaman: q.state.dataUpdatedAt };
  }
  return null;
}

export function useHareket(kind: HareketTuru, id: string) {
  const qc = useQueryClient();
  return useQuery({
    queryKey: tekAnahtari(kind, id),
    queryFn: () => hareketOku(kind, id),
    initialData: () => listedeBul(qc, kind, id)?.h,
    initialDataUpdatedAt: () => listedeBul(qc, kind, id)?.zaman,
  });
}

// ---------------------------------------------------------------- düzeltme

export const GECIKMELI_TAZELEME_MS = 30_000;
let gecikmeli: ReturnType<typeof setTimeout> | null = null;

/** Liste ve tek satır dışındaki her şey (Bugün, dağılım, düzenli kalemler, kurallar); bağlantılar hariç. */
const digerleri = {
  predicate: (q: { queryKey: readonly unknown[] }) =>
    q.queryKey[0] !== "consents" && !(q.queryKey[0] === LISTE[0] && (q.queryKey[1] === LISTE[1] || q.queryKey[1] === TEK[1])),
};

function satiriGuncelle(qc: QueryClient, kind: string, id: string, f: (h: Hareket) => Hareket) {
  qc.setQueriesData<ListeVerisi>({ queryKey: LISTE }, (d) =>
    d && {
      ...d,
      pages: d.pages.map((p) => ({ ...p, items: p.items.map((h) => (h.kind === kind && h.id === id ? f(h) : h)) })),
    },
  );
  qc.setQueryData<Hareket>(tekAnahtari(kind as HareketTuru, id), (h) => h && f(h));
}

export type DuzeltmeHatasi = "no_rule_key" | "transaction_not_found" | "diger";

/**
 * İyimser düzeltme: satır hemen yeni kategoriyle (kaynak "user", tahmini değil); hata olursa önceki hâline döner.
 * Başarıda liste tazelenmez (yerinde kalır, kaydırılmaz); diğer veriler hemen ve 30 sn sonra bir kez daha
 * (kategorizasyon ve düzenli kalemler arka planda yeniden hesaplanır).
 */
export function useKategoriDuzelt() {
  const qc = useQueryClient();
  return useCallback(
    async (h: Hareket, kategori: KategoriRef, hepsine: boolean) => {
      const listeler = qc.getQueriesData<ListeVerisi>({ queryKey: LISTE });
      const tek = qc.getQueryData<Hareket>(tekAnahtari(h.kind as HareketTuru, h.id));
      await qc.cancelQueries({ queryKey: tekAnahtari(h.kind as HareketTuru, h.id) });
      satiriGuncelle(qc, h.kind, h.id, (x) => ({
        ...x,
        category: kategori,
        categorySource: "user",
        categoryEvidence: null,
        lowConfidence: false,
      }));
      const r = await kategoriDuzelt(h.kind as HareketTuru, h.id, kategori.id, hepsine);
      if (!r.tamam) {
        for (const [k, d] of listeler) qc.setQueryData(k, d);
        qc.setQueryData(tekAnahtari(h.kind as HareketTuru, h.id), tek);
        const kod: DuzeltmeHatasi =
          r.hata.kod === "no_rule_key" ? "no_rule_key" : r.hata.kod === "transaction_not_found" ? "transaction_not_found" : "diger";
        if (kod === "transaction_not_found") void qc.resetQueries({ queryKey: LISTE });
        return { tamam: false as const, kod, hata: r.hata };
      }
      void qc.invalidateQueries(digerleri);
      if (gecikmeli) clearTimeout(gecikmeli);
      gecikmeli = setTimeout(() => void qc.invalidateQueries(digerleri), GECIKMELI_TAZELEME_MS);
      return { tamam: true as const, updated: r.veri.updated };
    },
    [qc],
  );
}
