import type { components } from "./api/sema";
import { tarih, tutar } from "./bicim";
import { type CizgiOlayi, type NakitOlayi, type Yukumluluk, gelirOlayi, yukumlulukOlayi } from "./bugun";
import { guidMi } from "./hareketler";

/**
 * Takvim (W7) kuralları. İstemci para hesaplamaz: her tutar bir DTO alanı (/obligations, /forecast, /installments/schedule,
 * /recurring). Ödeme durumunun metni ve rengi Bugün'ün para çizgisiyle aynı (`yukumlulukOlayi` → `karsilama`).
 */
export type DuzenliKalem = components["schemas"]["RecurringItemDto"];
export type KalemTuru = DuzenliKalem["type"];
export type TaksitTakvimi = components["schemas"]["InstallmentScheduleDto"];
export type TaksitSatiri = components["schemas"]["InstallmentLineDto"];

// ---------------------------------------------------------------- adres

export const UFUKLAR = [30, 60, 90] as const;
export type Ufuk = (typeof UFUKLAR)[number];
export const ufukAyristir = (v: string | null | undefined): Ufuk => (v === "60" ? 60 : v === "90" ? 90 : 30);
export const kalemAyristir = (v: string | null | undefined): string | null => (v && guidMi(v) ? v : null);

export function takvimAdresi(ufuk: Ufuk, kalem: string | null): string {
  const p = new URLSearchParams();
  if (ufuk !== 30) p.set("gun", String(ufuk));
  if (kalem) p.set("kalem", kalem);
  const q = p.toString();
  return q ? `/takvim?${q}` : "/takvim";
}

// ---------------------------------------------------------------- önümüzdeki ödemeler

/**
 * Takvim satırı: Bugün'ün çizgi olayı + hedef (karşılanmayan → Plan, kart ödemesi → kartın sayfası). Tutarı değişken
 * düzenli kalemin (D22: vergi/SGK, mevsimlik fatura) tutarı "yaklaşık" yazılır.
 */
export function takvimOlayi(o: Yukumluluk, i: number, degiskenler: ReadonlySet<string> = new Set()): CizgiOlayi {
  const e = yukumlulukOlayi(o, i);
  return {
    ...e,
    tutar: o.recurringItemId && degiskenler.has(o.recurringItemId) ? `yaklaşık ${e.tutar}` : e.tutar,
    hedef: e.hedef ?? (o.cardId && guidMi(o.cardId) ? `/kartlar/${o.cardId}` : null),
  };
}

/** Ödemeler + aralıktaki tahmini gelirler (/forecast `income`), tarih sırasıyla; aynı günde önce gelir. */
export function takvimOlaylari(
  yuk: { items: Yukumluluk[]; from: string; to: string },
  olaylar: NakitOlayi[],
  degiskenler: ReadonlySet<string> = new Set(),
): CizgiOlayi[] {
  const gelirler = olaylar.filter((e) => e.kind === "income" && e.date >= yuk.from && e.date <= yuk.to).map(gelirOlayi);
  const sira = (e: CizgiOlayi) => (e.tur === "gelir" ? 0 : 1);
  return [...gelirler, ...yuk.items.map((o, i) => takvimOlayi(o, i, degiskenler))].sort((a, b) => a.gun.localeCompare(b.gun) || sira(a) - sira(b));
}

/** Tutarı değişken düzenli kalemlerin kimlikleri (ödemeler listesinde "yaklaşık"). */
export const degiskenKalemler = (liste: Pick<DuzenliKalem, "id" | "amountVariable">[] | undefined): ReadonlySet<string> =>
  new Set((liste ?? []).filter((k) => k.amountVariable).map((k) => k.id));

/** Gün grupları (dikey çizgide gün başına bir tarih). */
export function gunlereBol(olaylar: CizgiOlayi[]): { gun: string; olaylar: CizgiOlayi[] }[] {
  const o: { gun: string; olaylar: CizgiOlayi[] }[] = [];
  for (const e of olaylar) {
    const son = o.at(-1);
    if (son?.gun === e.gun) son.olaylar.push(e);
    else o.push({ gun: e.gun, olaylar: [e] });
  }
  return o;
}

