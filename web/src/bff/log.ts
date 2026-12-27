import "server-only";

/**
 * BFF günlüğü. Token, bilet ve çerez değeri hiçbir zaman verilmez; yine de JWT ya da uzun rastgele dizi
 * görünümündeki her değer maskelenir.
 */
const JWT = /eyJ[\w-]{6,}\.[\w-]{6,}\.[\w-]{6,}/g;
const UZUN = /[A-Za-z0-9_\-+/=]{32,}/g;

export function maskele(metin: string): string {
  return metin.replace(JWT, "***").replace(UZUN, "***");
}

type Seviye = "info" | "warn" | "error";

export function kaydet(seviye: Seviye, olay: string, alanlar: Record<string, string | number | boolean | null> = {}) {
  const satir = maskele(JSON.stringify({ kaynak: "bff", olay, ...alanlar }));
  if (seviye === "error") console.error(satir);
  else if (seviye === "warn") console.warn(satir);
  else console.info(satir);
}
