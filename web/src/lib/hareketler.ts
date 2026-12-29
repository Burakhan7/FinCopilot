import type { components } from "./api/sema";
import { tarih, tutar, yuzde } from "./bicim";
import { gunEkle, istanbulGunu } from "./bugun";

/**
 * Hareketler (W4): filtre ↔ adres, liste sorgusu, gün grupları (İstanbul günü), dağılım dönemleri ve karşılaştırma
 * cümlesi, kategori değiştirmede yön kuralı. İstemci para hesaplamaz: tutarlar DTO alanlarından aynen.
 */
export type Hareket = components["schemas"]["TransactionDto"];
export type HareketSayfasi = components["schemas"]["TransactionPageDto"];
export type Dagilim = components["schemas"]["SpendingBreakdownDto"];
export type DagilimGrubu = components["schemas"]["SpendingGroupDto"];
export type KategoriDugumu = components["schemas"]["CategoryNodeDto"];
export type KategoriRef = components["schemas"]["CategoryRefDto"];
export type HareketTuru = "account" | "card";

export const SAYFA_BOYU = 50;
export const ARAMA_EN_AZ = 2;
export const ARAMA_EN_COK = 100;
export const ARAMA_BEKLEME_MS = 300;

const GUN = /^\d{4}-\d{2}-\d{2}$/;
const GUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

export const turMu = (v: string): v is HareketTuru => v === "account" || v === "card";
export const guidMi = (v: string) => GUID.test(v);

function gunMu(v: string | null | undefined): v is string {
  if (!v || !GUN.test(v)) return false;
  const d = new Date(`${v}T00:00:00Z`);
  return !Number.isNaN(d.getTime()) && d.toISOString().slice(0, 10) === v;
}

/** Adresteki liste filtreleri. Arama metni adrese yazılmaz (kişisel veri; yalnız bellekte). */
export interface Filtre {
  bas?: string;
  bit?: string;
  kategori?: number;
  kategorisiz?: boolean;
  tahmini?: boolean;
  hesap?: string;
  kart?: string;
}

type Okunur = { get(ad: string): string | null };

/**
 * Adres → filtre. Geçersiz değerler yok sayılır (bozuk adres ekranı bozmaz). Kategori ile Kategorisiz, hesap ile kart
 * birlikte olamaz (backend de ikisini birlikte kabul etmez): ilki kalır.
 */
export function filtreOku(p: Okunur): Filtre {
  const f: Filtre = {};
  const bas = p.get("bas");
  const bit = p.get("bit");
  if (gunMu(bas)) f.bas = bas;
  if (gunMu(bit)) f.bit = bit;
  if (f.bas && f.bit && f.bas > f.bit) {
    delete f.bas;
    delete f.bit;
  }
  const k = p.get("kategori");
  if (k && /^\d{1,4}$/.test(k) && +k > 0) f.kategori = +k;
  if (p.get("kategorisiz") === "1" && f.kategori === undefined) f.kategorisiz = true;
  if (p.get("tahmini") === "1") f.tahmini = true;
  const h = p.get("hesap");
  const c = p.get("kart");
  if (h && guidMi(h)) f.hesap = h.toLowerCase();
  else if (c && guidMi(c)) f.kart = c.toLowerCase();
  return f;
}

/** Filtre → sorgu metni (sabit sıra; boşsa ""). */
export function filtreYaz(f: Filtre): string {
  const p = new URLSearchParams();
  if (f.bas) p.set("bas", f.bas);
  if (f.bit) p.set("bit", f.bit);
  if (f.kategori !== undefined) p.set("kategori", String(f.kategori));
  else if (f.kategorisiz) p.set("kategorisiz", "1");
  if (f.tahmini) p.set("tahmini", "1");
  if (f.hesap) p.set("hesap", f.hesap);
  else if (f.kart) p.set("kart", f.kart);
  const s = p.toString();
  return s ? `?${s}` : "";
}

export const filtreBos = (f: Filtre) => filtreYaz(f) === "";

/** Arama metni sorguya girer mi: kırpılmış 2–100 karakter. */
export function aramaMetni(q: string): string | undefined {
  const t = q.trim();
  return t.length >= ARAMA_EN_AZ && t.length <= ARAMA_EN_COK ? t : undefined;
}

export type ListeSorgusu = {
  from?: string;
  to?: string;
  category?: number;
  uncategorized?: boolean;
  lowConfidence?: boolean;
  accountId?: string;
  cardId?: string;
  q?: string;
};

