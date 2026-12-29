import { type Page, test } from "@playwright/test";
import { donemAraligi } from "../../src/lib/hareketler";
import { type SahteBugun, oncekiDonem } from "../destek/sahte-arka-uc";
import { GORUNTU, KOKEN } from "./destek";
import { HESAP, KAT, gunOnce, listeAc, satir, satirId } from "./hareketler.destek";

/**
 * W4 ekran görüntüleri (tests/ekran/cikti): liste, ayrıntı, kategori, dağılım; 1440 ve 390 px, açık/koyu.
 * Test turundan ayrı: `npm run ekran:goruntu` (yalnız @goruntu).
 */
const SATIRLAR = () => [
  satir({ title: "Migros", amount: 96.5, spendingAmount: 96.5 }),
  satir({ title: "Köşebaşı Kahve", merchantName: "Köşebaşı Kahve", amount: 61.5, category: { id: 2, slug: "yeme-icme", name: "Yeme-İçme", icon: null, parentId: null }, categorySource: "user", categoryEvidence: null, kind: "account", cardId: null, accountId: HESAP, bankCode: "9002" }),
  satir({ title: "Opet", merchantName: "Opet", amount: 1_000, isProvisional: true, category: { id: 3, slug: "akaryakit", name: "Akaryakıt", icon: null, parentId: null }, categoryEvidence: ["merchant_list"], occurredAt: gunOnce(1) }),
  satir({ title: "Can Aydın", merchantName: null, amount: 1_500, kind: "account", cardId: null, accountId: HESAP, bankCode: "9002", isTransfer: true, spendingAmount: null, category: KAT.transferGiden, categorySource: "rule", categoryEvidence: null, occurredAt: gunOnce(1) }),
  satir({ title: "Elif Eczanesi", merchantName: "Elif Eczanesi", amount: 286.4, lowConfidence: true, category: { id: 7, slug: "saglik-kozmetik", name: "Sağlık ve Kozmetik", icon: null, parentId: null }, categoryEvidence: ["model"], occurredAt: gunOnce(4) }),
  satir({ title: "IYZICO*Butik Ela", merchantName: "IYZICO*Butik Ela", amount: 640, category: null, categorySource: null, categoryEvidence: null, categoryReason: "baraj altı", occurredAt: gunOnce(4) }),
  satir({ id: satirId(1), title: "Teknosa", merchantName: "Teknosa", amount: 1_250, spendingAmount: 1_250, description: "TEKNOSA ATASEHIR TAKSIT 3/6", installment: { no: 3, count: 6, total: 7_500, label: "3/6" }, category: KAT.elektronik, categorySource: "match", categoryEvidence: null, occurredAt: gunOnce(7) }),
  satir({ title: "LC Waikiki", merchantName: "LC Waikiki", amount: 399.99, direction: "A", isRefund: true, spendingAmount: -399.99, category: KAT.giyim, categorySource: "match", categoryEvidence: null, occurredAt: gunOnce(7) }),
  satir({ title: "Maaş", merchantName: null, amount: 52_000, direction: "A", kind: "account", cardId: null, accountId: HESAP, bankCode: "9002", spendingAmount: null, category: KAT.maas, categorySource: "islAmc", categoryEvidence: null, occurredAt: gunOnce(9) }),
];

const g = (key: string, name: string, amount: number, o: Record<string, unknown> = {}) => ({
  key, name, icon: null, amount, percent: 0, count: 3, pendingAmount: 0, refundAmount: 0, lowConfidenceShare: 0, children: [], ...o,
});

function dagilim(b: SahteBugun) {
  const { bas, bit } = donemAraligi("bu-ay", b.bugun);
  const p = oncekiDonem(bas, bit);
  b.dagilim.set(`category|${bas}|${bit}`, {
    total: 17_330, pendingTotal: 1_000, refundTotal: 399.99, changePercent: -6.7, previous: { ...p, total: 18_570 },
    groups: [
      g("market", "Market", 4_820), g("egitim", "Eğitim", 3_200),
      g("fatura", "Fatura", 2_640, { children: [g("elektrik", "Elektrik", 1_214.01), g("telefon-internet", "Telefon ve İnternet", 1_425.99)] }),
      g("akaryakit", "Akaryakıt", 2_310, { pendingAmount: 1_000 }), g("yeme-icme", "Yeme-İçme", 1_940), g("elektronik", "Elektronik", 1_250),
      g("giyim", "Giyim", -120, { refundAmount: 399.99 }), g("abonelik", "Abonelik", 560), g("uncategorized", "Kategorisiz", 640),
    ],
  });
  b.dagilim.set(`category|${p.from}|${p.to}`, {
    total: 18_570,
    groups: [g("market", "Market", 5_200), g("egitim", "Eğitim", 3_200), g("fatura", "Fatura", 2_300), g("akaryakit", "Akaryakıt", 2_000),
      g("yeme-icme", "Yeme-İçme", 1_900), g("giyim", "Giyim", 790), g("abonelik", "Abonelik", 560), g("seyahat", "Seyahat", 2_620)],
  });
}

const EKRANLAR: { ad: string; ac: (page: Page) => Promise<void> }[] = [
  { ad: "liste", ac: async (page) => void (await page.getByRole("link", { name: "Migros" }).waitFor()) },
  {
    ad: "ayrinti",
    ac: async (page) => {
      await page.getByRole("link", { name: "Teknosa" }).click();
      await page.getByRole("dialog").getByText("Banka metni").waitFor();
    },
  },
  {
    ad: "kategori",
    ac: async (page) => {
      await page.getByRole("link", { name: "IYZICO*Butik Ela" }).click();
      await page.getByRole("dialog").getByRole("link", { name: /Değiştir/ }).click();
      await page.getByRole("dialog").getByRole("radio", { name: "Giyim" }).check();
      await page.getByRole("dialog").getByRole("searchbox").scrollIntoViewIfNeeded();
    },
  },
  {
    ad: "dagilim",
    ac: async (page) => {
      await page.goto("/hareketler/dagilim");
      await page.getByText(/İnce çizgi/).waitFor();
      await page.getByRole("button", { name: /Alt kategoriler/ }).click();
    },
  },
];

for (const e of EKRANLAR) {
  for (const tema of ["acik", "koyu"] as const) {
    for (const gen of [1440, 390]) {
      test(`@goruntu hareketler ${e.ad} ${tema} ${gen}px`, async ({ page, context }) => {
        await context.addCookies([{ name: "fc_tema", value: tema, url: KOKEN }]);
        await page.setViewportSize({ width: gen, height: gen === 390 ? 844 : 900 });
        await listeAc(page, SATIRLAR(), { veri: (b) => dagilim(b) });
        await page.getByRole("link", { name: "Migros" }).waitFor();
        await e.ac(page);
        await page.evaluate(() => document.fonts.ready);
        await page.waitForTimeout(300);
        await page.screenshot({ ...GORUNTU, path: `tests/ekran/cikti/hareketler-${e.ad}-${tema}-${gen}.png`, fullPage: e.ad === "liste" || e.ad === "dagilim" });
      });
    }
  }
}
