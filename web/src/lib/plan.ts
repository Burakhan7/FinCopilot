import type { components } from "./api/sema";
import { tarih } from "./bicim";
import { guidMi } from "./hareketler";

/**
 * Plan ekranının istemci tarafı (W6). İstemci para toplamaz, çıkarmaz, bölmez: her tutar bir DTO alanı (günlük bakiye
 * `days[]`, en düşük `lowest`, aktarım bakiyeleri `transfers[].balances`, simülasyon cevabı `verdict`). Burada yalnız seçim
 * (hangi gün, hangi hesap), karşılaştırma (eksi mi) ve çizim ölçeği var.
 */
export type Tahmin = components["schemas"]["ForecastDto"];
export type TahminGunu = components["schemas"]["CashDayDto"];
export type NakitOlayi = components["schemas"]["CashEventDto"];
export type HesapRiski = components["schemas"]["AccountRiskDto"];
export type Aktarim = components["schemas"]["PreventiveTransferDto"];
export type AktarimBakiyesi = components["schemas"]["TransferBalanceDto"];
export type Simulasyon = components["schemas"]["SimulationDto"];
export type SimulasyonAyi = components["schemas"]["SimulationMonthDto"];
export type SimulasyonIstegi = components["schemas"]["SimulateExpenseRequest"];
export type KmhOzeti = components["schemas"]["KmhOverviewDto"];
export type KmhHesabi = components["schemas"]["KmhAccountDto"];
export type KmhGecmisi = components["schemas"]["KmhHistoryDto"];

// ---------------------------------------------------------------- dönem ve hesap (adreste)

export const DONEMLER = [30, 60, 90] as const;
export type Donem = (typeof DONEMLER)[number];

/** `?gun=60` → 60; tanınmayan değer 30 (varsayılan). */
export function donemAyristir(v: string | null | undefined): Donem {
  const n = Number(v);
  return (DONEMLER as readonly number[]).includes(n) ? (n as Donem) : 30;
}

/** `?hesap={id}`: tahmindeki bir TL vadesiz hesapsa o, değilse null (toplam). Uyarıdan gelen eski hesap da toplama düşer. */
export function hesapAyristir(v: string | null | undefined, t: Pick<Tahmin, "accounts">): string | null {
  return v && guidMi(v) && t.accounts.some((a) => a.accountId === v) ? v : null;
}

/** Plan adresi: varsayılanlar adrese yazılmaz (`/plan`). */
export function planAdresi(donem: Donem, hesap: string | null): string {
  const q = new URLSearchParams();
  if (donem !== 30) q.set("gun", String(donem));
  if (hesap) q.set("hesap", hesap);
  const s = q.toString();
  return s ? `/plan?${s}` : "/plan";
}

/** "30 günde en düşük": aktarım tablosunun sütun başlığı seçilen dönemi söyler. */
export const donemBasligi = (d: Donem) => `${d} günde en düşük`;

// ---------------------------------------------------------------- grafik

export interface Cubuk {
  gun: string;
  /** Seçilen görünümün gün sonu bakiyesi (toplam ya da hesabın), DTO'dan aynen. */
  bakiye: number;
  /** Kırmızı çubuk: görünümün kendi bakiyesi eksi (toplamda toplam, hesapta o hesap). */
  risk: boolean;
  /** Yalnız toplam görünümünde: o gün bir hesap eksi (eksenin altında küçük kırmızı işaret; çubuk kırmızı olmaz). */
  hesapEksi: boolean;
}

const hesapBakiyesi = (d: TahminGunu, hesap: string) => d.accounts.find((a) => a.accountId === hesap)?.balance ?? 0;

export function cubuklar(t: Pick<Tahmin, "days">, hesap: string | null): Cubuk[] {
  return t.days.map((d) => {
    if (hesap) {
      const b = hesapBakiyesi(d, hesap);
      return { gun: d.date, bakiye: b, risk: b < 0, hesapEksi: false };
    }
    return { gun: d.date, bakiye: d.total, risk: d.total < 0, hesapEksi: d.accounts.some((a) => a.balance < 0) };
  });
}

