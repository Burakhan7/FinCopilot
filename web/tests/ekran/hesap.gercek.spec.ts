import { type BrowserContext, type Page, expect, test } from "@playwright/test";

/**
 * Gerçek geliştirme ortamıyla Hesap ve D23 (GERCEK_BACKEND=1; web 3000 → Api 8080 → Mock HHS 8090), yalnız Deniz Arslan
 * (Mock, TCKN 10000000528): 9002 (Ege Bank) uygulamadan onayla bağlanır, bir hareketin kategorisi elle değiştirilir.
 * Hesap'tan "İzni yenile": hareket sayısı, hesap/kart kimlikleri ve düzeltme aynı kalır, eski izin I/01. Sonra
 * "Bağlantıyı kaldır", kapanan listeden "Yeniden bağla": geçmiş geri gelir (aynı kimlikler, çift yok). Sonda kaldırılır.
 */
const TELEFON = "0500 000 05 28";
const AD = "Deniz Arslan Test";
const PIN = "482915";
const KOD = "123456";
const TCKN = "10000000528";
const MOCK = "http://localhost:8090";
const MOCK_SIFRE = "Test1234";
const BANKA = "9002";

const bas = Date.now();
const log = (m: string) => console.log(`[${((Date.now() - bas) / 1000).toFixed(1).padStart(6)} sn] ${m}`);

type Riza = { id: string; hhsKod: string; rizaDrm: string; rizaIptDtyKod: string | null; erisimIzniSonTrh: string | null; lastSync: { kind: string; status: string } | null };
type Hareket = { kind: string; id: string; title: string; direction: string; occurredAt: string; isTransfer: boolean; category: { id: number; slug: string; name: string } | null; categorySource: string | null };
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

async function kaldir(page: Page, neden: string) {
  for (const c of (await al<Riza[]>(page, "/consents")).filter((x) => ["B", "Y", "K"].includes(x.rizaDrm))) {
    const r = await page.request.delete(`/api/consents/${c.id}`, { headers: koken(page) });
    log(`${neden}: bağlantı ${c.hhsKod} (${c.rizaDrm}) kaldırıldı → ${r.status()}`);
    expect(r.status()).toBeLessThan(300);
  }
}

async function hepsi(page: Page): Promise<Hareket[]> {
  const o: Hareket[] = [];
  let imlec: string | null = null;
  do {
    const s: { items: Hareket[]; nextCursor: string | null } = await al(page, `/transactions?limit=200${imlec ? `&cursor=${encodeURIComponent(imlec)}` : ""}`);
    o.push(...s.items);
    imlec = s.nextCursor;
  } while (imlec);
  return o;
}

/** Banka uygulamasında (ayrık GKD) bekleyen onayı ver. */
async function bankaUygulamasindaOnayla(context: BrowserContext) {
  const u = await context.newPage();
  await u.goto(`${MOCK}/banka-uygulamasi?hhsKod=${BANKA}`);
  await u.getByLabel("T.C. Kimlik No").fill(TCKN);
  await u.getByLabel("Şifre").fill(MOCK_SIFRE);
  await u.getByRole("button", { name: "Giriş" }).click();
  await u.getByRole("button", { name: "Onayla" }).first().click();
  await expect(u.getByText("Onay verildi.")).toBeVisible();
  await u.close();
}

/** Bağlı iznin ilk yüklemesi bitene ve kategorizasyon durulana kadar (liste iki ölçümde aynı). */
async function yuklemeBitsin(page: Page) {
  await expect
    .poll(async () => (await al<Riza[]>(page, "/consents")).find((c) => c.hhsKod === BANKA && c.rizaDrm === "K")?.lastSync?.status, { timeout: 300_000, intervals: [3_000] })
    .toBe("succeeded");
  let onceki = "";
  for (let i = 0; i < 40; i++) {
    const s = JSON.stringify((await hepsi(page)).map((h) => [h.id, h.category?.id ?? null]));
    if (s === onceki) break;
    onceki = s;
    await page.waitForTimeout(5_000);
  }
}

