import { type BrowserContext, type Page, expect, test } from "@playwright/test";
import { tutar } from "../../src/lib/bicim";

/**
 * Gerçek geliştirme ortamıyla Takvim (GERCEK_BACKEND=1; web 3000 → Api 8080 → Mock HHS 8090), yalnız Deniz Arslan
 * (Mock, TCKN 10000000528): 9001 + 9002 bağlanır. Takvim'de elle bir gider eklenir → günlük limitte ayrılan tutar o kadar
 * artar ve Bugün yeni kalanı gösterir; kalem silinince limit eski değerine döner. Sonda bağlantılar kaldırılır.
 */
const TELEFON = "0500 000 05 28";
const AD = "Deniz Arslan Test";
const PIN = "482915";
const KOD = "123456";
const TCKN = "10000000528";
const MOCK = "http://localhost:8090";
const MOCK_SIFRE = "Test1234";
const KALEM = "W7 deneme gideri";

const bas = Date.now();
const log = (m: string) => console.log(`[${((Date.now() - bas) / 1000).toFixed(1).padStart(6)} sn] ${m}`);

async function al<T>(page: Page, yol: string): Promise<T> {
  const r = await page.request.get(`/api${yol}`);
  expect(r.status(), yol).toBe(200);
  return (await r.json()) as T;
}
const koken = (page: Page) => ({ origin: new URL(page.url()).origin });

async function tuslaGir(page: Page, pin: string) {
  await page.locator('[aria-label="PIN tuş takımı"][data-hazir]').waitFor();
  for (const r of pin) await page.getByRole("group", { name: "PIN tuş takımı" }).getByRole("button", { name: r, exact: true }).click();
}

async function kaldir(page: Page, neden: string) {
  for (const c of (await al<{ id: string; hhsKod: string; rizaDrm: string }[]>(page, "/consents")).filter((x) => ["B", "Y", "K"].includes(x.rizaDrm))) {
    const r = await page.request.delete(`/api/consents/${c.id}`, { headers: koken(page) });
    log(`${neden}: bağlantı ${c.hhsKod} (${c.rizaDrm}) kaldırıldı → ${r.status()}`);
    expect(r.status()).toBeLessThan(300);
  }
}

/** Önceki çalıştırmadan kalan deneme kalemleri silinir. */
async function kalemleriTemizle(page: Page) {
  for (const k of (await al<{ id: string; name: string; status: string }[]>(page, "/recurring?includeRejected=true")).filter((x) => x.name === KALEM && x.status === "manual")) {
    const r = await page.request.delete(`/api/recurring/${k.id}`, { headers: koken(page) });
    log(`önceki deneme kalemi silindi → ${r.status()}`);
  }
}

test("gerçek backend: Takvim'de elle eklenen gider günlük limiti değiştirir, silinince eski değer (Deniz)", async ({ page, context, baseURL }) => {
  expect((await page.request.get("/api/health")).status(), "Api'ye ulaşılamıyor (dev-baslat.ps1 açık mı?)").toBe(200);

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
  } else {
    await tuslaGir(page, PIN);
    await page.waitForURL(new URL("/", baseURL).href);
  }
  await kaldir(page, "önceki çalıştırmadan kalan");
  await kalemleriTemizle(page);

  try {
    await baglan(page, context, "9001");
    await baglan(page, context, "9002");
    await denetle(page);
  } finally {
    await kalemleriTemizle(page);
    await kaldir(page, "test sonu");
  }
  expect((await al<{ rizaDrm: string }[]>(page, "/consents")).filter((c) => ["B", "Y", "K"].includes(c.rizaDrm))).toEqual([]);
});

async function baglan(page: Page, context: BrowserContext, hhs: string) {
  await page.goto("/banka");
  await page.locator(`[data-banka="${hhs}"]`).getByRole("button", { name: /Bağla|Baştan başla/ }).click();
  await page.waitForURL(new RegExp(`/banka/(kimlik/${hhs}|onay)$`));
  if (page.url().includes("/kimlik/")) {
    await page.getByLabel("T.C. kimlik no").fill(TCKN);
    await page.getByRole("button", { name: "Bankada onaya git" }).click();
  }
  await page.waitForURL(/\/banka\/onay$/);
  const uygulama = await context.newPage();
  await uygulama.goto(`${MOCK}/banka-uygulamasi?hhsKod=${hhs}`);
  await uygulama.getByLabel("T.C. Kimlik No").fill(TCKN);
  await uygulama.getByLabel("Şifre").fill(MOCK_SIFRE);
  await uygulama.getByRole("button", { name: "Giriş" }).click();
  await uygulama.getByRole("button", { name: "Onayla" }).first().click();
  await expect(uygulama.getByText("Onay verildi.")).toBeVisible();
  await uygulama.close();
  await page.waitForURL(new RegExp(`/banka/esitleme/${hhs}$`), { timeout: 30_000 });
  await expect(page.getByRole("heading", { name: "Hareketlerin geldi" })).toBeVisible({ timeout: 300_000 });
  log(`${hhs}: ilk yükleme bitti`);
}

