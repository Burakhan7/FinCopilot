/**
 * Biçimlendirme (plan §2.8): tr-TR, Europe/Istanbul. Tutar "1.250,00 ₺", eksi "−" (U+2212), tutar ile ₺
 * arasında bölünmeyen boşluk. İstemci hesap yapmaz: gelen sayıyı yalnız biçimler.
 */
export const SAAT_DILIMI = "Europe/Istanbul";
const EKSI = "\u2212";
const BOSLUK = "\u00a0";

const SAYI = new Intl.NumberFormat("tr-TR", { minimumFractionDigits: 2, maximumFractionDigits: 2 });
const SAYI_TAM = new Intl.NumberFormat("tr-TR", { maximumFractionDigits: 0 });

/** API tutarı sayı ya da metin gelebilir (.NET decimal). Geçersizse null. */
export function sayiya(deger: number | string | null | undefined): number | null {
  if (deger === null || deger === undefined || deger === "") return null;
  const n = typeof deger === "number" ? deger : Number(deger);
  return Number.isFinite(n) ? n : null;
}

export interface TutarSecenek {
  /** Kuruşsuz (büyük sayılar için). */
  kurussuz?: boolean;
  /** Artıda da işaret: "+1.250,00 ₺". */
  isaret?: boolean;
  /** ISO para birimi; TRY dışındakiler kodla yazılır ("1.250,00 USD"), çevrilmez. */
  paraBirimi?: string;
  /** Hareket yönü (API tutarı hep artı): B (giden) "−", A (gelen) "+". */
  yon?: string;
}

export function tutar(deger: number | string | null | undefined, s: TutarSecenek = {}): string {
  const n = sayiya(deger);
  if (n === null) return "—";
  const yuvarli = s.kurussuz ? Math.round(n) : Math.round(n * 100) / 100;
  const govde = (s.kurussuz ? SAYI_TAM : SAYI).format(Math.abs(yuvarli));
  const isaret =
    s.yon === "B" && yuvarli > 0 ? EKSI : s.yon === "A" && yuvarli > 0 ? "+" : yuvarli < 0 ? EKSI : s.isaret && yuvarli > 0 ? "+" : "";
  const birim = !s.paraBirimi || s.paraBirimi === "TRY" ? "₺" : s.paraBirimi;
  return `${isaret}${govde}${BOSLUK}${birim}`;
}

/** Biçimli tutarı tam kısım ve kuruş + birim olarak böler ("1.500,00 ₺" → "1.500", ",00 ₺"); kuruşsuzda ikinci boş. */
export function tutarParcalari(metin: string): [string, string] {
  const i = metin.lastIndexOf(",");
  return i < 0 ? [metin, ""] : [metin.slice(0, i), metin.slice(i)];
}

/** Adet: "2.070" (tam sayı, binlik nokta). */
export function sayi(deger: number | string | null | undefined): string {
  const n = sayiya(deger);
  return n === null ? "—" : `${n < 0 ? EKSI : ""}${SAYI_TAM.format(Math.abs(Math.round(n)))}`;
}

/** Oran kesir olarak gelir (0,0425 → "%4,25"). */
export function yuzde(oran: number | string | null | undefined, basamak = 0): string {
  const n = sayiya(oran);
  if (n === null) return "—";
  const f = new Intl.NumberFormat("tr-TR", {
    style: "percent",
    minimumFractionDigits: basamak,
    maximumFractionDigits: basamak,
  });
  return f.format(n).replace("-", EKSI);
}

const YALNIZ_TARIH = /^\d{4}-\d{2}-\d{2}$/;

export type TarihBicimi = "kisa" | "gunAy" | "gunAyYil" | "uzun" | "saat" | "tarihSaat";

const BICIMLER: Record<TarihBicimi, Intl.DateTimeFormatOptions> = {
  kisa: { day: "2-digit", month: "2-digit", year: "numeric" },
  gunAy: { day: "numeric", month: "long" },
  /** "28 Haziran 2027": yıl gerektiğinde ekranda "28.06.2027" yerine (W9, tek biçim). */
  gunAyYil: { day: "numeric", month: "long", year: "numeric" },
  uzun: { day: "numeric", month: "long", year: "numeric", weekday: "long" },
  saat: { hour: "2-digit", minute: "2-digit" },
  tarihSaat: { day: "numeric", month: "long", hour: "2-digit", minute: "2-digit" },
};

/**
 * "2026-12-27" (DateOnly) gün kaydırılmadan gösterilir; zaman damgası İstanbul saatine çevrilir.
 */
export function tarih(deger: string | Date | null | undefined, bicim: TarihBicimi = "kisa"): string {
  if (!deger) return "—";
  const yalnizTarih = typeof deger === "string" && YALNIZ_TARIH.test(deger);
  const d = typeof deger === "string" ? new Date(yalnizTarih ? `${deger}T00:00:00Z` : deger) : deger;
  if (Number.isNaN(d.getTime())) return "—";
  if (yalnizTarih && (bicim === "saat" || bicim === "tarihSaat")) bicim = "gunAy";
  return new Intl.DateTimeFormat("tr-TR", { ...BICIMLER[bicim], timeZone: yalnizTarih ? "UTC" : SAAT_DILIMI }).format(d);
}
