import { describe, expect, it } from "vitest";
import { tutar } from "@/lib/bicim";
import type { NakitOlayi, Yukumluluk } from "@/lib/bugun";
import {
  type DuzenliKalem,
  aciklanamayanlar,
  degiskenKalemler,
  formHatasi,
  gunlereBol,
  kalemAyristir,
  kalemEtiketleri,
  kalemGruplari,
  kendiNotu,
  siklikAdi,
  takvimAdresi,
  takvimOlaylari,
  taksitAlisverisleri,
  taksitCubuklari,
  turYonu,
  tutarNotu,
  ufukAyristir,
} from "@/lib/takvim";

const KART = "0b9f6c1e-2d3a-4c5b-8e7f-1a2b3c4d5e6f";
const HESAP = "1b9f6c1e-2d3a-4c5b-8e7f-1a2b3c4d5e6f";
const KALEM = "2b9f6c1e-2d3a-4c5b-8e7f-1a2b3c4d5e6f";

const yuk = (e: Partial<Yukumluluk>): Yukumluluk => ({
  date: "2027-01-05", kind: "expense", type: "rent", label: "Kira", known: 14_500, estimated: 0, accountId: HESAP, accountName: "Vadesiz",
  cardId: null, recurringItemId: null, coverage: "covered", balance: 10_000, shortAmount: 0, kmhInterest: null, note: null, ...e,
});
const kalem = (e: Partial<DuzenliKalem>): DuzenliKalem => ({
  id: KALEM, type: "subscription", name: "Netflix", direction: "B", expectedAmount: 229.99, forecastAmount: 229.99, amountVariable: false,
  previousAmount: null, amountChangedAt: null, priceIncrease: false, periodDays: 30, dayOfMonth: 5, nextExpectedDate: "2027-01-05",
  lastSeenAt: null, occurrences: 6, status: "suggested", activity: "active", autoDetected: true, inForecast: true, merchantId: null,
  amountUserSet: false, nameUserSet: false, typeUserSet: false, ...e,
});

describe("Takvim adresi", () => {
  it("dönem 30/60/90, kalem yalnız kimlik; varsayılanlar adrese yazılmaz", () => {
    expect(ufukAyristir("60")).toBe(60);
    expect(ufukAyristir("45")).toBe(30);
    expect(kalemAyristir("../x")).toBeNull();
    expect(takvimAdresi(30, null)).toBe("/takvim");
    expect(takvimAdresi(90, KALEM)).toBe(`/takvim?gun=90&kalem=${KALEM}`);
  });
});

describe("önümüzdeki ödemeler", () => {
  it("karşılanmayan Plan'a hesabıyla, kart ödemesi kartın sayfasına; gelir aralıkta ve aynı günde önce; gün grupları", () => {
    const olaylar: NakitOlayi[] = [
      { date: "2027-01-05", accountId: HESAP, amount: 42_000, kind: "income", label: "Maaş", estimated: 0 } as NakitOlayi,
      { date: "2027-03-01", accountId: HESAP, amount: 42_000, kind: "income", label: "Maaş", estimated: 0 } as NakitOlayi,
      { date: "2027-01-06", accountId: HESAP, amount: 900, kind: "expense", label: "Fatura", estimated: 0 } as NakitOlayi,
    ];
    const e = takvimOlaylari(
      {
        from: "2026-12-30", to: "2027-01-28",
        items: [
          yuk({ coverage: "short", shortAmount: 3_250 }),
          yuk({ date: "2027-01-10", kind: "card", label: "Bonus son ödeme", cardId: KART, accountId: null, coverage: "unknown_account" }),
          yuk({ date: "2027-01-02", label: "Aidat", type: "dues", known: 1_200 }),
        ],
      },
      olaylar,
    );
    expect(e.map((x) => [x.gun, x.ad, x.tur])).toEqual([
      ["2027-01-02", "Aidat", "odeme"],
      ["2027-01-05", "Maaş", "gelir"],
      ["2027-01-05", "Kira", "odeme"],
      ["2027-01-10", "Bonus son ödeme", "odeme"],
    ]);
    expect(e[2]).toMatchObject({ risk: true, durum: `${tutar(3_250)} eksik`, hedef: `/plan?hesap=${HESAP}` });
    expect(e[3]).toMatchObject({ risk: false, durum: "Hesabı bilinmiyor", hedef: `/kartlar/${KART}` });
    expect(e[0]!.hedef).toBeNull();
    expect(gunlereBol(e).map((g) => [g.gun, g.olaylar.length])).toEqual([["2027-01-02", 1], ["2027-01-05", 2], ["2027-01-10", 1]]);
  });

  it("tutarı değişken düzenli kalemin ödemesi 'yaklaşık' (D22: vergi/SGK)", () => {
    const vergi = yuk({ date: "2027-01-17", type: "tax", label: "GELIR IDARESI BASKANLIGI", known: 18_316.31, recurringItemId: KALEM });
    const degisken = degiskenKalemler([kalem({ amountVariable: true }), kalem({ id: "x", amountVariable: false })]);
    expect(takvimOlaylari({ from: "2026-12-30", to: "2027-01-28", items: [vergi] }, [], degisken)[0]!.tutar).toBe(`yaklaşık ${tutar(18_316.31)}`);
    expect(takvimOlaylari({ from: "2026-12-30", to: "2027-01-28", items: [vergi] }, [])[0]!.tutar).toBe(tutar(18_316.31));
  });
});