type Limit = { until: string; paydaySource: string; reserved: number; dailyLimit: number; remainingToday: number; deficit: number };

async function sabitLimit(page: Page): Promise<Limit> {
  // Kategorizasyon ve düzenli kalem işi ilk yüklemeden sonra çalışır: limit 5 sn arayla iki kez aynı olana kadar bekle.
  let once = "";
  await expect
    .poll(
      async () => {
        const simdi = JSON.stringify(await al<unknown>(page, "/safe-to-spend"));
        const ayni = simdi === once;
        once = simdi;
        return ayni;
      },
      { timeout: 180_000, intervals: [5_000] },
    )
    .toBe(true);
  return JSON.parse(once) as Limit;
}

const bosluk = (s: string) => s.replace(/\s+/g, " ");
const limitMetni = async (page: Page) => bosluk(await page.locator("[data-hal]").innerText());
const gunEkle =(g: string, n: number) => new Date(Date.parse(`${g}T00:00:00Z`) + n * 86_400_000).toISOString().slice(0, 10);

async function denetle(page: Page) {
  const once = await sabitLimit(page);
  const bugun = new Intl.DateTimeFormat("en-CA", { timeZone: "Europe/Istanbul" }).format(new Date());
  // Ödeme limit ufkunun içinde olmalı (maaş günü dahil değil).
  const tarih = once.until > gunEkle(bugun, 1) ? gunEkle(bugun, 1) : bugun;
  log(`önce: ayrılan ${once.reserved}, limit ${once.dailyLimit}, kalan ${once.remainingToday} (ufuk ${once.until}, ${once.paydaySource}); kalem tarihi ${tarih}`);

  // Takvim: elle gider ekle (3.000 TL, her ay).
  await page.goto("/takvim");
  const d = page.locator("[data-duzenli-bolumu]");
  await d.locator("[data-ekle]").click();
  const p = page.locator("dialog[open]");
  await p.getByLabel("Ad", { exact: true }).fill(KALEM);
  await p.getByLabel("Tür").selectOption("other");
  await p.getByLabel("Tutar").fill("3.000");
  await p.getByLabel("Sıklık").selectOption("30");
  await p.getByLabel("Sonraki tarih").fill(tarih);
  await p.locator("[data-ekle-kaydet]").click();
  await expect(page.locator("dialog[open]")).toHaveCount(0);
  await expect(d.locator('[data-grup="gider"]')).toContainText(KALEM);

  const sonra = await al<Limit>(page, "/safe-to-spend");
  log(`ekledikten sonra: ayrılan ${sonra.reserved}, limit ${sonra.dailyLimit}, kalan ${sonra.remainingToday}, açık ${sonra.deficit}`);
  expect(Math.round((sonra.reserved - once.reserved) * 100)).toBe(300_000);
  if (once.deficit === 0) expect(sonra.dailyLimit).toBeLessThan(once.dailyLimit);
  // Bugün yeni değeri gösterir (önbellek tazelendi).
  await page.getByRole("link", { name: "Bugün" }).first().click();
  await expect.poll(() => limitMetni(page)).toContain(bosluk(tutar(sonra.deficit > 0 ? sonra.deficit : sonra.dailyLimit)));

  // Sil → eski değer.
  await page.goto("/takvim");
  const id = (await al<{ id: string; name: string }[]>(page, "/recurring")).find((x) => x.name === KALEM)!.id;
  await page.goto(`/takvim?kalem=${id}`);
  await page.locator("dialog[open] [data-sil]").click();
  await expect(page.locator("dialog[open]")).toHaveCount(0);
  await expect(page.locator(`[data-kalem="${id}"]`)).toHaveCount(0);
  const geri = await al<Limit>(page, "/safe-to-spend");
  log(`sildikten sonra: ayrılan ${geri.reserved}, limit ${geri.dailyLimit}, kalan ${geri.remainingToday}`);
  expect(geri.reserved).toBe(once.reserved);
  expect(geri.dailyLimit).toBe(once.dailyLimit);
  await page.getByRole("link", { name: "Bugün" }).first().click();
  await expect.poll(() => limitMetni(page)).toContain(bosluk(tutar(geri.deficit > 0 ? geri.deficit : geri.dailyLimit)));
}
