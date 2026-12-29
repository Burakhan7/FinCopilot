import { expect, test } from "@playwright/test";
import { tarih } from "../../src/lib/bicim";
import { hazirla, yuklendi } from "./bugun.destek";

/**
 * Kabuk eşitleme alanı (W3): son eşitleme (onaylı bankaların en eskisi), başarısız banka, POST /sync (5 dk sınırı →
 * "Az önce güncellendi"), ilerleme ve tazeleme, açılışta bir kez, sekme gizliyken istek yok.
 */
/** Bugünse saat, değilse gün + saat (İstanbul): gece yarısından sonra "3 saat önce" dünkü güne düşer. */
const SAAT = (iso: string) => tarih(iso, tarih(new Date(), "kisa") === tarih(iso, "kisa") ? "saat" : "tarihSaat");
const esitleSayisi = (a: Awaited<ReturnType<typeof hazirla>>) => a.istekler.filter((i) => i.yontem === "POST" && i.yol === "/sync").length;

test("son eşitleme: onaylı bankaların en eskisi; başarısız banka gizlenmez (web ve 390)", async ({ page }) => {
  const yeni = new Date(Date.now() - 10 * 60_000).toISOString();
  const eski = new Date(Date.now() - 3 * 3600_000).toISOString();
  await hazirla(page, {
    rizalar: [
      { syncedUntil: yeni },
      {
        hhsKod: "9002",
        syncedUntil: eski,
        lastSync: { kind: "scheduled", status: "failed", startedAt: yeni, finishedAt: yeni },
      },
      { hhsKod: "9003", rizaDrm: "I", syncedUntil: new Date(Date.now() - 30 * 86_400_000).toISOString() },
    ],
  });
  await page.goto("/");
  const alan = page.locator("header [data-esitleme]");
  await expect(alan).toHaveText(`Son eşitleme ${SAAT(eski)} · Ege Bank eşitlenemedi`);
  await page.setViewportSize({ width: 390, height: 844 });
  await expect(alan).toBeHidden();
  await expect(page.locator("main")).toContainText(`Son eşitleme ${SAAT(eski)} · Ege Bank eşitlenemedi`);
});

test("açılışta bir kez kendiliğinden; menüde gezinince tekrar yok; ilerleme bitince veriler tazelenir", async ({ page }) => {
  const a = await hazirla(page, { esitlemeAtla: false, veri: (b) => void (b.esitleme.sureMs = 2_000) });
  await page.goto("/");
  await yuklendi(page);
  await expect.poll(() => esitleSayisi(a)).toBe(1);
  const dugme = page.getByRole("button", { name: "Eşitleniyor" });
  await expect(dugme).toBeDisabled();
  await expect(page.locator("header [data-esitleme]")).toHaveText("Eşitleniyor…");
  const once = a.sayi("/overview");
  await expect(page.getByRole("button", { name: "Şimdi eşitle" })).toBeEnabled({ timeout: 10_000 });
  await expect.poll(() => a.sayi("/overview")).toBeGreaterThan(once);
  await page.getByRole("link", { name: "Kartlar" }).first().click();
  await page.getByRole("link", { name: "Bugün" }).first().click();
  await yuklendi(page);
  expect(esitleSayisi(a)).toBe(1);
});

test("5 dk sınırı: hepsi atlandıysa 'Az önce güncellendi'", async ({ page }) => {
  const a = await hazirla(page, { esitlemeAtla: true });
  await page.goto("/");
  await yuklendi(page);
  await expect.poll(() => esitleSayisi(a)).toBe(1); // açılıştaki (sessiz)
  await expect(page.getByRole("status").filter({ hasText: "Az önce güncellendi" })).toHaveCount(0);
  await page.getByRole("button", { name: "Şimdi eşitle" }).click();
  await expect(page.getByText("Az önce güncellendi")).toBeVisible();
  expect(esitleSayisi(a)).toBe(2);
});

test("eşitleme başarısız olursa banka adıyla yazılır", async ({ page }) => {
  const a = await hazirla(page, { esitlemeAtla: false, veri: (b) => void (b.esitleme.sonuc = "failed") });
  await page.goto("/");
  await expect.poll(() => esitleSayisi(a)).toBe(1);
  await expect(page.locator("header [data-esitleme]")).toContainText("Anadolu Bank eşitlenemedi", { timeout: 10_000 });
});

test("sekme gizliyken istek gitmez; görünür olunca bir kez", async ({ page }) => {
  await page.addInitScript(() => {
    let gizli = true;
    Object.defineProperty(Document.prototype, "visibilityState", { configurable: true, get: () => (gizli ? "hidden" : "visible") });
    Object.defineProperty(Document.prototype, "hidden", { configurable: true, get: () => gizli });
    (window as unknown as { goster: () => void }).goster = () => {
      gizli = false;
      document.dispatchEvent(new Event("visibilitychange"));
    };
  });
  const a = await hazirla(page, { esitlemeAtla: true });
  await page.goto("/");
  await yuklendi(page);
  await page.waitForTimeout(1_500);
  expect(esitleSayisi(a)).toBe(0);
  await page.evaluate(() => (window as unknown as { goster: () => void }).goster());
  await expect.poll(() => esitleSayisi(a)).toBe(1);
  await page.waitForTimeout(500);
  expect(esitleSayisi(a)).toBe(1);
});

test("banka yokken eşitle pasif, istek yok", async ({ page }) => {
  const a = await hazirla(page, { rizalar: [] });
  await page.goto("/");
  await expect(page.getByRole("button", { name: "Şimdi eşitle" })).toBeDisabled();
  await page.waitForTimeout(500);
  expect(esitleSayisi(a)).toBe(0);
});
