import { type BrowserContext, type Page, expect, test } from "@playwright/test";
import { tutar } from "../../src/lib/bicim";

/**
 * Gerçek geliştirme ortamıyla Plan (GERCEK_BACKEND=1; web 3000 → Api 8080 → Mock HHS 8090), yalnız Deniz Arslan
 * (Mock, TCKN 10000000528): 9002 (Ege Bank) uygulamadan onayla bağlanır. Grafiğin en düşük günü ve tutarı, aktarım
 * tutarları ve 18.000 TL 6 taksit denemesinin cevabı API'nin değerleriyle aynı olmalı. Sonda bağlantı kaldırılır.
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

test("gerçek backend: Plan grafiği, aktarım ve simülasyon API ile aynı (Deniz)", async ({ page, context, baseURL }) => {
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

  try {
    // Vadesiz hesap Anadolu'da (9001), kart Ege'de (9002): ikisi de bağlanır.
    await baglan(page, context, "9001");
    await baglan(page, context, "9002");
    await denetle(page);
  } finally {
    await kaldir(page, "test sonu");
  }
  expect((await al<{ rizaDrm: string }[]>(page, "/consents")).filter((c) => ["B", "Y", "K"].includes(c.rizaDrm))).toEqual([]);
});

type Tahmin = {
  lowest: number; lowestDate: string;
  transfers: { accountId: string; amount: number; shortfall: number }[];
};
type Sim = { verdict: string; verdictText: string; after: { lowest: number } | null; card: { cardName: string } | null };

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

async function denetle(page: Page) {
  // Kategorizasyon ve düzenli kalem işi ilk yüklemeden sonra çalışır: tahmin 5 sn arayla iki kez aynı olana kadar bekle.
  let once = "";
  await expect
    .poll(
      async () => {
        const simdi = JSON.stringify(await al<unknown>(page, "/forecast?days=30"));
        const ayni = simdi === once;
        once = simdi;
        return ayni;
      },
      { timeout: 180_000, intervals: [5_000] },
    )
    .toBe(true);

  // Grafik: en düşük gün ve tutar API ile aynı; aktarımlar aynı tutarda.
  const t = await al<Tahmin>(page, "/forecast?days=30");
  log(`30 gün: en düşük ${t.lowest} (${t.lowestDate}), aktarım ${t.transfers.map((x) => `${x.amount}/${x.shortfall}`).join(", ") || "yok"}`);
  await page.goto("/plan");
  const g = page.locator("[data-plan-grafik]");
  await expect(g.locator("[data-en-dusuk-yazi]")).toHaveText(`En düşük ${tutar(t.lowest)}`);
  await expect(g.locator(`[data-gun="${t.lowestDate}"]`)).toHaveAttribute("data-en-dusuk", "");
  await expect(page.locator("[data-aktarim]")).toHaveCount(t.transfers.length);
  for (const a of t.transfers) await expect(page.locator(`[data-aktarim="${a.accountId}"]`)).toHaveAttribute("data-aktarim-tutari", String(a.amount));

  // Simülasyon: ekran ↔ API aynı istek (18.000 TL, 6 taksit).
  const istek = { amount: 18_000, type: "installment", installments: 6, startDate: null, cardId: null, accountId: null };
  const r = await page.request.post("/api/simulate/expense", { data: istek, headers: koken(page) });
  expect(r.status()).toBe(200);
  const sim = (await r.json()) as Sim;
  log(`simülasyon 18.000 / 6 taksit: ${sim.verdict} · ${sim.card?.cardName ?? "kart yok"} · ${sim.verdictText}`);
  const f = page.locator("[data-simulasyon]");
  await f.getByLabel("Tutar").fill("18.000");
  await f.getByLabel("Nasıl?").selectOption("installment");
  await f.getByRole("button", { name: "Dene" }).click();
  await expect(page.locator("[data-cevap]")).toHaveAttribute("data-cevap", sim.verdict);
  await expect(page.locator("[data-cevap]")).toHaveText(sim.verdictText);
  if (sim.after) await expect(page.locator("[data-sonra-en-dusuk]")).toContainText(tutar(sim.after.lowest));
}