/** Ölçüm: hareket kimlikleri (sıralı), hesap ve kart kimlikleri, düzeltilen hareketin kategorisi. */
async function olc(page: Page, duzeltilen?: Hareket) {
  const h = await hepsi(page);
  const hesaplar = (await al<{ id: string; hhsKod: string }[]>(page, "/accounts")).filter((x) => x.hhsKod === BANKA).map((x) => x.id).sort();
  const kartlar = (await al<{ id: string; hhsKod: string }[]>(page, "/cards")).filter((x) => x.hhsKod === BANKA).map((x) => x.id).sort();
  const d = duzeltilen ? await al<Hareket>(page, `/transactions/${duzeltilen.kind}/${duzeltilen.id}`) : null;
  return { an: new Date().toISOString(), satirlar: h, sayi: h.length, hesaplar, kartlar, duzeltme: d ? [d.category?.id, d.categorySource] : null };
}

test("gerçek backend: Hesap'tan izin yenile, kaldır, yeniden bağla; geçmiş ve düzeltme korunur (Deniz)", async ({ page, context, baseURL }) => {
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
    await denetle(page, context);
  } finally {
    await kaldir(page, "test sonu");
  }
  expect((await al<Riza[]>(page, "/consents")).filter((c) => ["B", "Y", "K"].includes(c.rizaDrm))).toEqual([]);
});

async function denetle(page: Page, context: BrowserContext) {
  // 1) Bağla (ilk kez ya da önceki çalıştırmadan kaldırılmış: D23 yeniden bağlama).
  await page.goto("/banka");
  await page.locator(`[data-banka="${BANKA}"]`).getByRole("button", { name: /Bağla|Baştan başla/ }).click();
  await page.waitForURL(/\/banka\/(kimlik\/9002|onay)$/);
  if (page.url().includes("/kimlik/")) {
    await page.getByLabel("T.C. kimlik no").fill(TCKN);
    await page.getByRole("button", { name: "Bankada onaya git" }).click();
  }
  await page.waitForURL(/\/banka\/onay$/);
  await bankaUygulamasindaOnayla(context);
  await page.waitForURL(/\/banka\/esitleme\/9002$/, { timeout: 30_000 });
  await yuklemeBitsin(page);
  const ilkRiza = (await al<Riza[]>(page, "/consents")).find((c) => c.hhsKod === BANKA && c.rizaDrm === "K")!;

  // 2) Bir hareketin kategorisi elle (yalnız bu hareket).
  const satirlar = await hepsi(page);
  const aday = satirlar.find((h) => h.direction === "B" && !h.isTransfer && h.category && h.categorySource !== "user")!;
  expect(aday, "kategorili bir harcama").toBeTruthy();
  const katalog = await al<Kategori[]>(page, "/categories");
  const gider = katalog.flatMap((k) => [k, ...k.children]).filter((k) => !k.isIncome && !k.isTransfer && k.id !== aday.category!.id);
  const hedef = gider.find((k) => k.slug === "eglence") ?? gider[0]!;
  const put = await page.request.put(`/api/transactions/${aday.kind}/${aday.id}/category`, { headers: koken(page), data: { categoryId: hedef.id, applyToMerchant: false } });
  expect(put.status()).toBe(200);
  log(`düzeltme: ${aday.title} ${aday.category!.slug} → ${hedef.slug}`);
  const once = await olc(page, aday);
  log(`yenilemeden önce: ${once.sayi} hareket, ${once.hesaplar.length} hesap, ${once.kartlar.length} kart, düzeltme ${JSON.stringify(once.duzeltme)}`);
  expect(once.duzeltme).toEqual([hedef.id, "user"]);

  // 3) Hesap → bankanın ayrıntısı → İzni yenile (banka uygulamasında onay) → Hesap'ta yenilendi.
  await page.goto("/hesap");
  await page.locator(`[data-bankalar] [data-banka="${BANKA}"]`).getByRole("button", { name: /ayrıntısı/ }).click();
  await page.locator("dialog[open] [data-yenile-ayrinti]").click();
  await page.waitForURL(/\/banka\/onay$/);
  const bekleyen = await al<Riza[]>(page, "/consents");
  expect(bekleyen.find((c) => c.id === ilkRiza.id)?.rizaDrm, "onaya kadar eski izin bağlı").toBe("K");
  await bankaUygulamasindaOnayla(context);
  await page.waitForURL(/\/hesap\?banka=9002&yenileme=tamam$/, { timeout: 30_000 });
  await expect(page.locator("dialog[open] [data-yenileme-mesaji]")).toContainText("tarihine kadar yenilendi");
  const sonra = await al<Riza[]>(page, "/consents");
  const eski = sonra.find((c) => c.id === ilkRiza.id)!;
  const yeni = sonra.find((c) => c.hhsKod === BANKA && c.rizaDrm === "K")!;
  log(`yenileme: eski ${eski.rizaDrm}/${eski.rizaIptDtyKod}, yeni ${yeni.id.slice(0, 8)} K, bitiş ${yeni.erisimIzniSonTrh}`);
  expect([eski.rizaDrm, eski.rizaIptDtyKod]).toEqual(["I", "01"]);
  await yuklemeBitsin(page);
  const yenilenince = await olc(page, aday);
  log(`yenilemeden sonra: ${yenilenince.sayi} hareket, düzeltme ${JSON.stringify(yenilenince.duzeltme)}`);
  korundu(once, yenilenince, "yenileme");

  // 4) Bağlantıyı kaldır (Hesap'tan) → kapanan listeden yeniden bağla → geçmiş geri gelir.
  await page.keyboard.press("Escape");
  await page.locator(`[data-bankalar] [data-banka="${BANKA}"]`).getByRole("button", { name: /ayrıntısı/ }).click();
  await page.locator("dialog[open] [data-kaldir]").click();
  await page.locator("dialog[open] [data-kaldir-onay]").click();
  await expect(page.locator("[data-bankalar] [data-bildirim]")).toContainText("bağlantısı kaldırıldı");
  const kaldirilinca = await olc(page);
  log(`kaldırınca: ${kaldirilinca.sayi} hareket, ${kaldirilinca.hesaplar.length} hesap, ${kaldirilinca.kartlar.length} kart görünüyor`);
  await page.locator("[data-kapali] summary").click();
  await page.locator(`[data-kapali] [data-banka="${BANKA}"]`).getByRole("button", { name: "Yeniden bağla" }).click();
  await page.waitForURL(/\/banka\/onay$/);
  await bankaUygulamasindaOnayla(context);
  await page.waitForURL(/\/banka\/esitleme\/9002$/, { timeout: 30_000 });
  await yuklemeBitsin(page);
  const yenidenBaglaninca = await olc(page, aday);
  log(`yeniden bağlanınca: ${yenidenBaglaninca.sayi} hareket, düzeltme ${JSON.stringify(yenidenBaglaninca.duzeltme)}`);
  korundu(once, yenidenBaglaninca, "yeniden bağlama");
}

