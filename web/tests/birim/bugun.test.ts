import { describe, expect, it } from "vitest";
import {
  type CizgiOlayi,
  type GunlukLimit,
  type MaasKaynagi,
  cizgiBasligi,
  cizgiKesik,
  cizgiYerlesimi,
  donemCumlesi,
  etiketOzeti,
  gunAraligi,
  gunCumlesi,
  gunEkle,
  gunFarki,
  karsilama,
  limitHali,
  tahminGunu,
  yukumlulukGunu,
} from "@/lib/bugun";
import { tutar } from "@/lib/bicim";

const NB = "\u00a0";
const limit = (o: Partial<GunlukLimit> = {}): GunlukLimit => ({
  until: "2027-01-15",
  paydaySource: "salary",
  days: 5,
  cashStartOfDay: 10_000,
  reserved: 3_000,
  safetyBuffer: 1_000,
  dailyLimit: 1_200,
  spentToday: 200,
  remainingToday: 1_000,
  deficit: 0,
  explanation: "",
  ...o,
});

describe("limitHali", () => {
  it("açık: ayrılanlar nakdi aşıyor", () => expect(limitHali(limit({ cashStartOfDay: 1_000, deficit: 3_000, dailyLimit: 0, remainingToday: 0 }))).toBe("acik"));
  it("tampon: ödemelere yetiyor, güvenlik payı eksik", () =>
    expect(limitHali(limit({ cashStartOfDay: 3_500, deficit: 500, dailyLimit: 0, remainingToday: 0 }))).toBe("tampon"));
  it("ayrılan tam nakit kadarsa tampon (aşmıyor)", () =>
    expect(limitHali(limit({ cashStartOfDay: 3_000, deficit: 1_000, dailyLimit: 0, remainingToday: 0 }))).toBe("tampon"));
  it("aşıldı", () => expect(limitHali(limit({ spentToday: 1_500, remainingToday: 0 }))).toBe("asildi"));
  it("sıfır limit, harcama yok", () => expect(limitHali(limit({ dailyLimit: 0, spentToday: 0, remainingToday: 0 }))).toBe("sifir"));
  it("harcama yok", () => expect(limitHali(limit({ spentToday: 0, remainingToday: 1_200 }))).toBe("harcamaYok"));
  it("normal", () => expect(limitHali(limit())).toBe("normal"));
});

describe("gün cümleleri (paydaySource)", () => {
  it.each([
    ["salary", 5, "Maaşa 5 gün var."],
    ["salary", 1, "Maaş yarın."],
    ["setting", 5, "Maaşa 5 gün var (maaş günü ayarından)."],
    ["transfer_in", 5, "Sonraki düzenli gelirine 5 gün var."],
    ["rolling_30", 30, "Düzenli gelir bulunamadı; limit önümüzdeki 30 güne bölündü."],
    ["yeni_kaynak", 4, "Limit 4 güne bölündü."],
  ])("%s, %i gün", (k, n, m) => expect(gunCumlesi({ paydaySource: k as MaasKaynagi, days: n })).toBe(m));

  it("maaş olmayan kaynakta 'maaş' denmez", () => {
    for (const k of ["transfer_in", "rolling_30", "baska"] as MaasKaynagi[]) {
      expect(gunCumlesi({ paydaySource: k, days: 7 })).not.toMatch(/maaş/i);
      expect(cizgiBasligi(limit({ paydaySource: k }), 100, 1)).not.toMatch(/maaş/i);
      expect(donemCumlesi(limit({ paydaySource: k }))).not.toMatch(/maaş/i);
    }
  });

  it("çizgi başlığı totalKnown'u yazar; 90 günle kesilirse '90 gün içinde'", () => {
    expect(cizgiBasligi(limit(), 30_000, 4)).toBe(`Maaşa kadar 30.000,00${NB}₺ ödeme var`);
    expect(cizgiBasligi(limit({ paydaySource: "rolling_30", days: 30 }), 0, 0)).toBe("Önümüzdeki 30 günde bilinen ödeme yok.");
    expect(cizgiBasligi(limit({ paydaySource: "rolling_30", days: 30 }), 31_000, 3)).toBe(`Önümüzdeki 30 günde 31.000,00${NB}₺ ödeme var`);
    expect(cizgiBasligi(limit({ days: 120 }), 5, 1)).toBe(`90 gün içinde 5,00${NB}₺ ödeme var`);
  });
});

