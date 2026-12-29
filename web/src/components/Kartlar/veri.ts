"use client";
import { useQuery } from "@tanstack/react-query";
import { oku } from "@/lib/bankaIstemcisi";
import { kartOner, odemePlaniOku } from "@/lib/kartIstemcisi";
import { KARTLAR } from "../Hareketler/sorgular";

/**
 * Kart sorguları. /cards Hareketler'le ortak anahtar (kaynak adı); döngü, plan ve takvim ayrı. Öneri isteği anahtarın
 * kendisi: tutar/taksit/tarih değişince yeni anahtar, eski isteğin geç gelen yanıtı yenisinin yerine geçemez.
 */
export const DONGULER = ["cards", "cycles"] as const;
export const planAnahtari = (id: string) => ["cards", "plan", id] as const;
export const TAKSIT_AY = 3;
export const TAKSITLER = ["installments", "schedule", TAKSIT_AY] as const;
export type OneriIstegi = { amount: number; date: string | null; installments: number | null };
export const oneriAnahtari = (i: OneriIstegi) => ["cards", "recommend", i.amount, i.installments, i.date] as const;

export const useDonguler = () => useQuery({ queryKey: DONGULER, queryFn: () => oku("/cards/cycles") });
export const useKartlar = () => useQuery({ queryKey: KARTLAR, queryFn: () => oku("/cards") });
export const usePlan = (id: string) =>
  useQuery({ queryKey: planAnahtari(id), queryFn: () => odemePlaniOku(id), retry: (n, e) => !(e && typeof e === "object" && "durum" in e && e.durum === 404) && n < 2 });
export const useTaksitler = () => useQuery({ queryKey: TAKSITLER, queryFn: () => oku("/installments/schedule", { months: TAKSIT_AY }) });
export const useOneri = (istek: OneriIstegi | null) =>
  useQuery({
    queryKey: istek ? oneriAnahtari(istek) : ["cards", "recommend", "yok"],
    queryFn: ({ signal }) => kartOner(istek!, signal),
    enabled: istek !== null,
    staleTime: 60_000,
    retry: false,
  });
