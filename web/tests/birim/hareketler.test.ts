import { describe, expect, it } from "vitest";
import {
  type Hareket,
  type KategoriDugumu,
  altlariyla,
  aralikMetni,
  aramaMetni,
  aySecenekleri,
  donemAraligi,
  donemBasligi,
  filtreOku,
  filtreYaz,
  filtredenCikti,
  gunBasligi,
  gunlereBol,
  hareketYonu,
  kaynakAdi,
  karsilastirmaCumlesi,
  kategoriAra,
  kategorileriDuzle,
  listeSorgusu,
  yoneUygunlar,
} from "@/lib/hareketler";
import { BELIRLENMEDI, BELIRSIZ, GENEL, kategoriNedeni } from "@/lib/kategoriNedeni";

const NB = "\u00a0";
const GUID = "6f1c2a8e-3b4d-4e5f-8a9b-0c1d2e3f4a5b";
const p = (s: string) => new URLSearchParams(s);

const hareket = (o: Partial<Hareket> = {}): Hareket => ({
  kind: "card", id: GUID, accountId: null, cardId: GUID, bankCode: "9001", occurredAt: "2026-12-29T09:00:00Z", amount: 100,
  currency: "TRY", direction: "B", description: "MIGROS", merchantName: "Migros", title: "Migros",
  category: { id: 1, slug: "market", name: "Market", icon: null, parentId: null }, categorySource: "fusion",
  categoryConfidence: 0.9, categoryReason: "liste: MIGROS", categoryEvidence: ["merchant_list"], lowConfidence: false, mcc: "5411",
  isTransfer: false, spendingAmount: 100, spendingAt: "2026-12-29T09:00:00Z", isProvisional: false, installment: null, isRefund: false,
  refundOf: null, recurringItemId: null, ...o,
});

describe("filtre ↔ adres", () => {
  it("bütün filtreler gidip gelir, sıra sabit", () => {
    const f = { bas: "2026-12-01", bit: "2026-12-29", kategori: 12, tahmini: true, kart: GUID };
    expect(filtreYaz(f)).toBe(`?bas=2026-12-01&bit=2026-12-29&kategori=12&tahmini=1&kart=${GUID}`);
    expect(filtreOku(p(filtreYaz(f)))).toEqual(f);
    expect(filtreYaz({})).toBe("");
  });

  it("geçersiz değerler yok sayılır", () => {
    expect(filtreOku(p("bas=2026-02-30&bit=x&kategori=abc&hesap=1&kart=../x&tahmini=evet"))).toEqual({});
    expect(filtreOku(p("bas=2026-12-10&bit=2026-12-01"))).toEqual({});
    expect(filtreOku(p("kategori=0"))).toEqual({});
  });

  it("kategori ile Kategorisiz, hesap ile kart birlikte olmaz", () => {
    expect(filtreOku(p(`kategori=3&kategorisiz=1&hesap=${GUID}&kart=${GUID}`))).toEqual({ kategori: 3, hesap: GUID });
    expect(filtreYaz({ kategori: 3, kategorisiz: true })).toBe("?kategori=3");
  });

  it("liste sorgusu: her filtre ve birleşimleri", () => {
    expect(listeSorgusu({}, "")).toEqual({});
    expect(listeSorgusu({ kategorisiz: true, tahmini: true, hesap: GUID }, "")).toEqual({
      uncategorized: true, lowConfidence: true, accountId: GUID,
    });
    expect(listeSorgusu({ bas: "2026-12-01", bit: "2026-12-29", kategori: 12, kart: GUID }, "  migros ")).toEqual({
      from: "2026-12-01", to: "2026-12-29", category: 12, cardId: GUID, q: "migros",
    });
  });

  it("arama 2–100 karakter, kırpılmış", () => {
    expect(aramaMetni(" a ")).toBeUndefined();
    expect(aramaMetni("ab")).toBe("ab");
    expect(aramaMetni("x".repeat(100))).toHaveLength(100);
    expect(aramaMetni("x".repeat(101))).toBeUndefined();
  });
});

