import { type BrowserContext, type Page, expect, test } from "@playwright/test";
import { tutar } from "../../src/lib/bicim";

/**
 * Gerçek geliştirme ortamıyla Kartlar (GERCEK_BACKEND=1; web 3000 → Api 8080 → Mock HHS 8090), yalnız Deniz Arslan
 * (Mock, TCKN 10000000528): kartının olduğu 9002 (Ege Bank, Gold Kart) uygulamadan onayla bağlanır. Ekrandaki
 * kullanılabilir limit, kalan borç, asgari ödeme, ekstre ekranındaki kalan borç ve "Hangi kartla alayım?" yanıtındaki
 * kart + faizsiz gün API'nin değerleriyle aynı olmalı. Sonda bağlantı kaldırılır. Giriş W2–W4 testlerindeki sabit hesapla.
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

type Dongu = {
  cardId: string; cardName: string; isVirtual: boolean; hasStatement: boolean; availableLimit: number | null; limitSource: string | null;
  remainingDebt: number; minPayment: number | null; remainingMinPayment: number; daysUntilDue: number | null; overdue: boolean;
};
type Oneri = { recommended: { cardId: string; cardName: string; interestFreeDays: number; availableLimit: number; limitSource: string } | null; explanation: string };
type Plan = { remainingDebt: number; remainingMinPayment: number; status: string };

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

test("gerçek backend: kart yüzü, ekstre ve öneri API ile aynı (Deniz)", async ({ page, context, baseURL }) => {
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

  await page.goto("/banka");
  await page.locator('[data-banka="9002"]').getByRole("button", { name: /Bağla|Baştan başla/ }).click();
  await page.waitForURL(/\/banka\/(kimlik\/9002|onay)$/);
  if (page.url().includes("/kimlik/")) {
    await page.getByLabel("T.C. kimlik no").fill(TCKN);
    await page.getByRole("button", { name: "Bankada onaya git" }).click();
  }
  await page.waitForURL(/\/banka\/onay$/);
  try {
    await denetle(page, context);
  } finally {
    await kaldir(page, "test sonu");
  }
  expect((await al<{ rizaDrm: string }[]>(page, "/consents")).filter((c) => ["B", "Y", "K"].includes(c.rizaDrm))).toEqual([]);
});

async function denetle(page: Page, context: BrowserContext) {
  const uygulama = await context.newPage();
  await uygulama.goto(`${MOCK}/banka-uygulamasi?hhsKod=9002`);
  await uygulama.getByLabel("T.C. Kimlik No").fill(TCKN);
  await uygulama.getByLabel("Şifre").fill(MOCK_SIFRE);
  await uygulama.getByRole("button", { name: "Giriş" }).click();
  await uygulama.getByRole("button", { name: "Onayla" }).first().click();
  await expect(uygulama.getByText("Onay verildi.")).toBeVisible();
  await uygulama.close();
  await page.waitForURL(/\/banka\/esitleme\/9002$/, { timeout: 30_000 });
  await expect(page.getByRole("heading", { name: "Hareketlerin geldi" })).toBeVisible({ timeout: 300_000 });
  log("9002: ilk yükleme bitti");

  const donguler = (await al<Dongu[]>(page, "/cards/cycles")).filter((d) => !d.isVirtual);
  expect(donguler.length, "Deniz'in en az bir kredi kartı").toBeGreaterThan(0);
  await page.goto("/kartlar");
  for (const d of donguler) {
    log(`${d.cardName}: limit ${d.availableLimit} (${d.limitSource}), kalan borç ${d.remainingDebt}, asgari ${d.minPayment}, ${d.daysUntilDue} gün, gecikme ${d.overdue}`);
    const yuz = page.locator(`[data-kart="${d.cardId}"]`);
    if (d.availableLimit === null) await expect(yuz).toContainText("Limit bilinmiyor");
    else await expect(yuz.locator("[data-limit]")).toHaveText(tutar(d.availableLimit));
    if (d.remainingDebt > 0) await expect(yuz.locator("[data-borc]")).toContainText(`Kalan borç ${tutar(d.remainingDebt)}`);
    if (d.hasStatement) {
      const o = page.locator(`[data-ozet="${d.cardId}"]`);
      await expect(o.locator("[data-kalan]")).toHaveText(tutar(d.remainingDebt));
      await expect(o.locator("[data-asgari]")).toHaveText(tutar(d.minPayment));
    }
  }

  // Öneri: ekran ↔ API aynı istek.
  const istek = { amount: 6000, installments: null, date: null };
  const r = await page.request.post("/api/cards/recommend", { data: istek, headers: koken(page) });
  expect(r.status()).toBe(200);
  const oneri = (await r.json()) as Oneri;
  log(`öneri 6.000 TL tek çekim: ${oneri.recommended ? `${oneri.recommended.cardName}, ${oneri.recommended.interestFreeDays} gün` : oneri.explanation}`);
  await page.locator("[data-oneri]").getByLabel("Tutar").fill("6.000");
  if (oneri.recommended) {
    await expect(page.locator("[data-onerilen]")).toContainText(`${oneri.recommended.cardName}, ${oneri.recommended.interestFreeDays} gün faizsiz`);
    // Önerinin limiti cycles ile aynı kaynaktan (CardStates).
    const d = donguler.find((x) => x.cardId === oneri.recommended!.cardId)!;
    expect([oneri.recommended.availableLimit, oneri.recommended.limitSource]).toEqual([d.availableLimit, d.limitSource]);
  } else await expect(page.locator("[data-oneri-yok]")).toHaveText(oneri.explanation);

  // Ekstre ekranı: plan ↔ ekran, plan ↔ cycles.
  const ilk = donguler.find((d) => d.hasStatement);
  if (ilk) {
    const p = await al<Plan>(page, `/cards/${ilk.cardId}/payment-plan`);
    log(`${ilk.cardName} ödeme planı: ${p.status}, kalan ${p.remainingDebt}`);
    expect([p.remainingDebt, p.remainingMinPayment]).toEqual([ilk.remainingDebt, ilk.remainingMinPayment]);
    await page.locator(`[data-ozet="${ilk.cardId}"]`).getByRole("link", { name: "Ödeme seçenekleri" }).click();
    await expect(page.getByRole("heading", { level: 1 })).toHaveText(`${ilk.cardName} ekstresi`);
    if (p.remainingDebt !== 0) await expect(page.locator("[data-kalan-borc]")).toHaveText(tutar(p.remainingDebt));
    await expect(page.locator("[data-hal]")).toHaveAttribute("data-hal", p.status);
    await expect(page.getByRole("link", { name: "Kart hareketleri" })).toHaveAttribute("href", `/hareketler?kart=${ilk.cardId}`);
  }
}
