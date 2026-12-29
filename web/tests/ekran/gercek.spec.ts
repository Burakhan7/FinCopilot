import { randomInt } from "node:crypto";
import { type Page, expect, test } from "@playwright/test";

/**
 * Gerçek geliştirme ortamıyla uçtan uca (GERCEK_BACKEND=1; web 3000 → Api 8080, dev SMS kodu 123456):
 * kayıt → çıkış → giriş → kilit → açma → PIN sıfırlama.
 *
 * Her çalıştırmada yeni numara. Aynı numaraya kodlar arasında 60 sn bekleme ve saatte en çok 5 kod var: senaryo 3 kod
 * ister, bekleme gerçekten beklenir (backend ayarı değiştirilmez). Kişi adı test olduğu belli: "Test Otomatik E2E".
 * Kilit 5 dakikayı beklemek yerine imzalı etkinlik çerezi bozularak kurulur (kilit yalnız bu çereze bakar); kilit açma
 * gerçek /auth/unlock'tur.
 */
const KOD = "123456";
const AD = "Test Otomatik E2E";
const PIN1 = "482915";
const PIN2 = "593716";
const BEKLEME_MS = 61_000;

const numara = `0559${String(randomInt(0, 10_000_000)).padStart(7, "0")}`;
let sonKod = 0;
const bas = Date.now();
const log = (m: string) => console.log(`[${((Date.now() - bas) / 1000).toFixed(1).padStart(6)} sn] ${m}`);

async function kodIste(page: Page, dugme = "Kod gönder") {
  const kalan = sonKod + BEKLEME_MS - Date.now();
  if (sonKod && kalan > 0) {
    log(`aynı numaraya yeni kod için ${Math.ceil(kalan / 1000)} sn bekleniyor (backend: 60 sn)`);
    await page.waitForTimeout(kalan);
  }
  await page.getByRole("button", { name: dugme }).click();
  await page.waitForURL(/\/(giris|pin-sifirla)\/kod$/);
  sonKod = Date.now();
  log(`kod istendi → ${new URL(page.url()).pathname}`);
  await page.getByLabel("Doğrulama kodu (6 hane)").fill(KOD);
}

async function tuslaGir(page: Page, pin: string) {
  await page.locator('[aria-label="PIN tuş takımı"][data-hazir]').waitFor();
  for (const r of pin) await page.getByRole("group", { name: "PIN tuş takımı" }).getByRole("button", { name: r, exact: true }).click();
}