describe("gün grupları (İstanbul)", () => {
  it("gece yarısı sınırı TR saatiyle: 20:59Z dün, 21:00Z bugün", () => {
    const bugun = "2026-12-29";
    const o = gunlereBol(
      [
        hareket({ id: "a", occurredAt: "2026-12-28T21:00:00Z" }),
        hareket({ id: "b", occurredAt: "2026-12-28T20:59:59Z" }),
        hareket({ id: "c", occurredAt: "2026-12-27T20:59:59Z" }),
        hareket({ id: "d", occurredAt: "2025-12-31T12:00:00Z" }),
      ],
      bugun,
    );
    expect(o.filter((x) => x.tur === "gun").map((x) => (x.tur === "gun" ? x.baslik : ""))).toEqual([
      "Bugün", "Dün", "27 Aralık", "31 Aralık 2025",
    ]);
    expect(o.map((x) => x.anahtar)).toEqual([
      "g:2026-12-29", "card:a", "g:2026-12-28", "card:b", "g:2026-12-27", "card:c", "g:2025-12-31", "card:d",
    ]);
  });

  it("ay başında dün önceki ay", () => {
    expect(gunBasligi("2026-11-30", "2026-12-01")).toBe("Dün");
    expect(gunBasligi("2026-11-29", "2026-12-01")).toBe("29 Kasım");
  });
});

describe("dönemler ve karşılaştırma", () => {
  const bugun = "2026-12-29";
  it("bu ay, geçen ay, 3 ay, yıl", () => {
    expect(donemAraligi("bu-ay", bugun)).toEqual({ bas: "2026-12-01", bit: "2026-12-29" });
    expect(donemAraligi("gecen-ay", bugun)).toEqual({ bas: "2026-11-01", bit: "2026-11-30" });
    expect(donemAraligi("3-ay", bugun)).toEqual({ bas: "2026-10-01", bit: "2026-12-29" });
    expect(donemAraligi("yil", bugun)).toEqual({ bas: "2026-01-01", bit: "2026-12-29" });
    expect(donemAraligi("gecen-ay", "2027-01-05")).toEqual({ bas: "2026-12-01", bit: "2026-12-31" });
    expect(donemAraligi("yil", "2027-03-31")).toEqual({ bas: "2026-04-01", bit: "2027-03-31" });
    expect(donemBasligi("bu-ay", bugun)).toBe("Aralık harcaman");
    expect(donemBasligi("gecen-ay", "2027-01-05")).toBe("Aralık harcaman");
  });

  it("aralık metni dönem adından değil, tarihlerden", () => {
    expect(aralikMetni("2026-10-01", "2026-10-30")).toBe("1–30 Ekim");
    expect(aralikMetni("2026-10-01", "2026-10-31")).toBe("Ekim 2026");
    expect(aralikMetni("2026-07-03", "2026-09-30")).toBe("3 Temmuz – 30 Eylül");
    expect(aralikMetni("2025-12-30", "2026-01-02")).toBe("30 Aralık 2025 – 2 Ocak 2026");
    expect(aralikMetni("2026-12-05", "2026-12-05")).toBe("5 Aralık");
  });

  it("geçen ay (1–30 Kasım) 1–30 Ekim ile karşılaştırılır: 'ekim' demez", () => {
    const c = karsilastirmaCumlesi({ changePercent: -8.5, previous: { from: "2026-10-01", to: "2026-10-30", total: 12_400 } }, "gecen-ay");
    expect(c).toBe(`1–30 Ekim döneminde 12.400,00${NB}₺ harcamıştın; bu dönem %8,5 daha az.`);
    expect(karsilastirmaCumlesi({ changePercent: 12, previous: { from: "2026-07-03", to: "2026-09-30", total: 5 } }, "3-ay")).toBe(
      `3 Temmuz – 30 Eylül döneminde 5,00${NB}₺ harcamıştın; bu dönem %12 daha fazla.`,
    );
    expect(karsilastirmaCumlesi({ changePercent: 0, previous: { from: "2026-11-01", to: "2026-11-29", total: 5 } }, "bu-ay")).toContain("aynı");
  });

  it("changePercent null ya da Yıl → cümle yok", () => {
    expect(karsilastirmaCumlesi({ changePercent: null, previous: { from: "2026-11-01", to: "2026-11-29", total: 0 } }, "bu-ay")).toBeNull();
    expect(karsilastirmaCumlesi({ changePercent: 5, previous: { from: "2025-01-01", to: "2025-12-29", total: 1 } }, "yil")).toBeNull();
  });

  it("liste ay çipi: bu ay, geçmiş aylar, başka aralık ayrı seçenek", () => {
    const { secenekler, secili } = aySecenekleri(bugun, {});
    expect(secili).toBe("");
    expect(secenekler.map((s) => s.etiket).slice(0, 4)).toEqual(["Tüm aylar", "Aralık", "Kasım", "Ekim"]);
    expect(secenekler.at(-1)!.etiket).toBe("Aralık 2025");
    expect(aySecenekleri(bugun, { bas: "2026-12-01", bit: "2026-12-31" }).secili).toBe("2026-12-01_2026-12-29");
    expect(aySecenekleri(bugun, { bas: "2026-11-01", bit: "2026-11-30" }).secili).toBe("2026-11-01_2026-11-30");
    const diger = aySecenekleri(bugun, { bas: "2026-10-01", bit: "2026-12-29" });
    expect(diger.secili).toBe("2026-10-01_2026-12-29");
    expect(diger.secenekler.at(-1)!.etiket).toBe("1 Ekim – 29 Aralık");
  });
});

