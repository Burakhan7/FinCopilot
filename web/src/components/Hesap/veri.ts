"use client";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useCallback } from "react";
import { oku } from "@/lib/bankaIstemcisi";
import { HESAPLAR, KARTLAR } from "../Hareketler/sorgular";

/** Hesap ekranı sorguları. ["consents"], ["me"], ["accounts"], ["cards"] banka bağlama ve kabukla ortak. */
export const RIZALAR = ["consents"] as const;
export const BEN = ["me"] as const;
export const KURALLAR = ["category-rules"] as const;

export const useRizalar = () => useQuery({ queryKey: RIZALAR, queryFn: () => oku("/consents") });
export const useBen = () => useQuery({ queryKey: BEN, queryFn: () => oku("/me") });
export const useKurallar = () => useQuery({ queryKey: KURALLAR, queryFn: () => oku("/category-rules") });
export const useHesaplar = () => useQuery({ queryKey: HESAPLAR, queryFn: () => oku("/accounts") });
export const useKartlar = () => useQuery({ queryKey: KARTLAR, queryFn: () => oku("/cards") });

/** Bağlantı kaldırılınca bütün sorgular (Bugün, Plan, Takvim, Kartlar, Hareketler, bağlantılar) tazelenir. */
export function useHepsiniTazele() {
  const qc = useQueryClient();
  return useCallback(() => qc.invalidateQueries(), [qc]);
}

/** Kural silinince hareketler, dağılım ve düzenli kalemler değişir; bağlantılar değişmez. */
export function useVeriyiTazele() {
  const qc = useQueryClient();
  return useCallback(() => qc.invalidateQueries({ predicate: (q) => q.queryKey[0] !== "consents" && q.queryKey[0] !== "me" }), [qc]);
}
