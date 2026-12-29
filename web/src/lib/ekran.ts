"use client";
import { useSyncExternalStore } from "react";

/** Bugün ekranının tek sütun sınırı (mock: 760 px altı). CSS'teki @media (max-width: 759px) ile aynı. */
export const DAR_SORGU = "(max-width: 759px)";

const aboneler = new Map<string, (bildir: () => void) => () => void>();

/** Sorgu başına tek abone işlevi (her çizimde yeniden abone olunmasın). */
function abone(sorgu: string) {
  let a = aboneler.get(sorgu);
  if (!a) {
    a = (bildir) => {
      const m = window.matchMedia(sorgu);
      m.addEventListener("change", bildir);
      return () => m.removeEventListener("change", bildir);
    };
    aboneler.set(sorgu, a);
  }
  return a;
}

/** Sunucuda (ve hidrasyonda) false; istemcide matchMedia. */
export function useMedya(sorgu: string): boolean {
  return useSyncExternalStore(
    abone(sorgu),
    () => window.matchMedia(sorgu).matches,
    () => false,
  );
}

export const useDar = () => useMedya(DAR_SORGU);
