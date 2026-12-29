import { type Page, expect, test } from "@playwright/test";
import { aralikMetni, ayAdi, donemAraligi } from "../../src/lib/hareketler";
import { type SahteArkaUc, oncekiDonem } from "../destek/sahte-arka-uc";
import { listeAc, satir } from "./hareketler.destek";

/** Dağılım (W4): dönemler, karşılaştırma cümlesi (önceki aralığın tarihleri), çizgiler, eksi grup, bağlantılar, sağ panel. */

const NB = "\u00a0";
const grup = (key: string, name: string, amount: number, o: Record<string, unknown> = {}) => ({
  key, name, icon: null, amount, percent: 0, count: 1, pendingAmount: 0, refundAmount: 0, lowConfidenceShare: 0, children: [], ...o,
});

function breakdownIstekleri(a: SahteArkaUc) {
  return a.istekler
    .filter((i) => i.yol.startsWith("/spending/breakdown?"))
    .map((i) => Object.fromEntries(new URL(i.yol, "http://x").searchParams));
}

async function dagilimAc(page: Page, a: (b: SahteArkaUc["bugun"]) => void, adres = "/hareketler/dagilim") {
  const arka = await listeAc(page, [satir()], { adres, veri: (b) => a(b) });
  return arka;
}

test("dönemler: aralıklar, karşılaştırma cümlesi önceki aralığın tarihlerinden, Yıl'da cümle ve ikinci çağrı yok", async ({ page }) => {
  let bugun = "";
  const a = await dagilimAc(page, (b) => {
    bugun = b.bugun;
    for (const d of ["bu-ay", "gecen-ay", "3-ay", "yil"] as const) {
      const { bas, bit } = donemAraligi(d, b.bugun);
      b.dagilim.set(`category|${bas}|${bit}`, {
        total: 11_346, changePercent: -8.5, previous: { ...oncekiDonem(bas, bit), total: 12_400 }, groups: [grup("market", "Market", 11_346)],
      });
    }
  });
  await expect(page.getByRole("heading", { name: `${ayAdi(bugun)} harcaman` })).toBeVisible();
  const cumle = (d: Parameters<typeof donemAraligi>[0]) => {
    const { bas, bit } = donemAraligi(d, bugun);
    const p = oncekiDonem(bas, bit);
    return `${aralikMetni(p.from, p.to)} döneminde 12.400,00${NB}₺ harcamıştın; bu dönem %8,5 daha az.`;
  };
  await expect(page.getByText(cumle("bu-ay"))).toBeVisible();

  // Geçen ay: tam ay ile önceki ayın aynı günleri (ör. 1–30 Kasım ↔ 1–30 Ekim): cümle ay adıyla değil aralıkla.
  await page.getByRole("button", { name: "Geçen ay" }).click();
  await expect(page).toHaveURL(/donem=gecen-ay/);
  const g = donemAraligi("gecen-ay", bugun);
  await expect(page.getByText(cumle("gecen-ay"))).toBeVisible();
  expect(breakdownIstekleri(a)).toContainEqual({ groupBy: "category", from: g.bas, to: g.bit });
  const gp = oncekiDonem(g.bas, g.bit);
  // Önceki dönemin çizgisi için ikinci çağrı aynı gruplamayla previous.from/to'dan.
  await expect.poll(() => breakdownIstekleri(a)).toContainEqual({ groupBy: "category", from: gp.from, to: gp.to });

  await page.getByRole("button", { name: "3 ay" }).click();
  const u = donemAraligi("3-ay", bugun);
  await expect(page.getByText(cumle("3-ay"))).toBeVisible();
  expect(breakdownIstekleri(a)).toContainEqual({ groupBy: "category", from: u.bas, to: u.bit });
  const up = oncekiDonem(u.bas, u.bit);
  await expect.poll(() => breakdownIstekleri(a)).toContainEqual({ groupBy: "category", from: up.from, to: up.to });

  const once = breakdownIstekleri(a).length;
  await page.getByRole("button", { name: "Yıl" }).click();
  await expect(page.getByRole("heading", { name: "Son 12 ayın harcaması" })).toBeVisible();
  await expect(page.getByText("harcamıştın")).toHaveCount(0);
  const y = donemAraligi("yil", bugun);
  await expect.poll(() => breakdownIstekleri(a).length).toBe(once + 1);
  expect(breakdownIstekleri(a).at(-1)).toEqual({ groupBy: "category", from: y.bas, to: y.bit });
  await expect(page.getByText(/İnce çizgi/)).toHaveCount(0);
});

test("changePercent null: cümle yok, önceki toplam yazılmaz", async ({ page }) => {
  await dagilimAc(page, (b) => {
    const { bas, bit } = donemAraligi("bu-ay", b.bugun);
    b.dagilim.set(`category|${bas}|${bit}`, { total: 500, changePercent: null, groups: [grup("market", "Market", 500)] });
  });
  await expect(page.getByText(`500,00${NB}₺`).first()).toBeVisible();
  await expect(page.getByText("harcamıştın")).toHaveCount(0);
});