test("gerçek backend: kayıt → çıkış → giriş → kilit → açma → PIN sıfırlama", async ({ page, context, baseURL }) => {
  log(`web ${baseURL}, numara ${numara.slice(0, 4)}•••${numara.slice(-2)} (her çalıştırmada yeni)`);
  const saglik = await page.request.get("/api/health");
  expect(saglik.status(), "Api'ye ulaşılamıyor (dev-baslat.ps1 açık mı?)").toBe(200);
  log(`/api/health → ${saglik.status()} ${await saglik.text()}`);

  // 1) Kayıt
  await page.goto("/");
  await expect(page).toHaveURL(/\/giris$/);
  await page.getByRole("link", { name: "Başla" }).click();
  await page.getByLabel("Cep telefonu").fill(numara);
  await kodIste(page);
  await page.waitForURL(/\/giris\/kayit$/);
  log("kod doğrulandı, numara kayıtlı değil → kayıt ekranı");
  await page.getByLabel("Adın").fill(AD);
  await page.getByLabel("PIN", { exact: true }).fill(PIN1);
  await page.getByLabel("PIN tekrar").fill(PIN1);
  await page.getByRole("button", { name: "Devam et" }).click();
  // W2: kayıttan sonra banka bağlama (atlanabilir).
  await page.waitForURL(new URL("/banka?ilk=1", baseURL).href);
  await page.getByRole("link", { name: "Şimdilik geç" }).click();
  await page.waitForURL(new URL("/", baseURL).href);
  log("kayıt tamam → banka bağlama → Şimdilik geç → Bugün");
  const me = await page.request.get("/api/me");
  expect(me.status()).toBe(200);
  expect(((await me.json()) as { fullName: string }).fullName).toBe(AD);
  log(`/api/me → 200, ad "${AD}"`);

  // 2) Çıkış (Hesap, onaylı)
  await page.goto("/hesap");
  await page.getByRole("button", { name: "Çıkış yap" }).click();
  await page.getByRole("dialog").getByRole("button", { name: "Çıkış yap" }).click();
  await page.waitForURL(/\/giris$/);
  expect((await page.request.get("/api/me")).status()).toBe(401);
  log("çıkış tamam → /giris, /api/me 401");

  // 3) Giriş (aynı yol: telefon → SMS → PIN)
  await page.getByRole("link", { name: "Hesabım var, giriş yap" }).click();
  await page.getByLabel("Cep telefonu").fill(numara);
  await kodIste(page);
  await page.waitForURL(/\/giris\/pin$/);
  log("kod doğrulandı, numara kayıtlı → PIN ekranı");
  await tuslaGir(page, "000000");
  await expect(page.locator("main [role=alert]")).toHaveText("Telefon numarası veya PIN hatalı.");
  log("yanlış PIN → invalid_credentials (sabit metin)");
  await tuslaGir(page, PIN1);
  await page.waitForURL(new URL("/", baseURL).href);
  log("giriş tamam → Bugün");

  // 4) Kilit → açma
  await context.addCookies([{ name: "fc_etkin", value: "0.bozuk", url: baseURL!, httpOnly: true, sameSite: "Lax" }]);
  await page.goto("/kartlar");
  await expect(page).toHaveURL(/\/kilit\?donus=%2Fkartlar$/);
  await expect(page.getByRole("heading", { name: "Tekrar hoş geldin, Test" })).toBeVisible();
  log("kilitli → /kilit (ad çerezden: Test)");
  await tuslaGir(page, "000000");
  await expect(page.locator("main [role=alert]")).toContainText("deneme hakkın kaldı");
  log(`yanlış PIN → invalid_pin: "${await page.locator("main [role=alert]").textContent()}"`);
  await tuslaGir(page, PIN1);
  await page.waitForURL(/\/kartlar$/);
  log("kilit açıldı → /kartlar");

  // 5) PIN sıfırlama (oturum açıkken de açılır), yeni PIN'le kilit açma
  await page.goto("/pin-sifirla");
  await expect(page.getByText("bütün cihazlardaki oturumların kapanır")).toBeVisible();
  await page.getByLabel("Cep telefonu").fill(numara);
  await kodIste(page);
  await page.waitForURL(/\/pin-sifirla\/yeni$/);
  await page.getByLabel("Yeni PIN", { exact: true }).fill(PIN2);
  await page.getByLabel("Yeni PIN tekrar").fill(PIN2);
  await page.getByRole("button", { name: "PIN'i değiştir" }).click();
  await page.waitForURL(new URL("/", baseURL).href);
  log("PIN sıfırlandı → Bugün");
  await context.addCookies([{ name: "fc_etkin", value: "0.bozuk", url: baseURL!, httpOnly: true, sameSite: "Lax" }]);
  await page.goto("/");
  await expect(page).toHaveURL(/\/kilit$/);
  await tuslaGir(page, PIN2);
  await page.waitForURL(new URL("/", baseURL).href);
  log("yeni PIN'le kilit açıldı");

  await page.goto("/hesap");
  await page.getByRole("button", { name: "Çıkış yap" }).click();
  await page.getByRole("dialog").getByRole("button", { name: "Çıkış yap" }).click();
  await page.waitForURL(/\/giris$/);
  log("son çıkış tamam; toplam 3 SMS kodu");
});