describe("ufuklar", () => {
  it("obligations: maaştan önceki son güne kadar (days − 1), 0–90", () => {
    expect(yukumlulukGunu({ days: 1 })).toBe(0);
    expect(yukumlulukGunu({ days: 2 })).toBe(1);
    expect(yukumlulukGunu({ days: 30 })).toBe(29);
    expect(yukumlulukGunu({ days: 91 })).toBe(90);
    expect(yukumlulukGunu({ days: 200 })).toBe(90);
    expect(cizgiKesik({ days: 91 })).toBe(false);
    expect(cizgiKesik({ days: 92 })).toBe(true);
  });
  it("forecast yalnız 30/60/90", () => {
    expect([1, 30, 31, 60, 61, 90, 300].map((d) => tahminGunu({ days: d }))).toEqual([30, 30, 60, 60, 90, 90, 90]);
  });
});

describe("karşılama", () => {
  it("kmh ve short risk, metinli; diğerleri kırmızı değil", () => {
    expect(karsilama({ coverage: "kmh", shortAmount: 2_500, kmhInterest: 67 })).toEqual({ metin: `KMH limitin yeterse ~${tutar(67)} faiz`, risk: true });
    expect(karsilama({ coverage: "short", shortAmount: 3_000, kmhInterest: null })).toEqual({ metin: `${tutar(3_000)} eksik`, risk: true });
    expect(karsilama({ coverage: "covered_after_income", shortAmount: 0, kmhInterest: null })).toEqual({ metin: "Gelirle karşılanır", risk: false });
    expect(karsilama({ coverage: "unknown_account", shortAmount: 0, kmhInterest: null })).toEqual({ metin: "Hesabı bilinmiyor", risk: false });
    expect(karsilama({ coverage: "covered", shortAmount: 0, kmhInterest: null })).toEqual({ metin: null, risk: false });
    expect(karsilama({ coverage: "bilinmeyen" as "covered", shortAmount: 0, kmhInterest: null }).risk).toBe(false);
  });
});

describe("tarih yardımcıları", () => {
  it("gün farkı, gün ekleme, aralık", () => {
    expect(gunFarki("2026-12-29", "2027-01-15")).toBe(17);
    expect(gunEkle("2026-12-31", 1)).toBe("2027-01-01");
    expect(gunEkle("2027-03-01", -1)).toBe("2027-02-28");
    expect(gunAraligi("2027-01-12", "2027-01-14")).toBe("12–14 Ocak");
    expect(gunAraligi("2026-12-30", "2027-01-02")).toBe("30 Aralık – 2 Ocak");
  });
});

// ---------------------------------------------------------------- çizgi yerleşimi

const BUGUN = "2026-12-29";
const olay = (gun: number, ad = `Ödeme ${gun}`, o: Partial<CizgiOlayi> = {}): CizgiOlayi => ({
  anahtar: `${ad}:${gun}:${Math.random()}`,
  gun: gunEkle(BUGUN, gun),
  ad,
  tutar: tutar(100 * (gun + 1)),
  tur: "odeme",
  risk: false,
  durum: null,
  ...o,
});

function cakismaYok(y: ReturnType<typeof cizgiYerlesimi>, lw = 132) {
  for (const sira of ["ust", "alt"] as const) {
    const sollar = y.etiketler.filter((e) => e.sira === sira).map((e) => e.sol);
    if (sira === "alt") sollar.push(y.bugun.sol);
    sollar.sort((a, b) => a - b);
    for (let i = 1; i < sollar.length; i++) expect(sollar[i]! - sollar[i - 1]!, `${sira} sırası`).toBeGreaterThanOrEqual(lw - 0.001);
  }
  for (const e of y.etiketler) {
    expect(e.sol).toBeGreaterThanOrEqual(0);
    expect(e.sol + lw).toBeLessThanOrEqual(y.genislik + 0.001);
  }
}

