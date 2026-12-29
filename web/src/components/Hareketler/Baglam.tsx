"use client";
import { createContext, useContext, useMemo, useState } from "react";

/** Son kategori düzeltmesi: ayrıntı "Kaydedildi…" yazar, liste "N hareket daha güncellendi · Listeyi yenile" gösterir. */
export interface SonDuzeltme {
  kind: string;
  id: string;
  updated: number;
  /** Aynı satırda art arda iki düzeltme ayrı bildirim sayılsın. */
  no: number;
}

const Baglam = createContext<{ son: SonDuzeltme | null; bildir: (s: Omit<SonDuzeltme, "no">) => void; temizle: () => void }>({
  son: null,
  bildir: () => {},
  temizle: () => {},
});

export function DuzeltmeSaglayici({ children }: { children: React.ReactNode }) {
  const [son, setSon] = useState<SonDuzeltme | null>(null);
  const deger = useMemo(
    () => ({
      son,
      bildir: (s: Omit<SonDuzeltme, "no">) => setSon((o) => ({ ...s, no: (o?.no ?? 0) + 1 })),
      temizle: () => setSon(null),
    }),
    [son],
  );
  return <Baglam.Provider value={deger}>{children}</Baglam.Provider>;
}

export const useSonDuzeltme = () => useContext(Baglam);
