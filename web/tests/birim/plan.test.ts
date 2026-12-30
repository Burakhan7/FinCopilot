import { describe, expect, it } from "vitest";
import {
  aktarimSatirlari,
  cevapHali,
  cubuklar,
  donemAyristir,
  donemMetni,
  egilimMi,
  eksenEtiketleri,
  enDusuk,
  gecmisTutari,
  gorunumRiskleri,
  gunOlaylari,
  hesapAyristir,
  kirmiziAciklamasi,
  kmhHali,
  olcek,
  planAdresi,
  toplamArtidaHesapEksi,
  type Tahmin,
} from "@/lib/plan";

const A = "0b9f6c1e-2d3a-4c5b-8e7f-1a2b3c4d5e6f";
const B = "1c8e5d2f-3e4b-4d6c-9f80-2b3c4d5e6f70";
const gun = (i: number) => `2027-01-${String(i + 1).padStart(2, "0")}`;
/** Zeynep gibi: toplam artıda, B 3. günden sonra eksi. */
const days = [
  { a: 10_000, b: 500 },
  { a: 9_800, b: 500 },
  { a: 9_600, b: -2_000 },
  { a: 9_400, b: -2_100 },
].map((x, i) => ({
  date: gun(i),
  total: x.a + x.b,
  unattributed: 0,
  accounts: [
    { accountId: A, balance: x.a },
    { accountId: B, balance: x.b },
  ],
}));
const t = {
  days,
  accounts: [{ accountId: A }, { accountId: B }],
  lowest: 7_300,
  lowestDate: gun(3),
  firstNegative: null,
  risks: [{ accountId: B, text: "B eksiye düşüyor" }],
  knownRisks: [{ accountId: B }],
  events: [
    { date: gun(2), accountId: B, amount: -2_500, label: "Kart" },
    { date: gun(2), accountId: null, amount: -100, label: "Spor" },
  ],
} as unknown as Tahmin;

describe("plan: dönem ve hesap adreste", () => {
  it("dönem yalnız 30/60/90; varsayılan adrese yazılmaz", () => {
    expect([donemAyristir("60"), donemAyristir("90"), donemAyristir("45"), donemAyristir(null)]).toEqual([60, 90, 30, 30]);
    expect(planAdresi(30, null)).toBe("/plan");
    expect(planAdresi(60, A)).toBe(`/plan?gun=60&hesap=${A}`);
  });

  it("hesap yalnız tahmindeki hesaplardan; uyarıdan gelen bilinmeyen kimlik toplama düşer", () => {
    expect(hesapAyristir(B, t)).toBe(B);
    expect(hesapAyristir("00000000-0000-4000-8000-000000000009", t)).toBeNull();
    expect(hesapAyristir("../x", t)).toBeNull();
  });
});

