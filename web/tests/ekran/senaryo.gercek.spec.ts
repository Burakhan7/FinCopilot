import { type BrowserContext, type Page, expect, test } from "@playwright/test";

/**
 * W9 baştan sona senaryo, gerçek geliştirme ortamıyla (GERCEK_BACKEND=1; web 3000 → Api 8080 → Mock HHS 8090), yalnız
 * Deniz Arslan (Mock, TCKN 10000000528): giriş (kayıt yoksa kayıt) → 9001 (Anadolu, vadesiz TL) ve 9002 (Ege, Gold Kart) bağla →
 * Bugün → hareketin kategorisini düzelt → kart önerisi → harcama denemesi → düzenli ödeme ekle → izni yenile →
 * bağlantıyı kaldır → çıkış. Hepsi ekrandan; API yalnız ölçüm ve temizlik için. Konsolda hata yok.
 */
test.describe.configure({ timeout: 900_000 });

const TELEFON = "0500 000 05 28";
const AD = "Deniz Arslan Test";
const PIN = "482915";
const KOD = "123456";
const TCKN = "10000000528";
const MOCK = "http://localhost:8090";
const MOCK_SIFRE = "Test1234";
const BANKA = "9002";
const VADESIZ_BANKA = "9001";
const KALEM = "W9 senaryo gideri";

const bas = Date.now();
const log = (m: string) => console.log(`[${((Date.now() - bas) / 1000).toFixed(1).padStart(6)} sn] ${m}`);

type Riza = { id: string; hhsKod: string; rizaDrm: string; rizaIptDtyKod: string | null; lastSync: { kind: string; status: string } | null };
type Hareket = { kind: string; id: string; title: string; direction: string; isTransfer: boolean; category: { id: number; slug: string; name: string } | null; categorySource: string | null };
type Kategori = { id: number; slug: string; name: string; isIncome: boolean; isTransfer: boolean; children: Kategori[] };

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

async function temizle(page: Page, neden: string, o: { baglantilar?: boolean } = {}) {
  for (const k of (await al<{ id: string; name: string; status: string }[]>(page, "/recurring?includeRejected=true")).filter((x) => x.name === KALEM)) {
    const r = await page.request.delete(`/api/recurring/${k.id}`, { headers: koken(page) });
    log(`${neden}: elle eklenen kalem silindi → ${r.status()}`);
    expect(r.status()).toBeLessThan(300);
  }
  if (o.baglantilar === false) return;
  for (const c of (await al<Riza[]>(page, "/consents")).filter((x) => ["B", "Y", "K"].includes(x.rizaDrm))) {
    const r = await page.request.delete(`/api/consents/${c.id}`, { headers: koken(page) });
    log(`${neden}: bağlantı ${c.hhsKod} (${c.rizaDrm}) kaldırıldı → ${r.status()}`);
  }
}

async function bankaUygulamasindaOnayla(context: BrowserContext, banka = BANKA) {
  const u = await context.newPage();
  await u.goto(`${MOCK}/banka-uygulamasi?hhsKod=${banka}`);
  await u.getByLabel("T.C. Kimlik No").fill(TCKN);
  await u.getByLabel("Şifre").fill(MOCK_SIFRE);
  await u.getByRole("button", { name: "Giriş" }).click();
  await u.getByRole("button", { name: "Onayla" }).first().click();
  await expect(u.getByText("Onay verildi.")).toBeVisible();
  await u.close();
}

/** Bağlı iznin eşitlemesi bitene ve kategorizasyon durulana kadar. */
async function yuklemeBitsin(page: Page, banka = BANKA) {
  await expect
    .poll(async () => (await al<Riza[]>(page, "/consents")).find((c) => c.hhsKod === banka && c.rizaDrm === "K")?.lastSync?.status, { timeout: 300_000, intervals: [3_000] })
    .toBe("succeeded");
  let onceki = "";
  for (let i = 0; i < 40; i++) {
    const s = JSON.stringify((await al<{ items: Hareket[] }>(page, "/transactions?limit=200")).items.map((h) => [h.id, h.category?.id ?? null]));
    if (s === onceki) break;
    onceki = s;
    await page.waitForTimeout(5_000);
  }
}

