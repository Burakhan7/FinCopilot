import { type Page, expect, test } from "@playwright/test";

/**
 * Gerçek geliştirme ortamıyla banka bağlama (GERCEK_BACKEND=1; web 3000 → Api 8080 → Mock HHS 8090): 9001 banka
 * uygulamasından onay (A, Mock /banka-uygulamasi), 9002 bağlantıyla (Y, Mock /gkd sayfaları), ikisinde de ilk yükleme
 * succeeded; sonunda iki bağlantı da kaldırılır. Yalnız Deniz Arslan (Mock, TCKN 10000000528; diğer kişiler elle
 * denemeler için). Test hesabı sabit: 0500 000 05 28, "Deniz Arslan Test"; ikinci çalıştırma aynı hesapla girer
 * (kimlik no zaten kayıtlı), önceki çalıştırmadan kalan bağlantı varsa önce kaldırılır. Numara sabit olduğu için
 * önceki çalıştırmadan 60 sn geçmediyse kod bekleme süresi gerçekten beklenir; saatte en çok 5 kod (backend kuralı).
 */
const TELEFON = "0500 000 05 28";
const AD = "Deniz Arslan Test";
const PIN = "482915";
const KOD = "123456";
const TCKN = "10000000528";
const MOCK = "http://localhost:8090";
const MOCK_SIFRE = "Test1234";

const bas = Date.now();
const log = (m: string) => console.log(`[${((Date.now() - bas) / 1000).toFixed(1).padStart(6)} sn] ${m}`);

async function tuslaGir(page: Page, pin: string) {
  await page.locator('[aria-label="PIN tuş takımı"][data-hazir]').waitFor();
  for (const r of pin) await page.getByRole("group", { name: "PIN tuş takımı" }).getByRole("button", { name: r, exact: true }).click();
}

interface Riza {
  id: string;
  hhsKod: string;
  rizaDrm: string;
  rizaIptDtyKod: string | null;
  lastSync: { kind: string; status: string } | null;
}

async function rizalar(page: Page): Promise<Riza[]> {
  const r = await page.request.get("/api/consents");
  expect(r.status()).toBe(200);
  return (await r.json()) as Riza[];
}

/** Deniz'in açık (B/Y/K) bağlantılarını kaldırır (DELETE /consents/{id}: bankada da iptal). */
async function kaldir(page: Page, neden: string) {
  for (const c of (await rizalar(page)).filter((x) => ["B", "Y", "K"].includes(x.rizaDrm))) {
    const r = await page.request.delete(`/api/consents/${c.id}`, { headers: { origin: new URL(page.url()).origin } });
    log(`${neden}: ${c.hhsKod} (${c.rizaDrm}) kaldırıldı → ${r.status()}`);
    expect(r.status()).toBeLessThan(300);
  }
}

async function ilkYuklemeBitti(page: Page, hhsKod: string) {
  await expect(page.getByRole("heading", { name: "Hareketlerin geldi" })).toBeVisible({ timeout: 300_000 });
  const c = (await rizalar(page)).filter((x) => x.hhsKod === hhsKod && x.rizaDrm === "K").at(-1)!;
  expect(c.lastSync).toMatchObject({ kind: "backfill", status: "succeeded" });
  log(`${hhsKod}: ilk yükleme ${c.lastSync!.status}; ekranda: ${(await page.locator("section[aria-labelledby=bulunan-baslik]").innerText()).replace(/\s+/g, " ")}`);
}

