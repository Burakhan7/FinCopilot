"use client";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useCallback } from "react";
import type { Sonuc } from "@/lib/bankaIstemcisi";
import { oku } from "@/lib/bankaIstemcisi";
import { TAKSIT_AYLARI, type Ufuk } from "@/lib/takvim";
import { yukumlulukAnahtari } from "../Bugun/sorgular";

/**
 * Takvim sorguları. /obligations ve /forecast anahtarları Bugün ve Plan'la ortak; düzenli kalemler reddedilenlerle birlikte
 * tek sorgu (["recurring", …]: ilk eşitleme ekranının ["recurring"] anahtarıyla aynı önek, birlikte tazelenir).
 */
export const DUZENLI = ["recurring", "takvim"] as const;
export const TAKVIM_TAKSITLERI = ["installments", "schedule", TAKSIT_AYLARI] as const;

export const useYukumlulukler = (ufuk: Ufuk) => useQuery({ queryKey: yukumlulukAnahtari(ufuk), queryFn: () => oku("/obligations", { days: ufuk }) });
export const useTaksitTakvimi = () => useQuery({ queryKey: TAKVIM_TAKSITLERI, queryFn: () => oku("/installments/schedule", { months: TAKSIT_AYLARI }) });
export const useDuzenliKalemler = () => useQuery({ queryKey: DUZENLI, queryFn: () => oku("/recurring", { includeRejected: true }) });

/**
 * Düzenli kalem değişikliği günlük limiti ve tahmini etkiler: başarıdan sonra bağlantılar dışındaki bütün sorgular
 * (Bugün, Plan, Takvim, simülasyon önbelleği) tazelenir.
 */
export function useKalemKaydet() {
  const qc = useQueryClient();
  return useCallback(
    async <T,>(islem: () => Promise<Sonuc<T>>): Promise<Sonuc<T>> => {
      const r = await islem();
      if (r.tamam) await qc.invalidateQueries({ predicate: (q) => q.queryKey[0] !== "consents" });
      return r;
    },
    [qc],
  );
}