// ---------------------------------------------------------------- taksit takvimi

export const TAKSIT_AYLARI = 6;

/** Ay çubukları: yükseklik en büyük aya göre (yalnız görsel; tutar DTO'dan). */
export function taksitCubuklari(t: Pick<TaksitTakvimi, "months">): { anahtar: string; ay: string; toplam: number; oran: number }[] {
  const enBuyuk = Math.max(0, ...t.months.map((m) => m.total));
  return t.months.map((m) => ({
    anahtar: `${m.year}-${m.month}`,
    ay: new Date(Date.UTC(m.year, m.month - 1, 1)).toLocaleDateString("tr-TR", { month: "short", timeZone: "UTC" }),
    toplam: m.total,
    oran: enBuyuk > 0 ? m.total / enBuyuk : 0,
  }));
}

/** Alışverişler: her alışveriş bir kez, ilk göründüğü ayın satırıyla (sıradaki taksit "3/6", kalan tutar). */
export function taksitAlisverisleri(t: Pick<TaksitTakvimi, "months">): (TaksitSatiri & { kart: string })[] {
  const goruldu = new Set<string>();
  const o: (TaksitSatiri & { kart: string })[] = [];
  for (const m of t.months)
    for (const c of m.cards)
      for (const l of c.lines)
        if (!goruldu.has(l.purchaseId)) {
          goruldu.add(l.purchaseId);
          o.push({ ...l, kart: `${c.bankName} ${c.cardName}` });
        }
  return o;
}

/** Bankanın tutarıyla alışverişlerin toplamı arasındaki açıklanamayan farklar (kart + ay). */
export function aciklanamayanlar(t: Pick<TaksitTakvimi, "months">): { anahtar: string; kart: string; ay: string; fark: number; not: string | null }[] {
  return t.months.flatMap((m) =>
    m.cards
      .filter((c) => c.unexplained != null)
      .map((c) => ({
        anahtar: `${m.year}-${m.month}-${c.cardId}`,
        kart: `${c.bankName} ${c.cardName}`,
        ay: new Date(Date.UTC(m.year, m.month - 1, 1)).toLocaleDateString("tr-TR", { month: "long", year: "numeric", timeZone: "UTC" }),
        fark: c.unexplained!,
        not: c.unexplainedNote,
      })),
  );
}

// ---------------------------------------------------------------- düzenli ödemeler

export const SIKLIKLAR = [
  { gun: 7, ad: "Her hafta" },
  { gun: 14, ad: "İki haftada bir" },
  { gun: 30, ad: "Her ay" },
  { gun: 90, ad: "Üç ayda bir" },
  { gun: 365, ad: "Her yıl" },
] as const;
export type Siklik = (typeof SIKLIKLAR)[number]["gun"];
export const siklikAdi = (gun: number) => SIKLIKLAR.find((x) => x.gun === gun)?.ad ?? `${gun} günde bir`;

export const TUR_ADLARI: Record<KalemTuru, string> = {
  subscription: "Abonelik",
  rent: "Kira",
  dues: "Aidat",
  bill: "Fatura",
  loan: "Kredi taksiti",
  tax: "Vergi ve SGK",
  salary: "Maaş",
  transfer_in: "Kişiden gelen para",
  transfer_out: "Kişiye giden para",
  own_transfer: "Kendi hesabına aktarım",
  other: "Diğer",
};
/** Ekle/düzenle seçenekleri: kendi hesabına aktarım yalnız tespitten (D19), elle eklenmez. */
export const SECILEBILIR_TURLER = (Object.keys(TUR_ADLARI) as KalemTuru[]).filter((t) => t !== "own_transfer");
/** Backend'in varsayılan yönü (CreateRecurringHandler): maaş ve kişiden gelen para gelir, diğerleri gider. */
export const turYonu = (t: KalemTuru): "A" | "B" => (t === "salary" || t === "transfer_in" ? "A" : "B");

export interface KalemGruplari {
  gelir: DuzenliKalem[];
  gider: DuzenliKalem[];
  kendi: DuzenliKalem[];
  reddedilen: DuzenliKalem[];
}