describe("cizgiYerlesimi", () => {
  const web = (olaylar: CizgiOlayi[], genislik = 1180) => cizgiYerlesimi(olaylar, { basla: BUGUN, bit: gunEkle(BUGUN, 20), bugun: BUGUN, genislik });

  it("0 kalem: yalnız Bugün", () => {
    const y = web([]);
    expect(y.etiketler).toEqual([]);
    expect(y.isaretler).toEqual([]);
    expect(y.bugun).toEqual({ sol: 0, hiza: "sol" });
  });

  it("konum tarihe orantılı: aynı aralık aynı piksel farkı", () => {
    const y = web([olay(5), olay(10), olay(15)]);
    const x = y.isaretler.map((i) => i.x);
    expect(x[1]! - x[0]!).toBeCloseTo(x[2]! - x[1]!, 6);
    expect(x[0]).toBeCloseTo(12 + ((1180 - 24) * 5) / 20, 6);
  });

  it("aynı gün tek işaret, tek etiket; tutarlar toplanmaz", () => {
    const y = web([olay(7, "Kart"), olay(7, "İnternet"), olay(3, "Kira")]);
    expect(y.isaretler).toHaveLength(2);
    const yedi = y.etiketler.find((e) => e.olaylar.length === 2)!;
    expect(yedi.olaylar.map((o) => o.ad)).toEqual(["Kart", "İnternet"]);
    const ozet = etiketOzeti(yedi);
    expect(ozet).toMatchObject({ baslik: "2 ödeme", tutar: null });
  });

  it.each([1, 5, 12, 20])("%i ödeme: etiketler çakışmaz, her kalem bir etikette", (n) => {
    for (const genislik of [1180, 700, 330]) {
      const olaylar = Array.from({ length: n }, (_, i) => olay(i));
      const y = web(olaylar, genislik);
      cakismaYok(y);
      expect(y.etiketler.flatMap((e) => e.olaylar)).toHaveLength(n);
      expect(new Set(y.etiketler.flatMap((e) => e.olaylar.map((o) => o.anahtar))).size).toBe(n);
    }
  });

  it("yakın kalemler birleşince aralık ve risk sayısı", () => {
    const y = web([olay(1), olay(2, "B", { risk: true, durum: "eksik" }), olay(3)], 330);
    const birlesik = y.etiketler.find((e) => e.olaylar.length > 1)!;
    const o = etiketOzeti(birlesik);
    expect(o.baslik).toMatch(/^\d ödeme$/);
    expect(o.gun).toMatch(/–/);
    expect(o.risk).toBe(true);
    expect(o.durum).toBe("1 tanesi karşılanmıyor");
  });

  it("mobil: gün başına sabit genişlik, geçmiş solda, bugün ortada, çakışma yok", () => {
    const olaylar = [
      ...Array.from({ length: 6 }, (_, i) => olay(-i * 3 - 1, `Geçmiş ${i}`, { tur: "gecmis" })),
      ...Array.from({ length: 12 }, (_, i) => olay(i, `Ödeme ${i}`)),
      olay(20, "Maaş", { tur: "gelir" }),
    ];
    const y = cizgiYerlesimi(olaylar, { basla: gunEkle(BUGUN, -20), bit: gunEkle(BUGUN, 20), bugun: BUGUN, gunPx: 40 });
    expect(y.genislik).toBe(40 * 40 + 24);
    expect(y.bugunX).toBe(12 + 20 * 40);
    expect(y.bugun.hiza).toBe("orta");
    cakismaYok(y);
    expect(y.etiketler.flatMap((e) => e.olaylar)).toHaveLength(olaylar.length);
    expect(y.isaretler.filter((i) => i.tur === "gecmis").every((i) => i.x < y.bugunX)).toBe(true);
  });
});