describe("taksit takvimi", () => {
  const satir = (purchaseId: string, merchant: string, no: number) => ({
    purchaseId, merchant, no, count: 6, amount: 1_250, remaining: 6 - no, remainingAmount: (6 - no) * 1_250, lastDueDate: "2027-05-10",
  });
  const donem = (lines: ReturnType<typeof satir>[], e: Record<string, unknown> = {}) => ({
    cardId: KART, cardName: "Bonus", bankName: "Anadolu", period: 1, statementDate: "2027-01-01", dueDate: "2027-01-10", total: 1_250,
    source: "bank", derivedTotal: 1_250, unexplained: null, unexplainedNote: null, lines, ...e,
  });
  const t = {
    months: [
      { year: 2027, month: 1, total: 2_500, cards: [donem([satir("p1", "Teknosa", 3)], { unexplained: 1_250, unexplainedNote: "İade edilmiş olabilir." })] },
      { year: 2027, month: 2, total: 1_250, cards: [donem([satir("p1", "Teknosa", 4), satir("p2", "Zara", 1)])] },
      { year: 2027, month: 3, total: 0, cards: [] },
    ],
  };

  it("çubuk oranı en büyük aya göre; alışveriş bir kez ilk ayıyla; açıklanamayan fark kart ve ayla", () => {
    expect(taksitCubuklari(t).map((c) => c.oran)).toEqual([1, 0.5, 0]);
    expect(taksitAlisverisleri(t).map((x) => [x.merchant, x.no, x.kart])).toEqual([["Teknosa", 3, "Anadolu Bonus"], ["Zara", 1, "Anadolu Bonus"]]);
    expect(aciklanamayanlar(t)).toEqual([{ anahtar: `2027-1-${KART}`, kart: "Anadolu Bonus", ay: "Ocak 2027", fark: 1_250, not: "İade edilmiş olabilir." }]);
    expect(taksitCubuklari({ months: [] })).toEqual([]);
  });
});

describe("düzenli ödemeler", () => {
  it("gelir, gider, kendi aktarımı ve reddedilenler ayrı", () => {
    const g = kalemGruplari([
      kalem({ id: "a", direction: "A", type: "salary" }),
      kalem({ id: "b" }),
      kalem({ id: "c", type: "own_transfer", inForecast: false }),
      kalem({ id: "d", status: "rejected", direction: "A" }),
    ]);
    expect([g.gelir, g.gider, g.kendi, g.reddedilen].map((x) => x.map((k) => k.id))).toEqual([["a"], ["b"], ["c"], ["d"]]);
    expect(kendiNotu({ inForecast: false })).toContain("Tahmine girmiyor");
    expect(kendiNotu({ inForecast: true })).toContain("gider sayılıyor");
  });

  it("otomatik bulunan soru sormaz, yalnız etiket; fiyat artışı kırmızı ve eski/yeni tutarla; değişkende tahmin tutarı", () => {
    expect(kalemEtiketleri(kalem({}))).toEqual([{ metin: "Otomatik bulundu", tur: "gri" }]);
    const artis = kalem({ priceIncrease: true, previousAmount: 199.99, expectedAmount: 229.99, status: "confirmed" });
    expect(kalemEtiketleri(artis).map((e) => [e.metin, e.tur])).toEqual([["Fiyat arttı", "kirmizi"], ["Otomatik bulundu", "gri"], ["Onaylı", "mavi"]]);
    expect(tutarNotu(artis)).toBe(`${tutar(199.99)} yerine ${tutar(229.99)}`);
    const degisken = kalem({ amountVariable: true, expectedAmount: 2_000, forecastAmount: 1_800, direction: "A", type: "transfer_in" });
    expect(kalemEtiketleri(degisken).map((e) => e.metin)).toContain("Tutarı değişken");
    expect(tutarNotu(degisken)).toBe(`Tahminde ${tutar(1_800)}`);
    expect(kalemEtiketleri(kalem({ status: "manual", autoDetected: false })).map((e) => e.metin)).toEqual(["Elle eklendi"]);
  });

  it("sıklık adları ve tipten yön (backend'in varsayılanı)", () => {
    expect([7, 30, 90, 365].map(siklikAdi)).toEqual(["Her hafta", "Her ay", "Üç ayda bir", "Her yıl"]);
    expect(turYonu("salary")).toBe("A");
    expect(turYonu("transfer_in")).toBe("A");
    expect(turYonu("rent")).toBe("B");
  });

  it("form denetimi backend kurallarıyla; tarih bugünden önce olamaz", () => {
    expect(formHatasi({ ad: "  ", tutar: 10 }, null)).toBe("Bir ad yaz.");
    expect(formHatasi({ ad: "x".repeat(129), tutar: 10 }, null)).toBe("Ad en çok 128 karakter olabilir.");
    expect(formHatasi({ ad: "Spor", tutar: null }, null)).toBe("Tutarı yaz.");
    expect(formHatasi({ ad: "Spor", tutar: 900, sonraki: "" }, "2026-12-30")).toBe("Sonraki tarihi seç.");
    expect(formHatasi({ ad: "Spor", tutar: 900, sonraki: "2026-12-29" }, "2026-12-30")).toBe("Sonraki tarih bugünden önce olamaz.");
    expect(formHatasi({ ad: "Spor", tutar: 900, sonraki: "2026-12-30" }, "2026-12-30")).toBeNull();
  });
});
