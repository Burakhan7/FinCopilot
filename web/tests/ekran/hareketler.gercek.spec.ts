import { type BrowserContext, type Page, expect, test } from "@playwright/test";
import { donemAraligi } from "../../src/lib/hareketler";

/**
 * Gerçek geliştirme ortamıyla Hareketler (GERCEK_BACKEND=1; web 3000 → Api 8080 → Mock HHS 8090), yalnız Deniz Arslan
 * (Mock, TCKN 10000000528): kartının olduğu 9002 (Ege Bank, Gold Kart) uygulamadan onayla bağlanır, ilk yükleme ve kategorizasyon biter. Bir hareketin
 * kategorisi tek başına değiştirilir; bir işyerinin bütün hareketleri "hepsine uygula" ile değiştirilir, kural
 * /category-rules'ta görülür, dağılım değişir; kural silinir, bağlantı kaldırılır. Giriş W2/W3 testindeki sabit hesapla.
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

type Hareket = {
  kind: string; id: string; title: string; merchantName: string | null; direction: string; isTransfer: boolean; isRefund: boolean;
  isProvisional: boolean; occurredAt: string; spendingAmount: number | null; category: { id: number; slug: string; name: string } | null;
  categorySource: string | null;
};
type Kural = { id: string; keyType: string; label: string; direction: string; category: { slug: string; name: string }; rows: number };
type Dagilim = { total: number; groups: { key: string; name: string; amount: number }[] };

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

async function kurallariSil(page: Page, neden: string) {
  for (const k of await al<Kural[]>(page, "/category-rules")) {
    const r = await page.request.delete(`/api/category-rules/${k.id}`, { headers: koken(page) });
    log(`${neden}: kural "${k.label}" → ${k.category.slug} silindi → ${r.status()} ${await r.text()}`);
    expect(r.status()).toBe(200);
  }
}

/** Tüm hareketler (imleçle). */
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

