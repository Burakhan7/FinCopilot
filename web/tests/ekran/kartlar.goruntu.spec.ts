import { type Page, test } from "@playwright/test";
import type { SahteBugun } from "../destek/sahte-arka-uc";
import { GORUNTU, KOKEN } from "./destek";
import { K1, K2, dongu, gun, kartId, kartlarAc, oneriYaniti, plan, secim, tutarKutusu } from "./kartlar.destek";

/**
 * W5 ekran görüntüleri (tests/ekran/cikti): kartlar (öneri yanıtıyla) ve ekstre; 1440 ve 390 px, açık/koyu.
 * Test turundan ayrı: `npm run ekran:goruntu` (yalnız @goruntu).
 */
function veri(b: SahteBugun) {
  b.kartDongu = [
    dongu({ daysUntilDue: 2, dueDate: gun(2), upcomingDueDate: gun(2), remainingDebt: 6240, remainingMinPayment: 0 }),
    dongu({ cardId: K2, bankName: "Ege Bank", cardName: "Gold Kart", sonNo: "1093", creditLimit: 25000, availableLimit: 21885.4, remainingDebt: 3115, periodDebt: 3115, minPayment: 623, remainingMinPayment: 623, daysUntilDue: 14, dueDate: gun(14), upcomingDueDate: gun(14), openPeriodKnown: 812.5, limitSource: "calculated" }),
    dongu({ cardId: kartId(3), bankName: "Anadolu Bank", cardName: "World", sonNo: "5555", remainingDebt: 0, remainingMinPayment: 0, upcomingDueDate: gun(34), daysUntilDue: 34, availableLimit: 18000, creditLimit: 18000, openPeriodKnown: 0 }),
  ];
  b.odemePlani.set(K1, plan({
    remainingDebt: 6240, remainingMinPayment: 0, dueDate: gun(2),
    steps: [
      { accountId: "a1", accountName: "Vadesiz", bankName: "Ege Bank", amount: 6240, transfer: true, text: "Ege Bank Vadesiz hesabından 6.240,00 TL'yi FAST ile Marmara Bank hesabına aktar (ya da başka banka kartı ödemesiyle öde)." },
    ],
    explanation: "6.240,00 TL borç 1 hesaptan son ödeme günü kadar ödenebilir; güvenli tampon (1.000,00 TL) korunur.",
  }));
  b.taksitTakvimi = {
    from: b.bugun, to: gun(90), total: 2070, unexplainedCount: 0, notes: [],
    months: [{ year: 2027, month: 2, total: 2070, cards: [{ cardId: K1, cardName: "Bonus Kart", bankName: "Marmara Bank", period: 0, statementDate: gun(21), dueDate: gun(37), total: 2070, source: "bank", derivedTotal: 2070, unexplained: null, unexplainedNote: null,
      lines: [
        { purchaseId: "p1", merchant: "Teknosa", no: 3, count: 6, amount: 1250, remaining: 3, remainingAmount: 3750, lastDueDate: gun(130) },
        { purchaseId: "p2", merchant: "IKEA", no: 9, count: 12, amount: 820, remaining: 3, remainingAmount: 2460, lastDueDate: gun(130) },
      ] }] }],
  };
  b.oneri = (g) => oneriYaniti(g, {
    alternatives: [secim({ cardId: K2, cardName: "Gold Kart", bankName: "Ege Bank", sonNo: "1093", interestFreeDays: 16, reason: "16 gün faizsiz, harcamadan sonra kalan limit 15.885,40 TL (hesaplandı)." })],
    excluded: [{ cardId: kartId(3), bankName: "Anadolu Bank", cardName: "World", sonNo: "5555", reason: "Harcamadan sonra kullanım %90'ı aşıyor." }],
  });
}

const EKRANLAR: { ad: string; adres: string; ac: (page: Page) => Promise<void> }[] = [
  {
    ad: "liste", adres: "/kartlar",
    ac: async (page) => {
      await tutarKutusu(page).fill("6.000");
      await page.locator("[data-onerilen]").waitFor();
    },
  },
  { ad: "ekstre", adres: `/kartlar/${K1}`, ac: async (page) => void (await page.locator("[data-taksitler] li").first().waitFor()) },
];

for (const e of EKRANLAR) {
  for (const tema of ["acik", "koyu"] as const) {
    for (const gen of [1440, 390]) {
      test(`@goruntu kartlar ${e.ad} ${tema} ${gen}px`, async ({ page, context }) => {
        await context.addCookies([{ name: "fc_tema", value: tema, url: KOKEN }]);
        await page.setViewportSize({ width: gen, height: gen === 390 ? 844 : 900 });
        await kartlarAc(page, { adres: e.adres, veri });
        await e.ac(page);
        await page.evaluate(() => document.fonts.ready);
        await page.waitForTimeout(300);
        await page.screenshot({ ...GORUNTU, path: `tests/ekran/cikti/kartlar-${e.ad}-${tema}-${gen}.png`, fullPage: true });
      });
    }
  }
}