const AGAC: KategoriDugumu[] = [
  { id: 1, slug: "market", name: "Market", icon: null, isIncome: false, isTransfer: false, children: [] },
  {
    id: 12, slug: "fatura", name: "Fatura", icon: null, isIncome: false, isTransfer: false,
    children: [{ id: 22, slug: "elektrik", name: "Elektrik", icon: null, isIncome: false, isTransfer: false, children: [] }],
  },
  { id: 18, slug: "kredi-karti-odemesi", name: "Kredi Kartı Ödemesi", icon: null, isIncome: false, isTransfer: true, children: [] },
  { id: 20, slug: "transfer-giden", name: "Giden Transfer", icon: null, isIncome: false, isTransfer: true, children: [] },
  { id: 26, slug: "maas", name: "Maaş", icon: null, isIncome: true, isTransfer: false, children: [] },
  { id: 29, slug: "transfer-gelen", name: "Gelen Transfer", icon: null, isIncome: true, isTransfer: true, children: [] },
  { id: 30, slug: "iade", name: "İade", icon: null, isIncome: true, isTransfer: false, children: [] },
  { id: 32, slug: "kendi-hesaplari-arasi", name: "Hesaplarım Arası", icon: null, isIncome: false, isTransfer: true, children: [] },
];

describe("kategori yön kuralı", () => {
  const duz = kategorileriDuzle(AGAC);
  const sluglar = (y: Parameters<typeof yoneUygunlar>[1]) => yoneUygunlar(duz, y).map((k) => k.slug);

  it("düz liste altları üstün ardından, üst adıyla", () => {
    expect(duz.map((k) => k.slug).slice(0, 3)).toEqual(["market", "fatura", "elektrik"]);
    expect(duz[2]!.ust).toBe("Fatura");
  });

  it("gider: gider + transfer (gelen transfer yok)", () => {
    expect(sluglar("gider")).toEqual(["market", "fatura", "elektrik", "kredi-karti-odemesi", "transfer-giden", "kendi-hesaplari-arasi"]);
  });
  it("gelir: gelir + transfer (giden transfer yok)", () => {
    expect(sluglar("gelir")).toEqual(["kredi-karti-odemesi", "maas", "transfer-gelen", "iade", "kendi-hesaplari-arasi"]);
  });
  it("iade: gider + transfer + İade (maaş yok)", () => {
    expect(sluglar("iade")).toEqual(["market", "fatura", "elektrik", "kredi-karti-odemesi", "transfer-gelen", "iade", "kendi-hesaplari-arasi"]);
  });
  it("satırın yönü", () => {
    expect(hareketYonu({ direction: "B", isRefund: false })).toBe("gider");
    expect(hareketYonu({ direction: "A", isRefund: false })).toBe("gelir");
    expect(hareketYonu({ direction: "A", isRefund: true })).toBe("iade");
  });
  it("arama üst adında da (Türkçe harf)", () => {
    expect(kategoriAra(duz, "FATURA").map((k) => k.slug)).toEqual(["fatura", "elektrik"]);
    expect(kategoriAra(duz, "iade").map((k) => k.slug)).toEqual(["iade"]);
    expect(kategoriAra(duz, "İADE").map((k) => k.slug)).toEqual(["iade"]);
  });
  it("üst kategori filtresi altlarını da kapsar; düzeltilen satır filtreden çıkar", () => {
    const kapsam = altlariyla(AGAC, 12);
    expect([...kapsam]).toEqual([12, 22]);
    const elektrik = { id: 22, slug: "elektrik", name: "Elektrik", icon: null, parentId: 12 };
    expect(filtredenCikti({ category: elektrik, lowConfidence: false }, { kategori: 12 }, kapsam)).toBe(false);
    expect(filtredenCikti({ category: hareket().category, lowConfidence: false }, { kategori: 12 }, kapsam)).toBe(true);
    expect(filtredenCikti({ category: elektrik, lowConfidence: false }, { kategorisiz: true }, null)).toBe(true);
    expect(filtredenCikti({ category: null, lowConfidence: false }, { kategorisiz: true }, null)).toBe(false);
    expect(filtredenCikti({ category: elektrik, lowConfidence: false }, { tahmini: true }, null)).toBe(true);
    expect(filtredenCikti({ category: elektrik, lowConfidence: false }, { hesap: GUID }, null)).toBe(false);
  });
});