test("gerçek backend: banka bağlama (A ve Y), ilk yükleme, bağlantıları kaldırma", async ({ page, context, baseURL }) => {
  const adresler: string[] = [];
  page.on("framenavigated", (f) => adresler.push(f.url()));
  expect((await page.request.get("/api/health")).status(), "Api'ye ulaşılamıyor (dev-baslat.ps1 açık mı?)").toBe(200);

  // 1) Giriş ya da kayıt (aynı yol)
  await page.goto("/giris/telefon");
  await page.getByLabel("Cep telefonu").fill(TELEFON);
  for (let deneme = 0; ; deneme++) {
    await page.getByRole("button", { name: "Kod gönder" }).click();
    const sonuc = await Promise.race([
      page.waitForURL(/\/giris\/kod$/).then(() => "kod" as const, () => null),
      page.getByRole("alert").filter({ hasText: "Yeni kod istemeden önce biraz bekleyin." }).waitFor().then(() => "bekle" as const, () => null),
    ]);
    if (sonuc === "kod") break;
    expect(deneme, "aynı numaraya kod bekleme süresi geçmedi").toBe(0);
    log("önceki çalıştırmadan 60 sn geçmemiş: 61 sn bekleniyor (backend kuralı)");
    await page.waitForTimeout(61_000);
  }
  await page.getByLabel("Doğrulama kodu (6 hane)").fill(KOD);
  await page.waitForURL(/\/giris\/(kayit|pin)$/);
  if (page.url().endsWith("/kayit")) {
    await page.getByLabel("Adın").fill(AD);
    await page.getByLabel("PIN", { exact: true }).fill(PIN);
    await page.getByLabel("PIN tekrar").fill(PIN);
    await page.getByRole("button", { name: "Devam et" }).click();
    await page.waitForURL(/\/banka\?ilk=1$/);
    log("ilk çalıştırma: kayıt → banka bağlama");
  } else {
    await tuslaGir(page, PIN);
    await page.waitForURL(new URL("/", baseURL).href);
    log("hesap vardı: PIN ile giriş");
  }
  await kaldir(page, "önceki çalıştırmadan kalan");

  // 2) 9001: banka uygulamasından onay (A)
  await page.goto("/banka");
  await page.locator('[data-banka="9001"]').getByRole("button", { name: /Bağla|Baştan başla/ }).click();
  await page.waitForURL(/\/banka\/(kimlik\/9001|onay)$/);
  if (page.url().includes("/kimlik/")) {
    await page.getByLabel("T.C. kimlik no").fill(TCKN);
    await page.getByRole("button", { name: "Bankada onaya git" }).click();
    log("kimlik no istendi ve kaydedildi");
  } else log("kimlik no zaten kayıtlı: sorulmadı");
  await page.waitForURL(/\/banka\/onay$/);
  await expect(page.getByRole("heading", { name: "Onay bekleniyor" })).toBeVisible();
  log("9001: onay bekleniyor (A) → Mock banka uygulamasında onay");
  const uygulama = await context.newPage();
  await uygulama.goto(`${MOCK}/banka-uygulamasi?hhsKod=9001`);
  await uygulama.getByLabel("T.C. Kimlik No").fill(TCKN);
  await uygulama.getByLabel("Şifre").fill(MOCK_SIFRE);
  await uygulama.getByRole("button", { name: "Giriş" }).click();
  await uygulama.getByRole("button", { name: "Onayla" }).first().click();
  await expect(uygulama.getByText("Onay verildi.")).toBeVisible();
  await uygulama.close();
  await page.waitForURL(/\/banka\/esitleme\/9001$/, { timeout: 30_000 });
  log("9001: bağlandı → eşitleme");
  await ilkYuklemeBitti(page, "9001");

  // 3) 9002: bildirim gelmedi → bağlantıyla (Y), Mock GKD sayfaları
  await page.goto("/banka");
  await page.locator('[data-banka="9002"]').getByRole("button", { name: /Bağla|Baştan başla/ }).click();
  await page.waitForURL(/\/banka\/onay$/);
  await page.getByRole("button", { name: "Bildirim gelmedi, bağlantıyla aç" }).click();
  await page.waitForURL(/localhost:8090\/gkd\//);
  log("9002: bağlantıyla → Mock GKD sayfası");
  await page.getByLabel("T.C. Kimlik No").fill(TCKN);
  await page.getByLabel("Şifre").fill(MOCK_SIFRE);
  await page.getByRole("button", { name: "Giriş" }).click();
  await page.getByLabel("SMS kodu").fill(KOD);
  await page.getByRole("button", { name: "Doğrula" }).click();
  await page.getByRole("button", { name: "Onayla" }).click();
  await page.waitForURL(/\/banka\/esitleme\/9002$/, { timeout: 30_000 });
  log("9002: bankadan dönüş → eşitleme");
  await ilkYuklemeBitti(page, "9002");

  // Dönüş kodları bizim adreslerimizde yok (yalnız bankanın sayfasında).
  const bizim = adresler.filter((a) => a.startsWith(baseURL!));
  for (const a of bizim) expect(a, a).not.toMatch(/rizaNo|drmKod|yetKod/);
  log(`bizim kökende ${bizim.length} gezinme, hiçbirinde dönüş kodu yok`);
  expect(await page.evaluate(() => document.cookie)).toBe("");

  // 4) Bugün: bağlı banka var, "Banka bağla" çağrısı yok; bağlantıları kaldır
  await page.goto("/");
  await expect(page.getByRole("heading", { name: "Bugün" })).toBeVisible();
  await expect(page.getByRole("link", { name: "Banka bağla" })).toHaveCount(0);
  await kaldir(page, "test sonu");
  const son = await rizalar(page);
  expect(son.filter((c) => ["B", "Y", "K"].includes(c.rizaDrm))).toEqual([]);
  log(`kalan bağlantı yok (${son.length} kayıt, hepsi I/S)`);
});