test("gerçek backend: kategori düzeltme, hepsine uygula kuralı, dağılım (Deniz)", async ({ page, context, baseURL }) => {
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
  await kurallariSil(page, "önceki çalıştırmadan kalan");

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
    await kurallariSil(page, "test sonu");
    await kaldir(page, "test sonu");
  }
  expect(await al<Kural[]>(page, "/category-rules")).toEqual([]);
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
  // Kategorizasyon senkrondan sonra ayrı işte: liste iki ölçümde aynı olana kadar.
  let onceki = "";
  for (let i = 0; i < 40; i++) {
    const s = JSON.stringify((await hepsi(page)).map((h) => [h.id, h.category?.id ?? null]));
    if (s === onceki) break;
    onceki = s;
    await page.waitForTimeout(5_000);
  }
  const satirlar = await hepsi(page);
  const bugun = new Intl.DateTimeFormat("en-CA", { timeZone: "Europe/Istanbul" }).format(new Date());
  const yil = donemAraligi("yil", bugun);
  log(`${satirlar.length} hareket; kategorisiz ${satirlar.filter((h) => !h.category).length}`);

  // Aday: harcama (B), transfer/iade/provizyon değil, kategorili, kullanıcı değiştirmemiş, işyeri adı olan.
  const uygun = (h: Hareket) =>
    h.direction === "B" && !h.isTransfer && !h.isRefund && !h.isProvisional && h.category && h.categorySource !== "user" && h.merchantName && h.spendingAmount;
  const isyerleri = new Map<string, Hareket[]>();
  for (const h of satirlar.filter(uygun)) isyerleri.set(h.merchantName!, [...(isyerleri.get(h.merchantName!) ?? []), h]);
  const coklu = [...isyerleri.values()].filter((x) => x.length >= 3).sort((a, b) => b.length - a.length);
  expect(coklu.length, "en az iki işyerinde 3+ harcama").toBeGreaterThanOrEqual(2);
  const tekIsyeri = coklu[1]!;
  const kuralIsyeri = coklu[0]!;
  const hedefKategori = (h: Hareket) => (h.category!.slug === "eglence" ? "Seyahat" : "Eğlence");

  // 1) Yalnız bu hareket
  const tek = tekIsyeri[0]!;
  const tekYeni = hedefKategori(tek);
  log(`tek düzeltme: ${tek.title} (${tek.category!.slug}) → ${tekYeni}`);
  await page.goto("/hareketler");
  await page.getByRole("searchbox", { name: /Hareketlerde ara/ }).fill(tek.merchantName!);
  const tekSatir = page.locator(`a[href^="/hareketler/${tek.kind}/${tek.id}"]`);
  await tekSatir.waitFor({ timeout: 15_000 });
  await tekSatir.click();
  const p = page.getByRole("dialog");
  await p.getByRole("link", { name: /Değiştir/ }).click();
  await p.getByRole("radio", { name: tekYeni }).check();
  await p.getByRole("button", { name: "Kategoriyi kaydet" }).click();
  await expect(p).toContainText("Kaydedildi.");
  const tekSonra = await al<Hareket>(page, `/transactions/${tek.kind}/${tek.id}`);
  expect([tekSonra.category?.name, tekSonra.categorySource]).toEqual([tekYeni, "user"]);
  for (const diger of tekIsyeri.slice(1))
    expect((await al<Hareket>(page, `/transactions/${diger.kind}/${diger.id}`)).category?.slug, "öteki satırlar değişmez").toBe(diger.category!.slug);
  expect(await al<Kural[]>(page, "/category-rules")).toEqual([]);
  await page.keyboard.press("Escape");

  // 2) Hepsine uygula: kural, N hareket daha, dağılım
  const ilk = kuralIsyeri[0]!;
  const yeni = hedefKategori(ilk);
  const oncekiDagilim = await al<Dagilim>(page, `/spending/breakdown?groupBy=category&from=${yil.bas}&to=${yil.bit}`);
  log(`kural: ${ilk.merchantName} (${kuralIsyeri.length} satır, ${ilk.category!.slug}) → ${yeni}`);
  await page.getByRole("searchbox", { name: /Hareketlerde ara/ }).fill(ilk.merchantName!);
  const satir = page.locator(`a[href^="/hareketler/${ilk.kind}/${ilk.id}"]`);
  await satir.waitFor({ timeout: 15_000 });
  await satir.click();
  await p.getByRole("link", { name: /Değiştir/ }).click();
  await p.getByRole("radio", { name: yeni }).check();
  const yanit = page.waitForResponse((r) => r.request().method() === "PUT" && r.url().includes(`/transactions/${ilk.kind}/${ilk.id}/category`));
  await p.getByRole("checkbox", { name: "Bu işyerinin hepsine uygula" }).check();
  await p.getByRole("button", { name: "Kategoriyi kaydet" }).click();
  const sonuc = (await (await yanit).json()) as { updated: number; ruleId: string };
  log(`PUT → ${JSON.stringify(sonuc)}`);
  expect(sonuc.updated).toBeGreaterThan(0);
  await expect(p).toContainText(`Kaydedildi, ${sonuc.updated} hareket daha güncellendi.`);
  await page.keyboard.press("Escape");
  await expect(page.getByRole("status").filter({ hasText: `${sonuc.updated} hareket daha güncellendi` })).toBeVisible();

  const kurallar = await al<Kural[]>(page, "/category-rules");
  log(`/category-rules: ${JSON.stringify(kurallar)}`);
  expect(kurallar).toHaveLength(1);
  expect(kurallar[0]!.id).toBe(sonuc.ruleId);
  expect(kurallar[0]!.category.name).toBe(yeni);
  for (const h of kuralIsyeri) expect((await al<Hareket>(page, `/transactions/${h.kind}/${h.id}`)).category?.name).toBe(yeni);

  // Dağılım: yeni kategorinin payı arttı, eskisininki azaldı (tutarlar backend'den).
  const sonra = await al<Dagilim>(page, `/spending/breakdown?groupBy=category&from=${yil.bas}&to=${yil.bit}`);
  const tutar = (d: Dagilim, slug: string) => d.groups.find((g) => g.key === slug)?.amount ?? 0;
  const yeniSlug = yeni === "Eğlence" ? "eglence" : "seyahat";
  log(`dağılım ${yeniSlug}: ${tutar(oncekiDagilim, yeniSlug)} → ${tutar(sonra, yeniSlug)}; ${ilk.category!.slug}: ${tutar(oncekiDagilim, ilk.category!.slug)} → ${tutar(sonra, ilk.category!.slug)}`);
  expect(tutar(sonra, yeniSlug)).toBeGreaterThan(tutar(oncekiDagilim, yeniSlug));
  expect(tutar(sonra, ilk.category!.slug)).toBeLessThan(tutar(oncekiDagilim, ilk.category!.slug));
  expect(sonra.total).toBeCloseTo(oncekiDagilim.total, 2);
  await page.goto("/hareketler/dagilim?donem=yil");
  await expect(page.getByRole("listitem").filter({ hasText: yeni }).first()).toBeVisible();

  // 3) Kural silinir: kuralın değiştirdiği satırlar yeniden kategorize edilir.
  await kurallariSil(page, "senaryo");
  expect(await al<Kural[]>(page, "/category-rules")).toEqual([]);
  const ilkSonra = await al<Hareket>(page, `/transactions/${ilk.kind}/${ilk.id}`);
  log(`kural silindikten sonra ilk satır: ${ilkSonra.category?.slug} (${ilkSonra.categorySource})`);
}