export function listeSorgusu(f: Filtre, q: string): ListeSorgusu {
  const s: ListeSorgusu = {};
  if (f.bas) s.from = f.bas;
  if (f.bit) s.to = f.bit;
  if (f.kategori !== undefined) s.category = f.kategori;
  else if (f.kategorisiz) s.uncategorized = true;
  if (f.tahmini) s.lowConfidence = true;
  if (f.hesap) s.accountId = f.hesap;
  else if (f.kart) s.cardId = f.kart;
  const a = aramaMetni(q);
  if (a) s.q = a;
  return s;
}

// ---------------------------------------------------------------- tarih ve gün grupları

const AYLAR = ["Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran", "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık"];
export const ayAdi = (gun: string) => AYLAR[+gun.slice(5, 7) - 1]!;
const ayBasi = (gun: string) => `${gun.slice(0, 7)}-01`;
/** Ayın son günü. */
export function aySonu(gun: string): string {
  const y = +gun.slice(0, 4);
  const a = +gun.slice(5, 7);
  return new Date(Date.UTC(y, a, 0)).toISOString().slice(0, 10);
}
/** n ay önceki ayın ilk günü (n = 0 → bu ayın). */
export function ayKaydir(gun: string, n: number): string {
  const y = +gun.slice(0, 4);
  const a = +gun.slice(5, 7) - 1 - n;
  return new Date(Date.UTC(y, a, 1)).toISOString().slice(0, 10);
}

/** Gün başlığı: "Bugün", "Dün", aynı yılda "27 Aralık", başka yılda "27 Aralık 2025" (İstanbul günü). */
export function gunBasligi(gun: string, bugun: string): string {
  if (gun === bugun) return "Bugün";
  if (gun === gunEkle(bugun, -1)) return "Dün";
  return gun.slice(0, 4) === bugun.slice(0, 4) ? tarih(gun, "gunAy") : `${tarih(gun, "gunAy")} ${gun.slice(0, 4)}`;
}

export type ListeOgesi =
  | { tur: "gun"; anahtar: string; gun: string; baslik: string }
  | { tur: "satir"; anahtar: string; gun: string; h: Hareket };

/** Satırlar (yeniden eskiye) → gün başlıklı düz liste (sanal liste için). */
export function gunlereBol(satirlar: Hareket[], bugun: string): ListeOgesi[] {
  const o: ListeOgesi[] = [];
  let son = "";
  for (const h of satirlar) {
    const gun = istanbulGunu(h.occurredAt);
    if (gun !== son) {
      son = gun;
      o.push({ tur: "gun", anahtar: `g:${gun}`, gun, baslik: gunBasligi(gun, bugun) });
    }
    o.push({ tur: "satir", anahtar: `${h.kind}:${h.id}`, gun, h });
  }
  return o;
}

/** "1–29 Kasım", "Kasım 2026" (tam ay), "1 Ekim – 29 Aralık", yıl farklıysa yıllı. */
export function aralikMetni(bas: string, bit: string): string {
  const ayniYil = bas.slice(0, 4) === bit.slice(0, 4);
  if (bas.slice(0, 7) === bit.slice(0, 7)) {
    if (bas === ayBasi(bas) && bit === aySonu(bas)) return `${ayAdi(bas)} ${bas.slice(0, 4)}`;
    if (bas === bit) return tarih(bas, "gunAy");
    return `${+bas.slice(8, 10)}–${tarih(bit, "gunAy")}`;
  }
  if (ayniYil) return `${tarih(bas, "gunAy")} – ${tarih(bit, "gunAy")}`;
  return `${tarih(bas, "gunAy")} ${bas.slice(0, 4)} – ${tarih(bit, "gunAy")} ${bit.slice(0, 4)}`;
}

// ---------------------------------------------------------------- liste ay seçimi

export interface AySecenegi {
  deger: string;
  etiket: string;
  bas?: string;
  bit?: string;
}