describe("neden bu kategori", () => {
  const n = (o: Partial<Hareket>) => kategoriNedeni(hareket(o));
  it("birleştirilmiş kararın kanıtları", () => {
    expect(n({ categoryEvidence: ["merchant_list", "mcc"] })).toBe("İşyeri listesi ve kart kodu");
    expect(n({ categoryEvidence: ["merchant_list"] })).toBe("İşyeri listesinden");
    expect(n({ categoryEvidence: ["mcc", "model"] })).toBe("Kart kodundan");
    expect(n({ categoryEvidence: ["name_spread"] })).toBe("Aynı işyerindeki diğer hareketlerden");
    expect(n({ categoryEvidence: ["purpose_keyword"] })).toBe("Açıklamadaki sözcükten");
    expect(n({ categoryEvidence: ["model"] })).toBe("Tahmin");
  });
  it("kaynaklar", () => {
    expect(n({ categorySource: "user", categoryEvidence: null })).toBe("Senin seçimin");
    expect(n({ categorySource: "match", categoryEvidence: null })).toBe("Bağlı olduğu işlemden");
    expect(n({ categorySource: "islAmc", categoryEvidence: null })).toBe("Bankanın işlem amacı kodundan");
  });
  it("bilinmeyen kaynak ve kanıt bozmaz", () => {
    expect(n({ categorySource: "yeni-kaynak" as never, categoryEvidence: null })).toBe(GENEL);
    expect(n({ categorySource: "toString" as never, categoryEvidence: null })).toBe(GENEL);
    expect(n({ categoryEvidence: ["yeni_kanit" as never] })).toBe(GENEL);
    expect(n({ categoryEvidence: null })).toBe(GENEL);
  });
  it("kategorisiz: belirsiz ya da baraj altı → emin olamadık; hiç denenmemiş → belirlenmedi", () => {
    expect(n({ category: null, categorySource: "fusion", categoryReason: "baraj altı (0,41)" })).toBe(BELIRSIZ);
    expect(n({ category: null, categorySource: null, categoryReason: "belirsiz: market/yeme-icme" })).toBe(BELIRSIZ);
    expect(n({ category: null, categorySource: null, categoryReason: null, categoryEvidence: null })).toBe(BELIRLENMEDI);
  });
});

describe("hesap ve kart adı", () => {
  const v = {
    hesaplar: [{ id: "a1", bankName: "Ege Bank", name: "Vadesiz", hspNoMasked: "TR** 12" }],
    kartlar: [{ id: "k1", bankName: "Marmara Bank", name: "Bonus", sonNo: "4821" }],
    bankalar: [{ hhsKod: "9001", name: "Anadolu Bank" }],
  };
  it("hesap, kart; yoksa yalnız banka", () => {
    expect(kaynakAdi({ kind: "account", accountId: "a1", cardId: null, bankCode: "9002" }, v)).toBe("Ege Bank, Vadesiz");
    expect(kaynakAdi({ kind: "card", accountId: null, cardId: "k1", bankCode: "9003" }, v)).toBe(`Marmara Bank, Bonus${NB}••${NB}4821`);
    expect(kaynakAdi({ kind: "account", accountId: "yok", cardId: null, bankCode: "9001" }, v)).toBe("Anadolu Bank");
    expect(kaynakAdi({ kind: "card", accountId: null, cardId: "yok", bankCode: "9009" }, {})).toBe("Banka");
  });
});
