import type { Hareket } from "./hareketler";

/**
 * "Neden bu kategori" metni (W4): yalnız categorySource ve categoryEvidence'tan (backend'in sabit listeleri);
 * categoryReason ayrıştırılmaz. Bilinmeyen kaynak ya da kanıt değeri ekranı bozmaz: genel metin.
 */
type Girdi = Pick<Hareket, "category" | "categorySource" | "categoryEvidence" | "categoryReason">;

export const BELIRSIZ = "Yeterince emin olamadık";
export const BELIRLENMEDI = "Kategori henüz belirlenmedi";
export const GENEL = "Otomatik belirlendi";

const KAYNAK: Record<string, string> = {
  user: "Senin seçimin",
  rule: "Hareket türünden",
  islAmc: "Bankanın işlem amacı kodundan",
  islTur: "Bankanın işlem türünden",
  alias: "İşyeri listesinden",
  mcc: "Kart kodundan",
  match: "Bağlı olduğu işlemden",
  ml: "Tahmin",
};

/** Birleştirilmiş karardaki kanıtlar, güçlüden zayıfa (liste + kart kodu ayrıca). */
const KANIT: [string, string][] = [
  ["merchant_list", "İşyeri listesinden"],
  ["mcc", "Kart kodundan"],
  ["name_spread", "Aynı işyerindeki diğer hareketlerden"],
  ["purpose_keyword", "Açıklamadaki sözcükten"],
  ["model", "Tahmin"],
];

export function kategoriNedeni(h: Girdi): string {
  if (!h.category) return h.categoryReason || h.categorySource ? BELIRSIZ : BELIRLENMEDI;
  const kaynak = h.categorySource as string | null;
  if (kaynak === "fusion") {
    const k = new Set<string>(h.categoryEvidence ?? []);
    if (k.has("merchant_list") && k.has("mcc")) return "İşyeri listesi ve kart kodu";
    return KANIT.find(([deger]) => k.has(deger))?.[1] ?? GENEL;
  }
  return (kaynak && Object.hasOwn(KAYNAK, kaynak) ? KAYNAK[kaynak] : undefined) ?? GENEL;
}