/** Liste ay çipi: tüm aylar + son 13 ay (12 aylık geçmiş + bu ay); adresteki başka aralık ayrıca. */
export function aySecenekleri(bugun: string, f: Filtre): { secenekler: AySecenegi[]; secili: string } {
  const secenekler: AySecenegi[] = [{ deger: "", etiket: "Tüm aylar" }];
  for (let i = 0; i < 13; i++) {
    const bas = ayKaydir(bugun, i);
    const bit = i === 0 ? bugun : aySonu(bas);
    const etiket = bas.slice(0, 4) === bugun.slice(0, 4) ? ayAdi(bas) : `${ayAdi(bas)} ${bas.slice(0, 4)}`;
    secenekler.push({ deger: `${bas}_${bit}`, etiket, bas, bit });
  }
  if (!f.bas && !f.bit) return { secenekler, secili: "" };
  const bas = f.bas ?? "";
  const bit = f.bit ?? "";
  // Bu ay: bitiş bugün ya da ay sonu (dağılımdan "Bu ay" ile gelen) aynı seçenek.
  const eslesen = secenekler.find((s) => s.bas === bas && (s.bit === bit || (s.bit === bugun && bit === aySonu(bugun))));
  if (eslesen) return { secenekler, secili: eslesen.deger };
  const deger = `${bas}_${bit}`;
  const etiket = bas && bit ? aralikMetni(bas, bit) : bas ? `${tarih(bas, "gunAy")} sonrası` : `${tarih(bit, "gunAy")} öncesi`;
  return { secenekler: [...secenekler, { deger, etiket, bas: f.bas, bit: f.bit }], secili: deger };
}

// ---------------------------------------------------------------- dağılım dönemleri

export type Donem = "bu-ay" | "gecen-ay" | "3-ay" | "yil";
export const DONEMLER: { deger: Donem; etiket: string }[] = [
  { deger: "bu-ay", etiket: "Bu ay" },
  { deger: "gecen-ay", etiket: "Geçen ay" },
  { deger: "3-ay", etiket: "3 ay" },
  { deger: "yil", etiket: "Yıl" },
];
export const donemMi = (v: string | null): v is Donem => DONEMLER.some((d) => d.deger === v);

/** Bu ay = 1'i–bugün; geçen ay = önceki ayın tamamı; 3 ay = bu ay + önceki 2; yıl = bu ay + önceki 11 (≤ 366 gün). */
export function donemAraligi(d: Donem, bugun: string): { bas: string; bit: string } {
  switch (d) {
    case "bu-ay":
      return { bas: ayBasi(bugun), bit: bugun };
    case "gecen-ay": {
      const bas = ayKaydir(bugun, 1);
      return { bas, bit: aySonu(bas) };
    }
    case "3-ay":
      return { bas: ayKaydir(bugun, 2), bit: bugun };
    case "yil":
      return { bas: ayKaydir(bugun, 11), bit: bugun };
  }
}

/** Dönem adı ("Aralık harcaman" başlığı): bu ay ve geçen ay için ay adı. */
export function donemBasligi(d: Donem, bugun: string): string {
  if (d === "bu-ay") return `${ayAdi(bugun)} harcaman`;
  if (d === "gecen-ay") return `${ayAdi(ayKaydir(bugun, 1))} harcaman`;
  return d === "3-ay" ? "Son 3 ayın harcaması" : "Son 12 ayın harcaması";
}

/**
 * Karşılaştırma cümlesi: aralık her zaman previous.from/to'dan yazılır (dönem adından değil). changePercent null
 * (önceki dönemde harcama yok) ya da "Yıl" → cümle yok. Çıkarma yapılmaz: yüzde ve önceki toplam DTO'dan.
 */
export function karsilastirmaCumlesi(b: Pick<Dagilim, "changePercent" | "previous">, d: Donem): string | null {
  if (d === "yil" || b.changePercent === null) return null;
  const aralik = aralikMetni(b.previous.from, b.previous.to);
  const onceki = `${aralik} döneminde ${tutar(b.previous.total)} harcamıştın`;
  if (b.changePercent === 0) return `${onceki}; bu dönem aynı.`;
  const oran = yuzde(Math.abs(b.changePercent) / 100, Number.isInteger(b.changePercent) ? 0 : 1);
  return `${onceki}; bu dönem ${oran} ${b.changePercent > 0 ? "daha fazla" : "daha az"}.`;
}

// ---------------------------------------------------------------- kategoriler

export interface KategoriSecenegi {
  id: number;
  slug: string;
  ad: string;
  /** Alt kategori ise üstünün adı (arama ve girinti). */
  ust: string | null;
  isIncome: boolean;
  isTransfer: boolean;
}

/** /categories ağacı → düz liste (üst, ardından altları; backend sırası korunur). */
export function kategorileriDuzle(agac: KategoriDugumu[]): KategoriSecenegi[] {
  const o: KategoriSecenegi[] = [];
  const gez = (d: KategoriDugumu, ust: string | null) => {
    o.push({ id: d.id, slug: d.slug, ad: d.name, ust, isIncome: d.isIncome, isTransfer: d.isTransfer });
    for (const c of d.children) gez(c, d.name);
  };
  for (const d of agac) gez(d, null);
  return o;
}

