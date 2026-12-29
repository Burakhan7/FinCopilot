import type { HareketTuru, ListeSorgusu } from "@/lib/hareketler";

/**
 * Hareketler sorgu anahtarları. Liste ("transactions", "liste") kategori düzeltmesinden sonra tazelenmez (satır yerinde
 * kalır, iyimser güncellenir); geri kalan her şey (Bugün, dağılım, düzenli kalemler) hemen ve gecikmeli tazelenir.
 */
export const LISTE = ["transactions", "liste"] as const;
export const listeAnahtari = (s: ListeSorgusu) => [...LISTE, s] as const;
export const TEK = ["transactions", "tek"] as const;
export const tekAnahtari = (kind: HareketTuru, id: string) => [...TEK, kind, id] as const;
export const KATEGORILER = ["categories"] as const;
export const HESAPLAR = ["accounts"] as const;
export const KARTLAR = ["cards"] as const;
export const BANKALAR = ["banks"] as const;
export const dagilimAnahtari = (grup: string, bas: string, bit: string) => ["spending", "breakdown", grup, bas, bit] as const;
