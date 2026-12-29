import { describe, expect, it } from "vitest";
import {
  type KartDongusu,
  type OdemePlani,
  doluluk,
  kartlariAyir,
  kismenOdendi,
  kirmiziMi,
  planHali,
  siradakiTaksitler,
  tarihSiniri,
  tutarAyristir,
  yaklasiklar,
  yuzHali,
  yuzRengi,
} from "@/lib/kartlar";

const BUGUN = "2026-12-29";
const d = (o: Partial<KartDongusu> = {}): KartDongusu => ({
  cardId: "k1", bankName: "Marmara Bank", cardName: "Bonus Kart", sonNo: "4821", isVirtual: false, hasStatement: true,
  statementDate: "2026-12-20", dueDate: "2027-01-04", periodDebt: 8240, minPayment: 1648, minPaymentSource: "statement",
  creditLimit: 40000, usedLimit: 12400, availableLimit: 27600, limitSource: "bank", nextStatementDate: "2027-01-20",
  nextDueDate: "2027-02-04", upcomingDueDate: "2027-01-04", daysUntilDue: 6, overdue: false, interestIfMinPaid: null,
  parametersApproximate: false, nextDatesSource: "bank", remainingDebt: 8240, remainingDebtSource: "bank", remainingMinPayment: 1648,
  remainingMinPaymentSource: "bank", openPeriodKnown: 4160, explanation: "", ...o,
});

describe("tutar ayrıştırma (Türkçe)", () => {
  it.each([
    ["6000", 6000],
    ["6.000", 6000],
    ["6.000,50", 6000.5],
    ["6000,5", 6000.5],
    ["1.234.567,89", 1234567.89],
    [" 6.000 ₺ ", 6000],
    ["6\u00a0000", 6000],
    ["0,01", 0.01],
    ["100.000.000", 100_000_000],
  ])("%s → %d", (girdi, deger) => {
    expect(tutarAyristir(girdi)).toEqual({ tur: "tamam", deger });
  });

  it("boş", () => {
    expect(tutarAyristir("")).toEqual({ tur: "bos" });
    expect(tutarAyristir("  ₺ ")).toEqual({ tur: "bos" });
  });

  it("noktalı kuruş belirsiz: sessizce 600050 yapılmaz, virgül istenir", () => {
    for (const g of ["6000.50", "6000.5", "6.5"]) expect(tutarAyristir(g)).toEqual({ tur: "hata", metin: "Kuruş için virgül kullan: 6.000,50 gibi." });
  });

  it.each(["6,000.50", "6.00", "60.00.000", "6,005", "abc", "6.000,", "1e5", "6 000,5,0"])("geçersiz biçim: %s", (g) => {
    const r = tutarAyristir(g);
    expect(r.tur).toBe("hata");
  });

  it("eksi, sıfır, çok büyük", () => {
    expect(tutarAyristir("-100")).toEqual({ tur: "hata", metin: "Tutar sıfırdan büyük olmalı." });
    expect(tutarAyristir("−100")).toEqual({ tur: "hata", metin: "Tutar sıfırdan büyük olmalı." });
    expect(tutarAyristir("0")).toEqual({ tur: "hata", metin: "Tutar sıfırdan büyük olmalı." });
    expect(tutarAyristir("0,00")).toEqual({ tur: "hata", metin: "Tutar sıfırdan büyük olmalı." });
    expect(tutarAyristir("100.000.000,01")).toEqual({ tur: "hata", metin: "Tutar en çok 100.000.000 ₺ olabilir." });
    expect(tutarAyristir("999999999999")).toEqual({ tur: "hata", metin: "Tutar en çok 100.000.000 ₺ olabilir." });
  });

  it("tarih sınırı bugün ile 365 gün sonrası (artık yıl dahil)", () => {
    expect(tarihSiniri(BUGUN)).toEqual({ en: BUGUN, enCok: "2027-12-29" });
    expect(tarihSiniri("2027-03-01").enCok).toBe("2028-02-29");
  });
});

