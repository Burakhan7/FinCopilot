"use client";
import { useQuery } from "@tanstack/react-query";
import { oku } from "@/lib/bankaIstemcisi";
import type { Donem, SimulasyonIstegi } from "@/lib/plan";
import { harcamaDene } from "@/lib/planIstemcisi";
import { tahminAnahtari } from "../Bugun/sorgular";
import { HESAPLAR } from "../Hareketler/sorgular";

/**
 * Plan sorguları. Tahmin anahtarı Bugün'le ortak (["forecast", gün]); eşitlemeden sonra kabuk tazeler. Simülasyon isteği
 * anahtarın kendisi: eski isteğin geç gelen yanıtı yenisinin yerine geçmez.
 */
export const KMH = ["kmh"] as const;
export const simulasyonAnahtari = (i: SimulasyonIstegi) =>
  ["simulate", i.type, i.amount, i.installments ?? null, i.startDate ?? null, i.cardId ?? null, i.accountId ?? null] as const;

export const useTahmin = (gun: Donem) =>
  useQuery({
    queryKey: tahminAnahtari(gun),
    queryFn: () => oku("/forecast", { days: gun }),
  });
export const useKmh = () => useQuery({ queryKey: KMH, queryFn: () => oku("/kmh") });
export const useHesaplar = () => useQuery({ queryKey: HESAPLAR, queryFn: () => oku("/accounts") });
export const useSimulasyon = (istek: SimulasyonIstegi | null) =>
  useQuery({
    queryKey: istek ? simulasyonAnahtari(istek) : ["simulate", "yok"],
    queryFn: ({ signal }) => harcamaDene(istek!, signal),
    enabled: istek !== null,
    staleTime: 60_000,
    retry: false,
  });
