import { describe, expect, it } from "vitest";
import { sayi, sayiya, tarih, tutar, yuzde } from "@/lib/bicim";

const NB = "\u00a0";
describe("tutar", () => {
  it.each([
    [1250, `1.250,00${NB}₺`],
    [-2480, `\u22122.480,00${NB}₺`],
    [0, `0,00${NB}₺`],
    [1234567.891, `1.234.567,89${NB}₺`],
    ["99.5", `99,50${NB}₺`],
    [-0.004, `0,00${NB}₺`],
  ])("%s → %s", (g, b) => expect(tutar(g)).toBe(b));

  it("kuruşsuz, işaretli, geçersiz", () => {
    expect(tutar(225.4, { kurussuz: true })).toBe(`225${NB}₺`);
    expect(tutar(52000, { isaret: true })).toBe(`+52.000,00${NB}₺`);
    expect(tutar(null)).toBe("—");
    expect(tutar("abc")).toBe("—");
    expect(sayiya("")).toBeNull();
  });
});

describe("sayi", () => {
  it("binlik nokta, tam sayı, eksi U+2212, geçersiz", () => {
    expect(sayi(2070)).toBe("2.070");
    expect(sayi("1284")).toBe("1.284");
    expect(sayi(12.6)).toBe("13");
    expect(sayi(-1500)).toBe("\u22121.500");
    expect(sayi(null)).toBe("—");
  });
});

describe("yüzde", () => {
  it("kesir → tr-TR", () => {
    expect(yuzde(0.0425, 2)).toBe("%4,25");
    expect(yuzde(0.9)).toBe("%90");
    expect(yuzde(-0.1)).toBe("\u2212%10");
    expect(yuzde(undefined)).toBe("—");
  });
});

describe("tarih", () => {
  it("DateOnly gün kaymadan", () => {
    expect(tarih("2026-12-27")).toBe("27.12.2026");
    expect(tarih("2027-01-01", "gunAy")).toBe("1 Ocak");
    expect(tarih("2026-12-27", "uzun")).toBe("27 Aralık 2026 Pazar");
  });
  it("zaman damgası İstanbul saatiyle", () => {
    // 21:30 UTC = 00:30 İstanbul (ertesi gün)
    expect(tarih("2026-12-31T21:30:00Z")).toBe("01.01.2027");
    expect(tarih("2026-12-31T21:30:00Z", "saat")).toBe("00:30");
    expect(tarih("2026-12-27T07:42:00+00:00", "tarihSaat")).toBe("27 Aralık 10:42");
  });
  it("geçersiz", () => {
    expect(tarih(null)).toBe("—");
    expect(tarih("bozuk")).toBe("—");
  });
});