test("gerçek backend: baştan sona senaryo, konsolda hata yok (Deniz)", async ({ page, context, baseURL }) => {
  const hatalar: string[] = [];
  page.on("console", (m) => void (m.type() === "error" && hatalar.push(m.text())));
  page.on("pageerror", (e) => hatalar.push(e.message));
  expect((await page.request.get("/api/health")).status(), "Api'ye ulaşılamıyor (dev-baslat.ps1 açık mı?)").toBe(200);

  // 1. Giriş (önceki çalıştırmalardan kayıtlıysa PIN; değilse kayıt)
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
    hatalar.length = 0;
    await page.waitForTimeout(61_000);
  }
  await page.getByLabel("Doğrulama kodu (6 hane)").fill(KOD);
  await page.waitForURL(/\/giris\/(kayit|pin)$/);
  if (page.url().endsWith("/kayit")) {
    log("kayıt");
    await page.getByLabel("Adın").fill(AD);
    await page.getByLabel("PIN", { exact: true }).fill(PIN);
    await page.getByLabel("PIN tekrar").fill(PIN);
    await page.getByRole("button", { name: "Devam et" }).click();
    await page.waitForURL(/\/banka\?ilk=1$/);
  } else {
    log("kayıtlı: PIN ile giriş");
    await tuslaGir(page, PIN);
    await page.waitForURL(new URL("/", baseURL).href);
  }
  await temizle(page, "önceki çalıştırmadan kalan");

  try {
    await senaryo(page, context);
  } catch (e) {
    await temizle(page, "hata sonrası").catch(() => undefined);
    throw e;
  }
  expect(hatalar, "konsol hataları").toEqual([]);
});

