import { expect, type Page, test } from "@playwright/test";
import { hazirla } from "./bugun.destek";

/**
 * W9 hata hâlleri: her ana ekran ne olduğunu ve ne yapılacağını söyler, boş ya da dönen ekran kalmaz. Backend 500 (kodsuz;
 * sunucunun başlığı gösterilmez), backend'e ulaşılamıyor (bağlantı kopuyor), hiç banka yok (bankanı bağla). Oturum düşmesi
 * giris.spec.ts'te, boş veri her ekranın kendi testinde.
 */
const VERI_YOLLARI = ["/overview", "/safe-to-spend", "/obligations", "/forecast", "/transactions", "/alerts", "/cards/cycles", "/cards",
  "/installments/schedule", "/recurring", "/kmh", "/spending/breakdown", "/categories", "/accounts", "/category-rules"];
const EKRANLAR = ["/", "/uyarilar", "/hareketler", "/hareketler/dagilim", "/kartlar", "/plan", "/plan/kmh", "/takvim", "/hesap"];

async function hatalarGorunur(page: Page, adres: string, metin: RegExp) {
  await page.goto(adres);
  const main = page.locator("main");
  await expect(main.getByRole("alert").first(), adres).toBeVisible({ timeout: 15_000 });
  await expect(main.locator("[data-iskelet]"), `${adres} yükleniyor'da kalmadı`).toHaveCount(0);
  for (const a of await main.getByRole("alert").all()) {
    await expect(a.getByRole("button", { name: "Tekrar dene" }), adres).toBeVisible();
  }
  await expect(main, adres).not.toContainText(/An error occurred|Internal Server Error|undefined|null/);
  if (adres !== "/") await expect(main.getByRole("alert").first(), adres).toContainText(metin);
}

test("hata hâlleri: 500 ve ulaşılamayan backend her ekranda ne olduğunu ve Tekrar dene'yi gösterir; banka yoksa Bankanı bağla", async ({ page }) => {
  test.setTimeout(240_000);
  for (const adres of EKRANLAR) {
    const a = await hazirla(page);
    for (const y of VERI_YOLLARI) a.zorla.set(y, { durum: 500, title: "An error occurred while processing your request." });
    await hatalarGorunur(page, adres, /Bir şeyler ters gitti/);
  }
  for (const adres of ["/plan", "/takvim"]) {
    const a = await hazirla(page);
    for (const y of VERI_YOLLARI) a.kopar.add(y);
    await hatalarGorunur(page, adres, /Sunucuya şu an ulaşılamıyor/);
  }
  for (const adres of EKRANLAR.filter((x) => x !== "/uyarilar" && x !== "/hesap")) {
    await hazirla(page, { rizalar: [] });
    await page.goto(adres);
    await expect(page.locator("main").getByRole("link", { name: "Banka bağla" }), adres).toBeVisible();
  }
});