test("çubuklar: önceki çizgi, yalnız bu dönem / yalnız önceki, eksi grup, Kategorisiz, bağlantılar, alt kategoriler, ekler", async ({ page }) => {
  let aralik = { bas: "", bit: "" };
  await dagilimAc(page, (b) => {
    aralik = donemAraligi("bu-ay", b.bugun);
    const p = oncekiDonem(aralik.bas, aralik.bit);
    b.dagilim.set(`category|${aralik.bas}|${aralik.bit}`, {
      total: 7_000, pendingTotal: 300, refundTotal: 399.99, changePercent: 5,
      previous: { ...p, total: 6_666 },
      otherCurrencies: [{ currency: "USD", total: 120, count: 3 }],
      groups: [
        grup("market", "Market", 4_000, { pendingAmount: 300 }),
        grup("fatura", "Fatura", 2_000, { children: [grup("elektrik", "Elektrik", 1_200), grup("su", "Su", 800)] }),
        grup("elektronik", "Elektronik", 400),
        grup("giyim", "Giyim", -150, { refundAmount: 399.99 }),
        grup("uncategorized", "Kategorisiz", 750),
      ],
    });
    b.dagilim.set(`category|${p.from}|${p.to}`, {
      total: 6_666,
      groups: [grup("market", "Market", 5_000), grup("fatura", "Fatura", 1_000), grup("egitim", "Eğitim", 3_200), grup("giyim", "Giyim", 0)],
    });
  });
  const cubuk = (ad: string) => page.getByRole("listitem").filter({ has: page.getByText(ad, { exact: true }) }).first();
  await expect(cubuk("Market")).toContainText(`4.000,00${NB}₺`);
  // Çizgi: Market'in önceki tutarı ölçeğin en büyüğü (5.000) → %99,5; Fatura 1.000 → %20.
  await expect(page.getByText(/İnce çizgi:/)).toBeVisible();
  const cizgi = (ad: string) => cubuk(ad).locator(":scope > div > span[aria-hidden]").first();
  await expect(cizgi("Market")).toHaveAttribute("style", /left: 99\.5%/);
  await expect(cizgi("Fatura")).toHaveAttribute("style", /left: 20%/);
  await expect(cubuk("Market")).toContainText(`Önceki dönem: 5.000,00${NB}₺`);
  // Yalnız bu dönemde: çizgi yok, ekran okuyucuya "önceki dönemde yok".
  await expect(cizgi("Elektronik")).toHaveCount(0);
  await expect(cubuk("Elektronik")).toContainText("Önceki dönemde yok.");
  // Yalnız önceki dönemde: en sonda çubuksuz "bu dönem yok" ve önceki tutar; 0,00 ₺ yazılmaz (Giyim önceki 0).
  const yok = page.getByRole("list", { name: "Bu dönem harcama olmayanlar" });
  await expect(yok.getByRole("listitem")).toHaveCount(1);
  await expect(yok).toContainText("Eğitim");
  await expect(yok).toContainText("bu dönem yok");
  await expect(yok).toContainText(`Önceki dönem: 3.200,00${NB}₺`);
  await expect(page.getByText(`0,00${NB}₺`, { exact: true })).toHaveCount(0);
  // Eksi grup: boş çubuk, işaretli tutar, not.
  await expect(cubuk("Giyim")).toContainText(`−150,00${NB}₺`);
  await expect(cubuk("Giyim")).toContainText("İadeler harcamayı aştı");
  await expect(cubuk("Giyim").locator("i").first()).toHaveAttribute("style", /width: 0%/);
  // Kategorisiz son (önceki-yok listesinden önce), gri, listeye aynı aralıkla gider.
  const sira = await page.getByRole("list").filter({ has: page.getByText("Market", { exact: true }) }).first().locator(":scope > li").allTextContents();
  expect(sira.at(-1)).toContain("Kategorisiz");
  // Bekleyen, iade, diğer para birimi ayrı.
  await expect(page.getByText(`Bunun 300,00${NB}₺ kadarı henüz kesinleşmedi (bekleyen).`)).toBeVisible();
  await expect(page.getByText(`399,99${NB}₺ iade harcamadan düşüldü.`)).toBeVisible();
  await expect(page.getByText(/Ayrıca 120,00\u00a0USD \(3 hareket\)/)).toBeVisible();
  // Alt kategoriler açılır.
  const alt = cubuk("Fatura").getByRole("button", { name: "Alt kategoriler (2)" });
  await expect(alt).toHaveAttribute("aria-expanded", "false");
  await expect(page.getByRole("link", { name: "Elektrik" })).toBeHidden();
  await alt.click();
  await expect(alt).toHaveAttribute("aria-expanded", "true");
  await expect(page.getByRole("link", { name: "Elektrik" })).toHaveAttribute("href", `/hareketler?bas=${aralik.bas}&bit=${aralik.bit}&kategori=22`);
  // Kategori → liste (slug → kimlik, aynı aralık); Kategorisiz → kategorisiz filtresi.
  await expect(page.getByRole("link", { name: "Fatura" })).toHaveAttribute("href", `/hareketler?bas=${aralik.bas}&bit=${aralik.bit}&kategori=12`);
  await page.getByRole("link", { name: "Kategorisiz" }).click();
  await expect(page).toHaveURL(`/hareketler?bas=${aralik.bas}&bit=${aralik.bit}&kategorisiz=1`);
  await expect(page.getByRole("button", { name: "Kategorisiz" })).toHaveAttribute("aria-pressed", "true");
});

