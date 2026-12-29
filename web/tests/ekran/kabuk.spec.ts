import { expect, test } from "@playwright/test";
import { GORUNTU, KOKEN, apiIleGiris, arkaUc } from "./destek";

/** 360–1440 px yatay taşma yok; Archivo yüklü ve genişlik ekseni çalışıyor; ekran görüntüleri (tests/ekran/cikti). */
const SAYFALAR = ["/", "/uyarilar", "/gunluk-limit", "/hareketler", "/kartlar", "/plan", "/takvim", "/hesap", "/stil"];
const GENISLIKLER = [360, 390, 768, 1440];

// Uygulama sayfaları oturum ister (W1): sahte backend'le giriş yapılmış bağlamda.
test.beforeEach(async ({ page }) => {
  (await arkaUc()).sifirla();
  await apiIleGiris(page.request);
});

for (const g of GENISLIKLER) {
  test(`${g} px: yatay taşma yok`, async ({ page }) => {
    await page.setViewportSize({ width: g, height: 900 });
    for (const yol of SAYFALAR) {
      await page.goto(yol);
      await page.evaluate(() => document.fonts.ready);
      const tasma = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);
      expect(tasma, `${yol} @${g}px`).toBeLessThanOrEqual(0);
    }
  });
}

test("Archivo yüklü, genişlik ekseni ve ₺ çalışıyor", async ({ page }) => {
  await page.goto("/stil");
  const sonuc = await page.evaluate(async () => {
    await document.fonts.ready;
    const aile = getComputedStyle(document.body).fontFamily;
    const yuklu = [...document.fonts].filter((f) => f.status === "loaded").map((f) => `${f.family} ${f.stretch}`);
    const olc = (stretch: string, metin: string, yedek = false) => {
      const s = document.createElement("span");
      s.textContent = metin;
      s.style.cssText = `font-size:40px;font-weight:800;font-stretch:${stretch};position:absolute;white-space:nowrap;${yedek ? "font-family:monospace" : ""}`;
      document.body.append(s);
      const w = s.getBoundingClientRect().width;
      s.remove();
      return w;
    };
    return {
      aile,
      yuklu,
      oran: olc("125%", "Bugün harcayabilirsin") / olc("100%", "Bugün harcayabilirsin"),
      tl: olc("100%", "₺₺₺₺"),
      tlYedek: olc("100%", "₺₺₺₺", true),
    };
  });
  expect(sonuc.yuklu.length, JSON.stringify(sonuc)).toBeGreaterThan(0);
  expect(sonuc.yuklu.join(" "), "font-stretch aralığı").toContain("62% 125%");
  expect(sonuc.oran, "125% daha geniş").toBeGreaterThan(1.1);
  expect(sonuc.tl).not.toBeCloseTo(sonuc.tlYedek, 0);
});

for (const tema of ["acik", "koyu"] as const) {
  for (const g of [1440, 768, 390]) {
    test(`ekran görüntüsü ${tema} ${g}px`, async ({ page, context }) => {
      await context.addCookies([{ name: "fc_tema", value: tema, url: KOKEN }]);
      await page.setViewportSize({ width: g, height: g === 390 ? 844 : 900 });
      await page.goto("/");
      await page.evaluate(() => document.fonts.ready);
      await page.screenshot({ ...GORUNTU, path: `tests/ekran/cikti/kabuk-${tema}-${g}.png` });
      await page.goto("/stil");
      await page.evaluate(() => document.fonts.ready);
      // Sağlık satırı sonuçlanmış olsun (backend açıksa "ulaşıldı (Healthy)", CI'da BFF 502); sonucu bu test denetlemez.
      await expect(page.getByText("Backend (BFF üzerinden")).not.toContainText("denetleniyor");
      await page.screenshot({ ...GORUNTU, path: `tests/ekran/cikti/stil-${tema}-${g}.png`, fullPage: true });
    });
  }
}
