import { test } from "@playwright/test";
import { GORUNTU, KOKEN } from "./destek";
import { hesapAc } from "./hesap.destek";

/**
 * W8 ekran görüntüleri (tests/ekran/cikti): Hesap (bankalar, kurallar, hesap) ve bankanın izni (5 gün kala); 1440 ve 390 px,
 * açık/koyu. Test turundan ayrı: `npm run ekran:goruntu` (yalnız @goruntu).
 */
const EKRANLAR = [
  { ad: "hesap", adres: "/hesap" },
  { ad: "banka", adres: "/hesap?banka=9003" },
];

for (const e of EKRANLAR) {
  for (const tema of ["acik", "koyu"] as const) {
    for (const gen of [1440, 390]) {
      test(`@goruntu hesap ${e.ad} ${tema} ${gen}px`, async ({ page, context }) => {
        await context.addCookies([{ name: "fc_tema", value: tema, url: KOKEN }]);
        await page.setViewportSize({ width: gen, height: gen === 390 ? 844 : 900 });
        await hesapAc(page, { adres: e.adres });
        await page.locator("[data-kural]").first().waitFor();
        if (e.ad === "banka") await page.locator("dialog[open] [data-kapsam]").waitFor();
        await page.evaluate(() => document.fonts.ready);
        await page.waitForTimeout(300);
        await page.screenshot({ ...GORUNTU, path: `tests/ekran/cikti/hesap-${e.ad}-${tema}-${gen}.png`, fullPage: true });
      });
    }
  }
}