test("işyeri ve banka gruplaması tıklanmaz; gruplama adreste", async ({ page }) => {
  const a = await dagilimAc(page, (b) => {
    const { bas, bit } = donemAraligi("bu-ay", b.bugun);
    b.dagilim.set(`merchant|${bas}|${bit}`, { total: 900, groups: [grup("m:1", "Migros", 600), grup("n:BAKKAL", "Bakkal", 300)] });
    b.dagilim.set(`bank|${bas}|${bit}`, { total: 900, groups: [grup("9003", "Marmara Bank", 900)] });
  });
  await page.getByRole("button", { name: "İşyeri" }).click();
  await expect(page).toHaveURL(/grup=merchant/);
  await expect(page.getByText("Migros", { exact: true })).toBeVisible();
  await expect(page.getByRole("link", { name: "Migros" })).toHaveCount(0);
  expect(breakdownIstekleri(a).at(-1)?.groupBy).toBe("merchant");
  await page.getByRole("button", { name: "Banka" }).click();
  await expect(page.getByText("Marmara Bank", { exact: true })).toBeVisible();
  await expect(page.getByRole("link", { name: "Marmara Bank" })).toHaveCount(0);
});

test("sağ panel (1440): bu ayın dağılımı, soldaki filtreyi izlemez; dar ekranda yok, Liste/Dağılım var", async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  let bugun = "";
  const a = await listeAc(page, [satir({ title: "Migros" })], {
    veri: (b) => {
      bugun = b.bugun;
      const { bas, bit } = donemAraligi("bu-ay", b.bugun);
      b.dagilim.set(`category|${bas}|${bit}`, {
        total: 9_000,
        changePercent: 10,
        previous: { ...oncekiDonem(bas, bit), total: 8_181.82 },
        groups: ["a", "b", "c", "d", "e", "f"].map((k, i) => grup(k, `Grup ${k}`, 1_500 - i * 100)),
      });
    },
  });
  const panel = page.getByRole("complementary", { name: "Bu ayın harcama özeti" });
  await expect(panel.getByRole("heading", { name: `${ayAdi(bugun)} harcaman` })).toBeVisible();
  await expect(panel).toContainText(`9.000,00${NB}₺`);
  await expect(panel.getByRole("listitem")).toHaveCount(5);
  await expect(panel.getByRole("link", { name: "Tüm dağılım" })).toHaveAttribute("href", "/hareketler/dagilim");
  const once = breakdownIstekleri(a).length;
  await page.getByRole("combobox", { name: "Ay" }).selectOption({ index: 3 });
  await page.getByRole("button", { name: "Kategorisiz" }).click();
  await page.waitForTimeout(500);
  expect(breakdownIstekleri(a).length).toBe(once);
  await expect(panel.getByRole("heading", { name: `${ayAdi(bugun)} harcaman` })).toBeVisible();
  await expect(page.getByRole("navigation", { name: "Hareketler bölümleri" })).toBeHidden();

  await page.setViewportSize({ width: 390, height: 844 });
  await expect(panel).toBeHidden();
  await expect(page.getByRole("navigation", { name: "Hareketler bölümleri" })).toBeVisible();
  await page.getByRole("link", { name: "Dağılım" }).click();
  await expect(page).toHaveURL(/\/hareketler\/dagilim$/);
});

test("dağılım 360 px'te taşmaz; hata bölüme özel", async ({ page }) => {
  await page.setViewportSize({ width: 360, height: 780 });
  const a = await dagilimAc(page, (b) => {
    const { bas, bit } = donemAraligi("bu-ay", b.bugun);
    b.dagilim.set(`category|${bas}|${bit}`, {
      total: 1_234_567.89, groups: [grup("market", "Çok uzun bir kategori adı ve devamı gelen açıklama", 1_234_567.89)],
    });
  });
  await expect(page.getByText(/Çok uzun bir kategori/)).toBeVisible();
  expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBe(0);
  a.zorla.set("/spending/breakdown", { durum: 500, title: "Sunucu hatası" });
  await page.reload();
  await expect(page.getByText("Dağılım alınamadı.")).toBeVisible();
});