/** Gelir ve gider ayrı; kendi hesabına aktarım ayrı ve sakin; reddedilenler kapalı listede. Sıra backend'in (gelir, tutar). */
export function kalemGruplari(liste: DuzenliKalem[]): KalemGruplari {
  const g: KalemGruplari = { gelir: [], gider: [], kendi: [], reddedilen: [] };
  for (const k of liste) {
    if (k.status === "rejected") g.reddedilen.push(k);
    else if (k.type === "own_transfer") g.kendi.push(k);
    else if (k.direction === "A") g.gelir.push(k);
    else g.gider.push(k);
  }
  return g;
}

export interface KalemEtiketi {
  metin: string;
  tur: "gri" | "mavi" | "kirmizi";
}

/** Satır etiketleri: otomatik bulunan soru sormaz (D10), yalnız etiket; fiyat artışı ve değişken tutar belli. */
export function kalemEtiketleri(k: DuzenliKalem): KalemEtiketi[] {
  const o: KalemEtiketi[] = [];
  if (k.priceIncrease && k.previousAmount != null) o.push({ metin: "Fiyat arttı", tur: "kirmizi" });
  if (k.autoDetected) o.push({ metin: "Otomatik bulundu", tur: "gri" });
  if (k.status === "manual") o.push({ metin: "Elle eklendi", tur: "mavi" });
  if (k.status === "confirmed") o.push({ metin: "Onaylı", tur: "mavi" });
  if (k.amountVariable) o.push({ metin: "Tutarı değişken", tur: "gri" });
  if (k.activity === "overdue") o.push({ metin: "Beklenen tarih geçti", tur: "gri" });
  return o;
}

/** "Her ay · sonraki 5 Ocak" (dayOfMonth ve tarih DTO'dan). */
export function kalemAltMetni(k: Pick<DuzenliKalem, "periodDays" | "nextExpectedDate" | "type">): string {
  return [k.type === "own_transfer" ? null : siklikAdi(k.periodDays), k.nextExpectedDate ? `sonraki ${tarih(k.nextExpectedDate, "gunAy")}` : null]
    .filter(Boolean)
    .join(" · ");
}

/** Fiyat artışı ya da değişken tutar açıklaması (tutarlar DTO'dan). */
export function tutarNotu(k: DuzenliKalem): string | null {
  if (k.priceIncrease && k.previousAmount != null) return `${tutar(k.previousAmount)} yerine ${tutar(k.expectedAmount)}`;
  if (k.amountVariable && k.forecastAmount !== k.expectedAmount) return `Tahminde ${tutar(k.forecastAmount)}`;
  return null;
}

/** Kendi hesabına aktarım: karşı bacağı bağlı bir hesapta görünüyorsa tahmine girmez (D19). */
export const kendiNotu = (k: Pick<DuzenliKalem, "inForecast">) =>
  k.inForecast ? "Karşı hesabın bağlı değil; aktarım tahminde gider sayılıyor." : "Tahmine girmiyor: karşı hesabın da bağlı, toplam değişmez.";

// ---------------------------------------------------------------- ekle / düzenle formu

export interface KalemFormu {
  ad: string;
  tur: KalemTuru;
  yon: "A" | "B";
  tutar: number | null;
  siklik: Siklik;
  sonraki: string;
}

/** İstemci denetimi backend'in kurallarıyla (CreateRecurringValidator, UpdateRecurringValidator). */
export function formHatasi(f: Pick<KalemFormu, "ad" | "tutar"> & { sonraki?: string }, bugun: string | null): string | null {
  const ad = f.ad.trim();
  if (!ad) return "Bir ad yaz.";
  if (ad.length > 128) return "Ad en çok 128 karakter olabilir.";
  if (f.tutar == null) return "Tutarı yaz.";
  if (f.sonraki !== undefined) {
    if (!f.sonraki) return "Sonraki tarihi seç.";
    if (bugun && f.sonraki < bugun) return "Sonraki tarih bugünden önce olamaz.";
  }
  return null;
}
