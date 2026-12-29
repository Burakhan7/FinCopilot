/** Bugün sorgu anahtarları (eşitlemeden sonra consents dışındakiler tazelenir: Kabuk/EsitlemeAlani). */
export const GENEL = ["overview"] as const;
export const LIMIT = ["safe-to-spend"] as const;
export const yukumlulukAnahtari = (gun: number) => ["obligations", gun] as const;
export const tahminAnahtari = (gun: number) => ["forecast", gun] as const;
export const SON_HAREKETLER = ["transactions", "son"] as const;
export const gecmisAnahtari = (basla: string, bit: string) => ["transactions", "gecmis", basla, bit] as const;
export const ACIK_UYARILAR = ["alerts", "acik"] as const;
export const TUM_UYARILAR = ["alerts", "hepsi"] as const;
