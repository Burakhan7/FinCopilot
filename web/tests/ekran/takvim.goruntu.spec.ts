import { test } from "@playwright/test";
import { GORUNTU, KOKEN } from "./destek";
import { K, takvimAc } from "./takvim.destek";

/**
 * W7 ekran görüntüleri (tests/ekran/cikti): Takvim (ödemeler, taksitler, düzenli ödemeler) ve kalem penceresi; 1440 ve 390 px,
 * açık/koyu. Test turundan ayrı: `npm run ekran:goruntu` (yalnız @goruntu).
 */
const EKRANLAR = [
  { ad: "takvim", adres: "/takvim" },
  { ad: "kalem", adres: `/takvim?kalem=${K.netflix}` },
];

for (const e of EKRANLAR) {
  for (const tema of ["acik", "koyu"] as const) {
    for (const gen of [1440, 390]) {
      test(`@goruntu takvim ${e.ad} ${tema} ${gen}px`, async ({ page, context }) => {
        await context.addCookies([{ name: "fc_tema", value: tema, url: KOKEN }]);
        await page.setViewportSize({ width: gen, height: gen === 390 ? 844 : 900 });
        await takvimAc(page, { adres: e.adres });
        await page.locator("[data-olay]").first().waitFor();
        await page.evaluate(() => document.fonts.ready);
        await page.waitForTimeout(300);
        await page.screenshot({ ...GORUNTU, path: `tests/ekran/cikti/takvim-${e.ad}-${tema}-${gen}.png`, fullPage: true });
      });
    }
  }
}