describe("kart yüzü hâli", () => {
  it("borç var, son ödeme uzak: nötr; ≤ 3 gün: kırmızı", () => {
    expect(yuzHali(d(), BUGUN)).toEqual({ tur: "uzak", dueDate: "2027-01-04", gun: 6 });
    const h = yuzHali(d({ daysUntilDue: 3 }), BUGUN);
    expect(h).toEqual({ tur: "yakin", dueDate: "2027-01-04", gun: 3 });
    expect(kirmiziMi(h)).toBe(true);
    expect(kirmiziMi(yuzHali(d({ daysUntilDue: 4 }), BUGUN))).toBe(false);
  });

  it("gecikme yalnız overdue (kalan asgari ödenmemiş): kırmızı", () => {
    const h = yuzHali(d({ dueDate: "2026-12-27", overdue: true, upcomingDueDate: "2027-02-04", daysUntilDue: 37 }), BUGUN);
    expect(h).toEqual({ tur: "gecikme", dueDate: "2026-12-27" });
    expect(kirmiziMi(h)).toBe(true);
  });

  it("son ödeme geçti, asgari ödendi, borç kaldı: nötr, kalan borca faiz işliyor", () => {
    const h = yuzHali(d({ dueDate: "2026-12-27", overdue: false, remainingMinPayment: 0, upcomingDueDate: "2027-02-04", daysUntilDue: 37 }), BUGUN);
    expect(h).toEqual({ tur: "faizIsliyor", dueDate: "2026-12-27" });
    expect(kirmiziMi(h)).toBe(false);
  });

  it("borç ödendi: sakin, sıradaki son ödeme; fazla ödeme (eksi ekstre)", () => {
    expect(yuzHali(d({ remainingDebt: 0, upcomingDueDate: "2027-02-04", daysUntilDue: 37 }), BUGUN)).toEqual({ tur: "odendi", sonraki: "2027-02-04", fazla: false });
    expect(yuzHali(d({ remainingDebt: 0, periodDebt: -500 }), BUGUN)).toMatchObject({ tur: "odendi", fazla: true });
    expect(kirmiziMi(yuzHali(d({ remainingDebt: 0, daysUntilDue: 1 }), BUGUN))).toBe(false);
  });

  it("ekstresiz kart", () => {
    expect(yuzHali(d({ hasStatement: false, statementDate: null, dueDate: null, nextStatementDate: "2027-01-15" }), BUGUN)).toEqual({ tur: "ekstreYok", ilkKesim: "2027-01-15" });
  });

  it("kısmen ödenmiş: ikisi de yazılır", () => {
    expect(kismenOdendi(d({ remainingDebt: 5000 }))).toBe(true);
    expect(kismenOdendi(d())).toBe(false);
    expect(kismenOdendi(d({ remainingDebt: 0 }))).toBe(false);
  });

  it("doluluk yalnız görsel (0–1), limit bilinmiyorsa yok; aşımda 1", () => {
    expect(doluluk(d())).toBeCloseTo(0.31);
    expect(doluluk(d({ creditLimit: null }))).toBeNull();
    expect(doluluk(d({ availableLimit: null }))).toBeNull();
    expect(doluluk(d({ availableLimit: -100 }))).toBe(1);
  });

  it("renkler sırayla, sanallar ayrı", () => {
    expect([0, 1, 2, 3].map(yuzRengi)).toEqual(["mavi", "lacivert", "mavi", "lacivert"]);
    const { asil, sanal } = kartlariAyir([d(), d({ cardId: "s", isVirtual: true }), d({ cardId: "k2" })]);
    expect(asil.map((x) => x.cardId)).toEqual(["k1", "k2"]);
    expect(sanal.map((x) => x.cardId)).toEqual(["s"]);
  });

  it("yaklaşık değerler kaynaktan", () => {
    expect(yaklasiklar(d())).toEqual([]);
    expect(
      yaklasiklar(d({ limitSource: "calculated", minPaymentSource: "calculated", remainingDebtSource: "calculated", nextDatesSource: "calculated", parametersApproximate: true })).map((x) => x.alan),
    ).toEqual(["limit", "asgari", "kalan", "tarih", "faiz"]);
  });
});

describe("ödeme planı hâli", () => {
  const adim = (transfer: boolean) => ({ accountId: "a", accountName: "Vadesiz", bankName: "Ege Bank", amount: 1, transfer, text: "…" });
  const p = (o: Partial<OdemePlani>) => ({ status: "full" as const, statementDate: "2026-12-20", steps: [adim(false)], ...o });

  it("altı hâl: başlık ve renk", () => {
    expect(planHali(p({ status: "paid", steps: [] }))).toEqual({ tur: "paid", baslik: "Bu ekstrenin borcu yok", renk: "notr" });
    expect(planHali(p({}))).toEqual({ tur: "full", baslik: "Tamamını ödeyebilirsin", renk: "mavi" });
    expect(planHali(p({ status: "full_after_income" }))).toEqual({ tur: "full_after_income", baslik: "Gelir gelince tamamını ödeyebilirsin", renk: "mavi" });
    expect(planHali(p({ status: "partial" }))).toMatchObject({ baslik: "Tamamı yetmiyor", renk: "kirmizi" });
    expect(planHali(p({ status: "shortfall" }))).toMatchObject({ baslik: "Asgari ödeme karşılanamıyor", renk: "kirmizi" });
    expect(planHali(p({ status: "paid", statementDate: null }))).toEqual({ tur: "ekstreYok", baslik: "Henüz ekstre yok", renk: "notr" });
  });

  it("tam ödeme başka bankadan aktarım istiyorsa başlık söyler", () => {
    expect(planHali(p({ steps: [adim(true)] })).baslik).toBe("Aktarımla tamamını ödeyebilirsin");
    expect(planHali(p({ steps: [adim(false), adim(true)] })).baslik).toBe("Aktarımla tamamını ödeyebilirsin");
    expect(planHali(p({ status: "full_after_income", steps: [adim(true)] })).baslik).toBe("Gelir gelince aktarımla tamamını ödeyebilirsin");
  });

  it("sıradaki ekstrenin taksitleri: kartın 0. dönemi", () => {
    const donem = (cardId: string, period: number) => ({
      cardId, cardName: "", bankName: "", period, statementDate: "2027-01-20", dueDate: "2027-02-04", total: 1, source: "bank",
      derivedTotal: 1, unexplained: null, unexplainedNote: null, lines: [],
    });
    const t = { from: BUGUN, to: "2027-03-31", total: 0, unexplainedCount: 0, notes: [], months: [{ year: 2027, month: 2, total: 0, cards: [donem("k2", 0), donem("k1", 1), donem("k1", 0)] }] };
    expect(siradakiTaksitler(t, "k1")).toMatchObject({ cardId: "k1", period: 0 });
    expect(siradakiTaksitler(t, "yok")).toBeNull();
  });
});