/** Bir kategori kimliği ve altlarının kimlikleri (liste filtresi backend'de altları da kapsar). */
export function altlariyla(agac: KategoriDugumu[], id: number): Set<number> {
  const bul = (ds: KategoriDugumu[]): KategoriDugumu | null => {
    for (const d of ds) {
      if (d.id === id) return d;
      const c = bul(d.children);
      if (c) return c;
    }
    return null;
  };
  const s = new Set<number>([id]);
  const gez = (d: KategoriDugumu) => d.children.forEach((c) => (s.add(c.id), gez(c)));
  const d = bul(agac);
  if (d) gez(d);
  return s;
}

export type HareketYonu = "gider" | "gelir" | "iade";

export function hareketYonu(h: Pick<Hareket, "direction" | "isRefund">): HareketYonu {
  if (h.isRefund) return "iade";
  return h.direction === "A" ? "gelir" : "gider";
}

/**
 * Yön kuralı: gider satırı → gider + transfer; gelir satırı → gelir + transfer; iade satırı → gider + transfer + İade.
 * Transferlerden yöne ters olan çıkar (gider satırında Gelen Transfer, gelir ve iade satırında Giden Transfer).
 */
export function yoneUygunlar(liste: KategoriSecenegi[], yon: HareketYonu): KategoriSecenegi[] {
  return liste.filter((k) => {
    if (k.isTransfer) {
      if (k.slug === "transfer-gelen") return yon !== "gider";
      if (k.slug === "transfer-giden") return yon === "gider";
      return true;
    }
    if (yon === "gider") return !k.isIncome;
    if (yon === "gelir") return k.isIncome;
    return !k.isIncome || k.slug === "iade";
  });
}

/** Kategori araması: ad ya da üst adında geçen (Türkçe büyük/küçük harf duyarsız). */
export function kategoriAra(liste: KategoriSecenegi[], q: string): KategoriSecenegi[] {
  const t = q.trim().toLocaleLowerCase("tr-TR");
  if (!t) return liste;
  return liste.filter((k) => k.ad.toLocaleLowerCase("tr-TR").includes(t) || (k.ust?.toLocaleLowerCase("tr-TR").includes(t) ?? false));
}

/** Düzeltilen satır bu filtreden çıktı mı (yerinde soluk kalır, "Bu filtreden çıktı"). */
export function filtredenCikti(h: Pick<Hareket, "category" | "lowConfidence">, f: Filtre, kapsam: Set<number> | null): boolean {
  if (f.kategorisiz && h.category) return true;
  if (f.kategori !== undefined && kapsam && (!h.category || !kapsam.has(h.category.id))) return true;
  if (f.tahmini && !h.lowConfidence) return true;
  return false;
}

// ---------------------------------------------------------------- hesap / kart adı

export type HesapOzeti = Pick<components["schemas"]["AccountDto"], "id" | "bankName" | "name" | "hspNoMasked">;
export type KartOzeti = Pick<components["schemas"]["CardDto"], "id" | "bankName" | "name" | "sonNo">;
export type BankaOzeti = { hhsKod: string; name: string };

/** "Marmara Bank, Bonus •• 4821" / "Ege Bank, Vadesiz"; hesap ya da kart listede yoksa yalnız banka adı. */
export function kaynakAdi(
  h: Pick<Hareket, "kind" | "accountId" | "cardId" | "bankCode">,
  v: { hesaplar?: HesapOzeti[]; kartlar?: KartOzeti[]; bankalar?: BankaOzeti[] },
): string {
  if (h.kind === "card") {
    const k = v.kartlar?.find((x) => x.id === h.cardId);
    // Kart numarası adından ayrı satıra düşmesin (bölünmeyen boşluk).
    if (k) return `${k.bankName}, ${k.name ?? "kart"}${k.sonNo ? `\u00a0••\u00a0${k.sonNo}` : ""}`;
  } else {
    const a = v.hesaplar?.find((x) => x.id === h.accountId);
    if (a) return `${a.bankName}, ${a.name ?? a.hspNoMasked ?? "hesap"}`;
  }
  return v.bankalar?.find((b) => b.hhsKod === h.bankCode)?.name ?? "Banka";
}