/** En düşük gün: toplamda backend'in `lowest`/`lowestDate`'i; hesapta günler içinden seçilen (ilk) en düşük. */
export function enDusuk(t: Pick<Tahmin, "days" | "lowest" | "lowestDate">, hesap: string | null): { gun: string; bakiye: number; sira: number } {
  if (!hesap)
    return {
      gun: t.lowestDate,
      bakiye: t.lowest,
      sira: Math.max(
        0,
        t.days.findIndex((d) => d.date === t.lowestDate),
      ),
    };
  let sira = 0;
  t.days.forEach((d, i) => {
    if (hesapBakiyesi(d, hesap) < hesapBakiyesi(t.days[sira]!, hesap)) sira = i;
  });
  return {
    gun: t.days[sira]!.date,
    bakiye: hesapBakiyesi(t.days[sira]!, hesap),
    sira,
  };
}

/** Çizim ölçeği (yalnız görsel): sıfır çizgisi `sifir` oranında (üstten), çubuk tepesi ve dibi 0–1. */
export interface Olcek {
  sifir: number;
  /** Çubuğun üst ve alt kenarı, grafiğin üstünden oran olarak. */
  kenar: (bakiye: number) => { ust: number; alt: number };
}

export function olcek(c: Cubuk[]): Olcek {
  const ust = Math.max(0, ...c.map((x) => x.bakiye));
  const alt = Math.min(0, ...c.map((x) => x.bakiye));
  const aralik = ust - alt || 1;
  const sifir = ust / aralik;
  // En küçük görünür boy (ince çubuk kaybolmasın): %1,5.
  const en = 0.015;
  return {
    sifir,
    kenar: (b) => {
      const y = (ust - b) / aralik;
      return b >= 0 ? { ust: Math.min(y, sifir - en), alt: sifir } : { ust: sifir, alt: Math.max(y, sifir + en) };
    },
  };
}

/**
 * Tarih yazıları: çubuğun gerçek gününe hizalı (çubuk ortası); 30 günde 5, 60'ta 10, 90'da 15 günde bir. Dar ekranda (çubuk
 * genişliği 30 günlükle aynı, 60/90 kayar) 10 günde bir: yazılar çakışmasın.
 */
export function eksenEtiketleri(gunler: string[], dar = false): { sira: number; gun: string; metin: string }[] {
  const adim = dar ? 10 : gunler.length > 61 ? 15 : gunler.length > 31 ? 10 : 5;
  const o: { sira: number; gun: string; metin: string }[] = [];
  for (let i = 0; i < gunler.length; i += adim) o.push({ sira: i, gun: gunler[i]!, metin: kisaGun(gunler[i]!) });
  return o;
}

/** "29 Ara". */
export const kisaGun = (gun: string) =>
  new Intl.DateTimeFormat("tr-TR", {
    day: "numeric",
    month: "short",
    timeZone: "UTC",
  }).format(new Date(`${gun}T00:00:00Z`));

/** Günün olayları; hesap seçiliyse yalnız o hesabınkiler (hesabı bilinmeyenler toplamda). */
export function gunOlaylari(t: Pick<Tahmin, "events">, gun: string, hesap: string | null): NakitOlayi[] {
  return t.events.filter((e) => e.date === gun && (!hesap || e.accountId === hesap));
}

/** Görünümdeki riskler: toplamda hepsi, hesapta yalnız o hesabınki. */
export const gorunumRiskleri = (t: Pick<Tahmin, "risks">, hesap: string | null) => (hesap ? t.risks.filter((r) => r.accountId === hesap) : t.risks);

/** Risk yalnız harcama hızından mı (değişken harcama, kart tahmini): bilinen olaylarla eksiye düşmüyor → aktarım önerilmez (8A). */
export const egilimMi = (t: Pick<Tahmin, "knownRisks">, r: Pick<HesapRiski, "accountId">) => !t.knownRisks.some((k) => k.accountId === r.accountId);

/** Kırmızı çubukların anlamı (gerçek kural); kırmızı gün yoksa açıklama da yok. */
export function kirmiziAciklamasi(c: Cubuk[], hesap: string | null): string | null {
  if (hesap) return c.some((x) => x.risk) ? "Kırmızı: bu hesabın eksiye düştüğü günler." : null;
  const parcalar = [
    c.some((x) => x.risk) && "Kırmızı çubuk: toplamın eksiye düştüğü günler.",
    c.some((x) => x.hesapEksi) && "Alttaki kırmızı işaret: bir hesabının eksiye düştüğü günler.",
  ].filter(Boolean);
  return parcalar.length ? parcalar.join(" ") : null;
}

