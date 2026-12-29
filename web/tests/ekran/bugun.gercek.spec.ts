import { type BrowserContext, type Page, expect, test } from "@playwright/test";
import { tutar } from "../../src/lib/bicim";
import { type MaasKaynagi, limitHali, yukumlulukGunu } from "../../src/lib/bugun";

/**
 * Gerçek geliştirme ortamıyla Bugün (GERCEK_BACKEND=1; web 3000 → Api 8080 → Mock HHS 8090): Deniz Arslan (Mock,
 * TCKN 10000000528) 9001'e uygulamadan onayla (A) bağlanır, ilk yükleme ve kategorizasyon biter; ekrandaki sayılar
 * API yanıtlarıyla karşılaştırılır (günlük limit, ayrılan, nakit, kart borcu; çizgideki kalemler = totalKnown).
 * reserved ile totalKnown farkı ölçülüp yazılır (istemcide düzeltilmez). Sonunda bağlantı kaldırılır. Giriş W2
 * senaryosundaki sabit test hesabıyla (0500 000 05 28).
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
const bosluk = (s: string) => s.replace(/\s+/g, " ");

async function tuslaGir(page: Page, pin: string) {
  await page.locator('[aria-label="PIN tuş takımı"][data-hazir]').waitFor();
  for (const r of pin) await page.getByRole("group", { name: "PIN tuş takımı" }).getByRole("button", { name: r, exact: true }).click();
}

async function al<T>(page: Page, yol: string): Promise<T> {
  const r = await page.request.get(`/api${yol}`);
  expect(r.status(), yol).toBe(200);
  return (await r.json()) as T;
}

interface Riza {
  id: string;
  hhsKod: string;
  rizaDrm: string;
  lastSync: { kind: string; status: string } | null;
}

async function kaldir(page: Page, neden: string) {
  for (const c of (await al<Riza[]>(page, "/consents")).filter((x) => ["B", "Y", "K"].includes(x.rizaDrm))) {
    const r = await page.request.delete(`/api/consents/${c.id}`, { headers: { origin: new URL(page.url()).origin } });
    log(`${neden}: ${c.hhsKod} (${c.rizaDrm}) kaldırıldı → ${r.status()}`);
    expect(r.status()).toBeLessThan(300);
  }
}

type Limit = {
  until: string; paydaySource: MaasKaynagi; days: number; cashStartOfDay: number; reserved: number; safetyBuffer: number;
  dailyLimit: number; spentToday: number; remainingToday: number; deficit: number; explanation: string;
};
type Yuk = { from: string; to: string; totalKnown: number; items: { date: string; label: string; known: number; kind: string; cardId: string | null }[] };
type Genel = { cash: { paraBirimi: string; total: number }[]; cardDebt: number; kmhUsed: number };

test("gerçek backend: Bugün'deki sayılar API ile aynı (Deniz)", async ({ page, context, baseURL }) => {
  expect((await page.request.get("/api/health")).status(), "Api'ye ulaşılamıyor (dev-baslat.ps1 açık mı?)").toBe(200);

  // 1) Giriş ya da kayıt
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
    log("kayıt → banka bağlama");
  } else {
    await tuslaGir(page, PIN);
    await page.waitForURL(new URL("/", baseURL).href);
    log("PIN ile giriş");
  }
  await kaldir(page, "önceki çalıştırmadan kalan");

  // 2) 9001: banka uygulamasından onay (A), ilk yükleme
  await page.goto("/banka");
  await page.locator('[data-banka="9001"]').getByRole("button", { name: /Bağla|Baştan başla/ }).click();
  await page.waitForURL(/\/banka\/(kimlik\/9001|onay)$/);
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
  expect((await al<Riza[]>(page, "/consents")).filter((c) => ["B", "Y", "K"].includes(c.rizaDrm))).toEqual([]);
});

/** Onaydan pencereye kadar: hata olsa da bağlantı kaldırılsın diye ayrı (çağıran finally'de kaldırır). */
async function denetle(page: Page, context: BrowserContext) {
  const uygulama = await context.newPage();
  await uygulama.goto(`${MOCK}/banka-uygulamasi?hhsKod=9001`);
  await uygulama.getByLabel("T.C. Kimlik No").fill(TCKN);
  await uygulama.getByLabel("Şifre").fill(MOCK_SIFRE);
  await uygulama.getByRole("button", { name: "Giriş" }).click();
  await uygulama.getByRole("button", { name: "Onayla" }).first().click();
  await expect(uygulama.getByText("Onay verildi.")).toBeVisible();
  await uygulama.close();
  await page.waitForURL(/\/banka\/esitleme\/9001$/, { timeout: 30_000 });
  await expect(page.getByRole("heading", { name: "Hareketlerin geldi" })).toBeVisible({ timeout: 300_000 });
  log("9001: ilk yükleme bitti");

  // 3) Kategorizasyon ve düzenli kalemler senkrondan sonra ayrı işte: günlük limit iki ölçümde aynı olana kadar beklenir.
  let onceki = "";
  for (let i = 0; i < 40; i++) {
    const s = JSON.stringify([await al(page, "/safe-to-spend"), await al(page, "/recurring")]);
    if (s === onceki) break;
    onceki = s;
    await page.waitForTimeout(5_000);
  }
  const l = await al<Limit>(page, "/safe-to-spend");
  const gun = yukumlulukGunu(l);
  const y = await al<Yuk>(page, `/obligations?days=${gun}`);
  const g = await al<Genel>(page, "/overview");
  log(`safe-to-spend: ${JSON.stringify({ ...l, explanation: undefined })}`);
  log(`açıklama: ${l.explanation}`);
  log(`overview: nakit ${JSON.stringify(g.cash)}, kart borcu ${g.cardDebt}, KMH ${g.kmhUsed}`);
  log(`obligations?days=${gun}: ${y.items.length} kalem, totalKnown ${y.totalKnown}`);
  for (const i of y.items) log(`  ${i.date} ${i.kind} ${i.label}: ${i.known}`);

  // 4) Bugün ekranı
  await page.goto("/");
  // Bütün bölümler yüklensin (iskelet kalmasın), hata bölümü olmasın.
  await page.waitForFunction(() => document.querySelectorAll("[data-iskelet]").length === 0 && document.querySelector("[data-hal]"));
  await expect(page.locator("[data-bolum-hata]")).toHaveCount(0);
  await expect(page.locator("[data-cizgi-basligi]")).not.toHaveText(/^\s*$/);
  const limitAlani = page.locator("[data-hal]");
  await expect(limitAlani).toHaveAttribute("data-hal", limitHali(l));
  const limitMetni = bosluk(await limitAlani.innerText());
  log(`ekran (limit): ${limitMetni}`);
  const hal = limitHali(l);
  if (hal === "normal" || hal === "harcamaYok") expect(limitMetni).toContain(bosluk(tutar(l.remainingToday)));
  if (hal !== "acik" && hal !== "tampon") expect(limitMetni).toContain(bosluk(tutar(l.dailyLimit)));
  if (hal === "normal" || hal === "asildi") expect(limitMetni).toContain(bosluk(tutar(l.spentToday)));
  if (hal === "acik" || hal === "tampon") expect(limitMetni).toContain(bosluk(tutar(l.deficit)));

  const ozet = bosluk(await page.getByRole("region", { name: "Özet" }).innerText());
  log(`ekran (özet): ${ozet}`);
  const tl = g.cash.find((c) => c.paraBirimi === "TRY");
  if (tl) expect(ozet).toContain(bosluk(tutar(tl.total)));
  expect(ozet).toContain(bosluk(tutar(g.cardDebt)));
  expect(ozet).toContain(bosluk(tutar(g.kmhUsed)));

  // Çizgi: kalemler = /obligations kalemleri, başlık totalKnown; toplam kalemlerin toplamı.
  const toplam = Math.round(y.items.reduce((t, i) => t + i.known, 0) * 100) / 100;
  expect(toplam, "çizgideki kalemlerin toplamı = totalKnown").toBe(y.totalKnown);
  const baslik = bosluk(await page.locator("[data-cizgi-basligi]").innerText());
  log(`ekran (çizgi başlığı): ${baslik}`);
  if (y.items.length) expect(baslik).toContain(bosluk(tutar(y.totalKnown)));
  else expect(baslik).toContain("bilinen ödeme yok");
  const etiketMetni = await page.locator("[data-cizgi] li[data-adet] .gorunmez").allTextContents();
  const ekrandakiOdeme = etiketMetni.flatMap((t) => t.split("; ")).filter((t) => !/, gelir$|, gelir,/.test(t));
  expect(ekrandakiOdeme.length, "çizgideki ödeme sayısı").toBe(y.items.length);

  const fark = Math.round((y.totalKnown - l.reserved) * 100) / 100;
  log(`KARŞILAŞTIRMA reserved ${l.reserved} ↔ totalKnown ${y.totalKnown}: fark ${fark}; spentToday ${l.spentToday}`);

  // 5) Pencere: satırlar /safe-to-spend
  await page.getByRole("link", { name: "Nasıl hesaplandı?" }).click();
  const p = page.getByRole("dialog");
  const pencere = bosluk(await p.innerText());
  log(`ekran (pencere): ${pencere}`);
  for (const v of [l.cashStartOfDay, l.reserved, l.safetyBuffer, l.dailyLimit, l.spentToday, l.remainingToday]) expect(pencere).toContain(bosluk(tutar(v)));
  expect(pencere).toContain(`${l.days} gün`);
  expect(pencere).toContain(bosluk(l.explanation));
  await page.goBack();
}