async function senaryo(page: Page, context: BrowserContext) {
  // 2. Banka bağla → ilk eşitleme → Bugün. Deniz'in vadesiz TL hesabı Anadolu'da (9001), kartı Ege'de (9002): ikisi de.
  for (const banka of [VADESIZ_BANKA, BANKA]) {
    await page.goto("/banka");
    await page.locator(`[data-banka="${banka}"]`).getByRole("button", { name: /Bağla|Baştan başla/ }).click();
    await page.waitForURL(/\/banka\/(kimlik\/\d{4}|onay)$/);
    if (page.url().includes("/kimlik/")) {
      await page.getByLabel("T.C. kimlik no").fill(TCKN);
      await page.getByRole("button", { name: "Bankada onaya git" }).click();
    }
    await page.waitForURL(/\/banka\/onay$/);
    await bankaUygulamasindaOnayla(context, banka);
    await page.waitForURL(new RegExp(`/banka/esitleme/${banka}$`), { timeout: 30_000 });
    await yuklemeBitsin(page, banka);
    log(`${banka} bağlandı, ilk eşitleme bitti`);
  }
  await page.getByRole("link", { name: "Bugün'e geç" }).click();
  await page.waitForURL((u) => u.pathname === "/");
  await expect(page.getByRole("heading", { level: 1 })).toBeVisible();
  await expect(page.locator("main [data-bolum-hatasi], main [data-hata]")).toHaveCount(0);
  log(`Bugün: ${(await page.locator("main").innerText()).split("\n").slice(0, 3).join(" | ")}`);

  // 3. Hareketin kategorisini düzelt (yalnız bu hareket)
  const aday = (await al<{ items: Hareket[] }>(page, "/transactions?limit=200")).items.find(
    (h) => h.direction === "B" && !h.isTransfer && h.category && h.categorySource !== "user",
  )!;
  expect(aday, "kategorili bir harcama").toBeTruthy();
  const katalog = await al<Kategori[]>(page, "/categories");
  const gider = katalog.flatMap((k) => [k, ...k.children]).filter((k) => !k.isIncome && !k.isTransfer && k.id !== aday.category!.id);
  const hedef = gider.find((k) => k.slug === "eglence") ?? gider[0]!;
  await page.getByRole("navigation").getByRole("link", { name: "Hareketler" }).click();
  await page.getByRole("table", { name: "Hareketler" }).waitFor();
  await page.goto(`/hareketler/${aday.kind}/${aday.id}`);
  const pencere = page.getByRole("dialog");
  await pencere.getByRole("link", { name: /Değiştir/ }).click();
  await pencere.getByRole("radio", { name: hedef.name, exact: true }).check();
  await pencere.getByRole("button", { name: "Kategoriyi kaydet" }).click();
  await expect(pencere).toContainText("Kaydedildi.", { timeout: 15_000 });
  const d = await al<Hareket>(page, `/transactions/${aday.kind}/${aday.id}`);
  expect([d.category?.id, d.categorySource]).toEqual([hedef.id, "user"]);
  log(`kategori: ${aday.title} ${aday.category!.slug} → ${hedef.slug}`);
  await page.keyboard.press("Escape");
  await page.keyboard.press("Escape");

  // 4. Kart önerisi
  await page.getByRole("navigation").getByRole("link", { name: "Kartlar" }).click();
  const oneri = page.locator("[data-oneri]");
  await oneri.getByLabel("Tutar").fill("1.000");
  await expect(oneri.locator("[data-oneri-yanit], [data-oneri-yok]").first()).toBeVisible({ timeout: 15_000 });
  log(`kart önerisi: ${(await oneri.locator("[data-oneri-yanit], [data-oneri-yok]").first().innerText()).split("\n").slice(0, 2).join(" | ")}`);

  // 5. Harcama denemesi
  await page.getByRole("navigation").getByRole("link", { name: "Plan" }).click();
  const sim = page.locator("[data-simulasyon]");
  await sim.getByLabel("Tutar").fill("5.000");
  await sim.getByRole("button", { name: "Dene" }).click();
  await expect(sim.locator("[data-cevap]")).toBeVisible({ timeout: 15_000 });
  log(`harcama denemesi: ${await sim.locator("[data-cevap]").getAttribute("data-cevap")} — ${(await sim.locator("[data-cevap]").innerText()).split("\n")[0]}`);

  // 6. Düzenli ödeme ekle
  await page.getByRole("navigation").getByRole("link", { name: "Takvim" }).click();
  const duzenli = page.locator("[data-duzenli-bolumu]");
  await duzenli.locator("[data-ekle]").click();
  const ekle = page.locator("dialog[open]");
  await ekle.getByLabel("Ad", { exact: true }).fill(KALEM);
  await ekle.getByLabel("Tür").selectOption("bill");
  await ekle.getByLabel("Tutar").fill("100");
  await ekle.getByLabel("Sıklık").selectOption("30");
  await ekle.getByLabel("Sonraki tarih").fill(new Date(Date.now() + 20 * 86_400_000).toLocaleDateString("sv-SE", { timeZone: "Europe/Istanbul" }));
  await ekle.locator("[data-ekle-kaydet]").click();
  await expect(page.locator("dialog[open]")).toHaveCount(0, { timeout: 15_000 });
  await expect(duzenli.locator('[data-grup="gider"]')).toContainText(KALEM);
  log("düzenli ödeme eklendi");

  // 7. İzni yenile (banka uygulamasında onay)
  await page.getByRole("navigation").getByRole("link", { name: "Hesap" }).click();
  const ilk = (await al<Riza[]>(page, "/consents")).find((c) => c.hhsKod === BANKA && c.rizaDrm === "K")!;
  await page.locator(`[data-bankalar] [data-banka="${BANKA}"]`).getByRole("button", { name: /ayrıntısı/ }).click();
  await page.locator("dialog[open] [data-yenile-ayrinti]").click();
  await page.waitForURL(/\/banka\/onay$/);
  await bankaUygulamasindaOnayla(context);
  await page.waitForURL(/\/hesap\?banka=9002&yenileme=tamam$/, { timeout: 30_000 });
  await expect(page.locator("dialog[open] [data-yenileme-mesaji]")).toContainText("tarihine kadar yenilendi");
  const eski = (await al<Riza[]>(page, "/consents")).find((c) => c.id === ilk.id)!;
  expect([eski.rizaDrm, eski.rizaIptDtyKod]).toEqual(["I", "01"]);
  await yuklemeBitsin(page);
  log("izin yenilendi, eski izin I/01");

  // 8. Temizlik: elle eklenen kalem silinir, bağlantı Hesap'tan kaldırılır → çıkış
  await temizle(page, "test sonu", { baglantilar: false });
  await page.reload();
  await page.locator("dialog[open] [data-kaldir]").click();
  await page.locator("dialog[open] [data-kaldir-onay]").click();
  await expect(page.locator("[data-bankalar] [data-bildirim]")).toContainText("bağlantısı kaldırıldı");
  await page.locator(`[data-bankalar] [data-banka="${VADESIZ_BANKA}"]`).getByRole("button", { name: /ayrıntısı/ }).click();
  await page.locator("dialog[open] [data-kaldir]").click();
  await page.locator("dialog[open] [data-kaldir-onay]").click();
  await expect.poll(async () => (await al<Riza[]>(page, "/consents")).filter((c) => ["B", "Y", "K"].includes(c.rizaDrm)).length).toBe(0);
  expect((await al<Riza[]>(page, "/consents")).filter((c) => ["B", "Y", "K"].includes(c.rizaDrm))).toEqual([]);
  log("bağlantı kaldırıldı");
  await page.getByRole("button", { name: "Çıkış yap" }).click();
  await page.getByRole("dialog").getByRole("button", { name: "Çıkış yap" }).click();
  await page.waitForURL(/\/giris$/);
  log("çıkış");
}
