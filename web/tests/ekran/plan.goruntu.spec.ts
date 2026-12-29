import { type Page, test } from "@playwright/test";
import type { SahteBugun } from "../destek/sahte-arka-uc";
import { GORUNTU, KOKEN } from "./destek";
import { kmhHesabi, kmhSimdi, planAc } from "./plan.destek";

/**
 * W6 ekran görüntüleri (tests/ekran/cikti): Plan (hesap eksi, aktarım, 18.000 ₺ / 6 taksit denemesi) ve KMH ayrıntısı
 * (şu an KMH'de); 1440 ve 390 px, açık/koyu. Test turundan ayrı: `npm run ekran:goruntu` (yalnız @goruntu).
 */
function kmh(b: SahteBugun) {
  b.kmh = {
    ...b.kmh,
    inKmh: [kmhSimdi()],
    pastUse: [kmhHesabi({ accountId: "ac000000-0000-4000-8000-000000000003", bankName: "Anadolu Bank", accountName: "Maaş Hesabı" })],
    paidTotal: 291.95,
  };
}

const EKRANLAR: { ad: string; adres: string; ac: (page: Page) => Promise<void> }[] = [
  {
    ad: "plan",
    adres: "/plan",
    ac: async (page) => {
      const sim = page.locator("[data-simulasyon]");
      await sim.getByLabel("Tutar").fill("18.000");
      await sim.getByLabel("Nasıl?").selectOption("installment");
      await sim.getByRole("button", { name: "Dene" }).click();
      await page.locator("[data-cevap]").waitFor();
    },
  },
  { ad: "kmh", adres: "/plan/kmh", ac: async (page) => void (await page.locator("[data-kmh-hal]").waitFor()) },
];

for (const e of EKRANLAR) {
  for (const tema of ["acik", "koyu"] as const) {
    for (const gen of [1440, 390]) {
      test(`@goruntu plan ${e.ad} ${tema} ${gen}px`, async ({ page, context }) => {
        await context.addCookies([{ name: "fc_tema", value: tema, url: KOKEN }]);
        await page.setViewportSize({ width: gen, height: gen === 390 ? 844 : 900 });
        await planAc(page, { adres: e.adres, veri: kmh, bekle: false });
        await e.ac(page);
        await page.evaluate(() => document.fonts.ready);
        await page.waitForTimeout(300);
        await page.screenshot({ ...GORUNTU, path: `tests/ekran/cikti/plan-${e.ad}-${tema}-${gen}.png`, fullPage: true });
      });
    }
  }
}