/** Toplam artıdayken eksiye düşen hesaplar (Zeynep): toplam görünümde bunu ayrıca söyleriz. */
export function toplamArtidaHesapEksi(t: Pick<Tahmin, "firstNegative" | "risks">, hesap: string | null): HesapRiski[] {
  return hesap || t.firstNegative ? [] : t.risks;
}

// ---------------------------------------------------------------- aktarım tablosu

/** Satırlar: önce hedef, sonra kaynaklar (DTO sırası). */
export const aktarimSatirlari = (a: Pick<Aktarim, "balances">) =>
  [...a.balances].sort((x, y) => (x.role === y.role ? 0 : x.role === "target" ? -1 : 1));

// ---------------------------------------------------------------- simülasyon

export type SimulasyonTuru = SimulasyonIstegi["type"];
export const SIM_TURLERI: { deger: SimulasyonTuru; ad: string }[] = [
  { deger: "one_off", ad: "Tek seferlik" },
  { deger: "installment", ad: "Taksitli" },
  { deger: "monthly", ad: "Her ay" },
];
/** Backend sınırı (SimulateExpenseValidator): taksit 1–36; istemcide 2–36 (1 taksit = tek seferlik). */
export const SIM_TAKSIT_EN_COK = 36;

export type CevapHali = "kaldirirsin" | "zorlanirsin" | "kaldiramazsin" | "zaten";

/** Cevabın görünüşü backend'in `verdict`'inden; metin `verdictText` aynen. Kırmızı yalnız kaldıramazsın. */
export function cevapHali(s: Pick<Simulasyon, "verdict">): CevapHali {
  switch (s.verdict) {
    case "cannot":
      return "kaldiramazsin";
    case "strained":
      return "zorlanirsin";
    case "already_negative":
      return "zaten";
    default:
      return "kaldirirsin";
  }
}

export const ayAdi = (m: Pick<SimulasyonAyi, "year" | "month">) =>
  new Intl.DateTimeFormat("tr-TR", {
    month: "long",
    year: "numeric",
    timeZone: "UTC",
  }).format(new Date(Date.UTC(m.year, m.month - 1, 1)));

/** İlk 3 ay "tahmin", sonrası "kaba tahmin" (yalnız düzenli kalemler, taksitler ve medyan değişken harcama). */
export const guvenilirlikAdi = (r: string) => (r === "rough" ? "Kaba tahmin" : "Tahmin");

// ---------------------------------------------------------------- KMH

/** hic: son 12 ayda hiç kullanılmamış (sakin metin, tablo yok); gecmis: kullanılmış, şu an değil; simdi: en az bir hesap eksi. */
export function kmhHali(k: Pick<KmhOzeti, "inKmh" | "pastUse">): "hic" | "gecmis" | "simdi" {
  return k.inKmh.length > 0 ? "simdi" : k.pastUse.length > 0 ? "gecmis" : "hic";
}

/** Geçmiş dönem: bankanın tahakkuku (`actual`) varsa o, yoksa tahmin ("tahmini"). Seçim, hesap yok. */
export function gecmisTutari(h: KmhGecmisi): {
  tutar: number;
  kaynak: "banka" | "tahmini";
} {
  return h.actual !== null ? { tutar: h.actual, kaynak: "banka" } : { tutar: h.estimate.total, kaynak: "tahmini" };
}

/** "1 Aralık – 29 Aralık 2026" ya da aynı ayda "1–29 Aralık 2026". */
export function donemMetni(from: string, to: string): string {
  const yil = to.slice(0, 4);
  if (from.slice(0, 7) === to.slice(0, 7)) return `${+from.slice(8, 10)}–${tarih(to, "gunAy")} ${yil}`;
  return from.slice(0, 4) === yil ? `${tarih(from, "gunAy")} – ${tarih(to, "gunAy")} ${yil}` : `${tarih(from, "gunAyYil")} – ${tarih(to, "gunAyYil")}`;
}

/** Son 12 ayın dönemi (bütün hesaplarda aynı pencere): ilk hesabın `paid` aralığı; hesap yoksa null. */
export function odenenDonemi(k: Pick<KmhOzeti, "inKmh" | "pastUse">): { from: string; to: string } | null {
  const a = k.inKmh[0] ?? k.pastUse[0];
  return a ? { from: a.paid.from, to: a.paid.to } : null;
}