type Olcum = Awaited<ReturnType<typeof olc>>;

/**
 * Geçmiş korunur: önceki her hareket aynı kimlikle duruyor, hesap/kart kimlikleri ve düzeltme aynı. Fazlası yalnız
 * ölçümden sonra bankaya düşen yeni hareketler olabilir (Mock'a gün içinde eklenir, D17); aynı hareket iki kez yok.
 */
function korundu(o: Olcum, s: Olcum, ad: string) {
  const anahtar = (h: Hareket) => `${h.kind}:${h.id}`;
  const sonraki = new Set(s.satirlar.map(anahtar));
  const kayip = o.satirlar.filter((h) => !sonraki.has(anahtar(h)));
  const onceki = new Set(o.satirlar.map(anahtar));
  const fazla = s.satirlar.filter((h) => !onceki.has(anahtar(h)));
  log(`${ad}: kayıp ${kayip.length}, yeni ${fazla.length}${fazla.length ? ` (${fazla.map((h) => `${h.title} ${h.occurredAt}`).join("; ")})` : ""}`);
  expect(kayip, `${ad}: kaybolan hareket`).toEqual([]);
  for (const h of fazla) expect(Date.parse(h.occurredAt), `${ad}: eski tarihli yeni satır (çift?) ${h.title}`).toBeGreaterThan(Date.parse(o.an) - 3_600_000);
  const cift = s.satirlar.map((h) => `${h.title}|${h.occurredAt}|${h.direction}|${h.kind}`);
  expect(cift.length - new Set(cift).size, `${ad}: aynı hareket iki kez`).toBeLessThanOrEqual(o.satirlar.length - new Set(o.satirlar.map((h) => `${h.title}|${h.occurredAt}|${h.direction}|${h.kind}`)).size);
  expect([s.hesaplar, s.kartlar, s.duzeltme], `${ad}: hesap/kart kimlikleri ve düzeltme`).toEqual([o.hesaplar, o.kartlar, o.duzeltme]);
}