describe("plan: grafik", () => {
  it("kırmızı çubuk yalnız görünümün bakiyesi eksiyken; toplamda eksi hesap ayrı işaret", () => {
    // Toplam artıda, B eksi: çubuk kırmızı değil, işaret var.
    expect(cubuklar(t, null).map((c) => [c.risk, c.hesapEksi])).toEqual([
      [false, false],
      [false, false],
      [false, true],
      [false, true],
    ]);
    const eksiToplam = { days: t.days.map((d, i) => (i === 3 ? { ...d, total: -1 } : d)) };
    expect(cubuklar(eksiToplam, null).map((c) => c.risk)).toEqual([false, false, false, true]);
    expect(kirmiziAciklamasi(cubuklar(eksiToplam, null), null)).toBe(
      "Kırmızı çubuk: toplamın eksiye düştüğü günler. Alttaki kırmızı işaret: bir hesabının eksiye düştüğü günler.",
    );
    expect(cubuklar(t, A).map((c) => c.risk)).toEqual([false, false, false, false]);
    expect(cubuklar(t, B).map((c) => [c.bakiye, c.risk])).toEqual([
      [500, false],
      [500, false],
      [-2_000, true],
      [-2_100, true],
    ]);
    expect(kirmiziAciklamasi(cubuklar(t, A), A)).toBeNull();
    expect(kirmiziAciklamasi(cubuklar(t, null), null)).toBe("Alttaki kırmızı işaret: bir hesabının eksiye düştüğü günler.");
    expect(cubuklar(t, B).map((c) => c.hesapEksi)).toEqual([false, false, false, false]);
  });

  it("en düşük gün: toplamda backend'in değeri, hesapta günler içinden", () => {
    expect(enDusuk(t, null)).toEqual({ gun: gun(3), bakiye: 7_300, sira: 3 });
    expect(enDusuk(t, B)).toEqual({ gun: gun(3), bakiye: -2_100, sira: 3 });
    expect(enDusuk(t, A)).toEqual({ gun: gun(3), bakiye: 9_400, sira: 3 });
  });

  it("ölçek: eksi varsa sıfır çizgisi aşağı iner, eksi çubuk sıfırın altında", () => {
    const o = olcek(cubuklar(t, B));
    expect(o.sifir).toBeCloseTo(500 / 2_600);
    const eksi = o.kenar(-2_100);
    expect(eksi.ust).toBeCloseTo(o.sifir);
    expect(eksi.alt).toBeCloseTo(1);
    const arti = olcek(cubuklar(t, A));
    expect(arti.sifir).toBe(1);
    expect(arti.kenar(10_000).ust).toBeCloseTo(0);
  });

  it("tarih yazıları çubuğun gerçek gününde: 30 günde 5, 60'ta 10, 90'da 15 günde bir", () => {
    const g = (n: number) => Array.from({ length: n + 1 }, (_, i) => new Date(Date.UTC(2027, 0, 1 + i)).toISOString().slice(0, 10));
    const otuz = eksenEtiketleri(g(30));
    expect(otuz.map((e) => e.sira)).toEqual([0, 5, 10, 15, 20, 25, 30]);
    expect(otuz[1]).toEqual({ sira: 5, gun: "2027-01-06", metin: "6 Oca" });
    expect(eksenEtiketleri(g(60)).map((e) => e.sira)).toEqual([0, 10, 20, 30, 40, 50, 60]);
    expect(eksenEtiketleri(g(90)).map((e) => e.sira)).toEqual([0, 15, 30, 45, 60, 75, 90]);
  });

  it("günün olayları: hesap seçiliyse yalnız o hesabınki", () => {
    expect(gunOlaylari(t, gun(2), null).map((e) => e.label)).toEqual(["Kart", "Spor"]);
    expect(gunOlaylari(t, gun(2), B).map((e) => e.label)).toEqual(["Kart"]);
  });

  it("riskler: görünüme göre; bilinen olaydan değilse eğilim; toplam artıdayken eksiye düşen hesap", () => {
    expect(gorunumRiskleri(t, A)).toEqual([]);
    expect(egilimMi(t, { accountId: B })).toBe(false);
    expect(egilimMi({ knownRisks: [] }, { accountId: B })).toBe(true);
    expect(toplamArtidaHesapEksi(t, null)).toHaveLength(1);
    expect(toplamArtidaHesapEksi({ ...t, firstNegative: gun(3) }, null)).toHaveLength(0);
  });
});

describe("plan: aktarım, simülasyon, KMH", () => {
  it("aktarım tablosunda önce hedef", () => {
    expect(aktarimSatirlari({ balances: [{ role: "source" }, { role: "target" }] as never }).map((b) => b.role)).toEqual(["target", "source"]);
  });

  it("cevap backend'in verdict'inden", () => {
    expect(["cannot", "strained", "already_negative", "can"].map((v) => cevapHali({ verdict: v as never }))).toEqual([
      "kaldiramazsin",
      "zorlanirsin",
      "zaten",
      "kaldirirsin",
    ]);
  });

  it("KMH: hiç kullanılmamış / geçmişte / şimdi; geçmişte bankanın tahakkuku kazanır, yoksa tahmini", () => {
    expect(kmhHali({ inKmh: [], pastUse: [] })).toBe("hic");
    expect(kmhHali({ inKmh: [], pastUse: [{}] as never })).toBe("gecmis");
    expect(kmhHali({ inKmh: [{}] as never, pastUse: [] })).toBe("simdi");
    const e = { total: 22.4 } as never;
    expect(gecmisTutari({ estimate: e, actual: 22.76, actualInterest: null, actualTaxes: null })).toEqual({ tutar: 22.76, kaynak: "banka" });
    expect(gecmisTutari({ estimate: e, actual: null, actualInterest: null, actualTaxes: null })).toEqual({ tutar: 22.4, kaynak: "tahmini" });
    expect(donemMetni("2026-12-01", "2026-12-29")).toBe("1–29 Aralık 2026");
    expect(donemMetni("2026-11-01", "2026-12-29")).toBe("1 Kasım – 29 Aralık 2026");
    expect(donemMetni("2025-12-30", "2026-12-29")).toBe("30 Aralık 2025 – 29 Aralık 2026");
  });
});
