import { expect, test } from "@playwright/test";
import { HESAP, KAT, KART, gunOnce, listeAc, satir, satirBul, satirId, sonListeSorgusu, tablo } from "./hareketler.destek";

/** Hareketler listesi (W4): gün grupları, sütunlar, etiketler, filtreler, arama, imleç, sanal liste, boş hâller. */

test("liste: gün grupları, sütunlar, etiketler, neden, hesap ve kart adı", async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  const a = await listeAc(page, [
    satir({ title: "Migros" }),
    satir({ title: "Opet", isProvisional: true, categoryEvidence: ["merchant_list"] }),
    satir({ title: "Can Aydın", kind: "account", cardId: null, accountId: HESAP, bankCode: "9002", isTransfer: true, category: KAT.transferGiden, categorySource: "rule", categoryEvidence: null, occurredAt: gunOnce(1) }),
    satir({ title: "Teknosa", installment: { no: 3, count: 6, total: 7500, label: "3/6" }, category: KAT.elektronik, categorySource: "match", categoryEvidence: null, occurredAt: gunOnce(1) }),
    satir({ title: "Eczane", lowConfidence: true, categoryEvidence: ["model"], occurredAt: gunOnce(3) }),
    satir({ title: "IYZICO*Butik", category: null, categorySource: null, categoryReason: "baraj altı (0,41)", categoryEvidence: null, occurredAt: gunOnce(3) }),
    satir({ title: "LC Waikiki", isRefund: true, direction: "A", spendingAmount: -399.99, amount: 399.99, category: KAT.giyim, occurredAt: gunOnce(3) }),
    satir({ title: "Bilinmeyen kaynak", categorySource: "yeni_kaynak", categoryEvidence: null, occurredAt: gunOnce(3) }),
    satir({ title: "Kapalı hesap", kind: "account", cardId: null, accountId: "ffffffff-0000-4000-8000-000000000009", bankCode: "9001", occurredAt: gunOnce(3) }),
  ]);
  const t = tablo(page);
  await expect(t.getByRole("columnheader")).toHaveText(["İşyeri", "Kategori", "Neden bu kategori", "Tarih", "Tutar"]);
  const gunler = t.getByRole("row").filter({ hasNot: page.getByRole("link") }).filter({ hasNot: page.getByRole("columnheader") });
  await expect(gunler.first()).toHaveText("Bugün");
  await expect(gunler.nth(1)).toHaveText("Dün");
  await expect(satirBul(page, "Migros")).toContainText("İşyeri listesi ve kart kodu");
  await expect(satirBul(page, "Migros")).toContainText("Marmara Bank, Bonus\u00a0••\u00a04821");
  await expect(satirBul(page, "Migros")).toContainText("−100,00");
  await expect(satirBul(page, "Opet")).toContainText("Bekliyor");
  await expect(satirBul(page, "Opet")).toContainText("İşyeri listesinden");
  await expect(satirBul(page, "Can Aydın")).toContainText("Ege Bank, Vadesiz");
  await expect(satirBul(page, "Can Aydın")).toContainText("transfer");
  await expect(satirBul(page, "Teknosa")).toContainText("3/6");
  await expect(satirBul(page, "Teknosa")).toContainText("Bağlı olduğu işlemden");
  await expect(satirBul(page, "Eczane")).toContainText("Tahmini");
  await expect(satirBul(page, "IYZICO*Butik")).toContainText("Kategorisiz");
  await expect(satirBul(page, "IYZICO*Butik")).toContainText("Yeterince emin olamadık");
  await expect(satirBul(page, "LC Waikiki")).toContainText("İade");
  await expect(satirBul(page, "LC Waikiki")).toContainText("+399,99");
  await expect(satirBul(page, "Bilinmeyen kaynak")).toContainText("Otomatik belirlendi");
  // Hesap listede yok: yalnız banka adı.
  await expect(satirBul(page, "Kapalı hesap")).toContainText("Anadolu Bank");
  // İlk istek: 50'lik sayfa, filtresiz.
  expect(Object.fromEntries(sonListeSorgusu(a))).toEqual({ limit: "50" });
});

test("gece yarısı sınırı İstanbul saatiyle", async ({ page }) => {
  // Tarayıcı saati: İstanbul 1 Ocak 2027 00:00:30 (UTC 31 Aralık 21:00:30).
  await page.clock.setFixedTime(new Date("2026-12-31T21:00:30Z"));
  await listeAc(page, [
    satir({ title: "Gece yarısından sonra", occurredAt: "2026-12-31T21:00:10Z" }),
    satir({ title: "Gece yarısından önce", occurredAt: "2026-12-31T20:59:50Z" }),
    satir({ title: "Önceki gün", occurredAt: "2026-12-30T20:59:59Z" }),
    satir({ title: "Geçen yıl", occurredAt: "2025-12-31T09:00:00Z" }),
  ]);
  const gunler = tablo(page).getByRole("row").filter({ hasNot: page.getByRole("link") }).filter({ hasNot: page.getByRole("columnheader") });
  await expect(gunler).toHaveText(["Bugün", "Dün", "30 Aralık 2026", "31 Aralık 2025"]);
});

test("filtreler: her biri ve birleşimleri adreste ve sorguda; Yakında çipleri tıklanmaz; temizle", async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  const a = await listeAc(page, [
    satir({ title: "Migros" }),
    satir({ title: "Elektrik", category: KAT.elektrik, kind: "account", cardId: null, accountId: HESAP, bankCode: "9002" }),
    satir({ title: "Belirsiz", category: null, categorySource: null, categoryEvidence: null, categoryReason: "baraj altı" }),
    satir({ title: "Tahmin", lowConfidence: true, categoryEvidence: ["model"] }),
  ]);
  await expect(satirBul(page, "Migros")).toBeVisible();
  const istekBekle = () => page.waitForResponse((r) => r.url().includes("/api/transactions?"));

  // Kategorisiz
  let yanit = istekBekle();
  await page.getByRole("button", { name: "Kategorisiz" }).click();
  await yanit;
  await expect(page).toHaveURL(/\/hareketler\?kategorisiz=1$/);
  expect(Object.fromEntries(sonListeSorgusu(a))).toEqual({ uncategorized: "true", limit: "50" });
  await expect(tablo(page).getByRole("link")).toHaveText(["Belirsiz"]);
  await expect(page.getByRole("button", { name: "Kategorisiz" })).toHaveAttribute("aria-pressed", "true");

  // + Tahmini (birleşim)
  yanit = istekBekle();
  await page.getByRole("button", { name: "Tahmini" }).click();
  await yanit;
  await expect(page).toHaveURL(/\?kategorisiz=1&tahmini=1$/);
  expect(Object.fromEntries(sonListeSorgusu(a))).toEqual({ uncategorized: "true", lowConfidence: "true", limit: "50" });
  await expect(page.getByText("Bu filtreye uyan hareket yok")).toBeVisible();

  // Kategori seçilince Kategorisiz kalkar; üst kategori altlarını da kapsar (Fatura → Elektrik).
  yanit = istekBekle();
  await page.getByRole("combobox", { name: "Kategori" }).selectOption({ label: "Fatura" });
  await yanit;
  await expect(page).toHaveURL(/\?kategori=12&tahmini=1$/);
  yanit = istekBekle();
  await page.getByRole("button", { name: "Tahmini" }).click();
  await yanit;
  expect(Object.fromEntries(sonListeSorgusu(a))).toEqual({ category: "12", limit: "50" });
  await expect(tablo(page).getByRole("link")).toHaveText(["Elektrik"]);

  // Hesap (kategoriyle birlikte), sonra kart (hesap kalkar).
  yanit = istekBekle();
  await page.getByRole("combobox", { name: "Hesap ya da kart" }).selectOption({ label: "Ege Bank, Vadesiz" });
  await yanit;
  await expect(page).toHaveURL(new RegExp(`\\?kategori=12&hesap=${HESAP}$`));
  expect(Object.fromEntries(sonListeSorgusu(a))).toEqual({ category: "12", accountId: HESAP, limit: "50" });
  yanit = istekBekle();
  await page.getByRole("combobox", { name: "Hesap ya da kart" }).selectOption({ label: "Marmara Bank, Bonus\u00a0••\u00a04821" });
  await yanit;
  expect(Object.fromEntries(sonListeSorgusu(a))).toEqual({ category: "12", cardId: KART, limit: "50" });

  // Ay: bu ay → bas=ayın 1'i, bit=bugün.
  const bugun = a.bugun.bugun;
  yanit = istekBekle();
  await page.getByRole("combobox", { name: "Ay" }).selectOption({ index: 1 });
  await yanit;
  expect(Object.fromEntries(sonListeSorgusu(a))).toEqual({ from: `${bugun.slice(0, 7)}-01`, to: bugun, category: "12", cardId: KART, limit: "50" });
  await expect(page).toHaveURL(new RegExp(`bas=${bugun.slice(0, 7)}-01&bit=${bugun}&kategori=12&kart=${KART}$`));

  // Yakında çipleri tıklanmaz (inert), Bekleyen/Transferler filtresi yok.
  const yakinda = page.locator("[data-yakinda]");
  await expect(yakinda).toContainText("Yakında");
  await expect(yakinda.locator("[inert]")).toHaveCount(1);
  await expect(page.getByRole("button", { name: "Bekleyen" })).toHaveCount(0);

  // Filtreleri temizle (çip satırı): filtresiz liste (önbellekten).
  await page.getByRole("group", { name: "Filtreler" }).getByRole("button", { name: "Filtreleri temizle" }).click();
  await expect(page).toHaveURL(/\/hareketler$/);
  await expect(tablo(page).getByRole("link")).toHaveCount(4);
});

test("adresten açılan filtre ve bozuk değerler", async ({ page }) => {
  const a = await listeAc(page, [satir({ title: "Elektrik", category: KAT.elektrik })], {
    adres: `/hareketler?kategori=12&kategorisiz=1&tahmini=x&bas=2026-13-01&hesap=../x`,
  });
  await expect(satirBul(page, "Elektrik")).toBeVisible();
  expect(Object.fromEntries(sonListeSorgusu(a))).toEqual({ category: "12", limit: "50" });
  await expect(page.getByRole("combobox", { name: "Kategori" })).toHaveValue("12");
});

test("arama: 300 ms bekler, 2–100 karakter, adrese yazılmaz", async ({ page }) => {
  const a = await listeAc(page, [satir({ title: "Migros" }), satir({ title: "Opet", merchantName: "Opet", description: "OPET AKARYAKIT" })]);
  await expect(satirBul(page, "Migros")).toBeVisible();
  const arama = page.getByRole("searchbox", { name: /Hareketlerde ara/ });
  await arama.fill("o");
  await expect(page.getByText("Aramak için en az 2 karakter yaz.")).toBeVisible();
  await page.waitForTimeout(500);
  expect(sonListeSorgusu(a).has("q")).toBe(false);
  const once = a.sayi("/transactions");
  await arama.pressSequentially("pet", { delay: 50 });
  await expect(tablo(page).getByRole("link")).toHaveText(["Opet"]);
  // Yazarken her harfte değil, durunca bir kez.
  expect(a.sayi("/transactions") - once).toBe(1);
  expect(sonListeSorgusu(a).get("q")).toBe("opet");
  expect(page.url()).not.toContain("opet");
  await arama.fill("x".repeat(150));
  await expect(arama).toHaveValue("x".repeat(100));
  await expect(page.getByText("Bu filtreye uyan hareket yok")).toBeVisible();
  // Boş hâlde "Filtreleri temizle" aramayı da temizler.
  await page.getByRole("button", { name: "Filtreleri temizle" }).click();
  await expect(arama).toHaveValue("");
  await expect(tablo(page).getByRole("link")).toHaveCount(2);
});

const cok = (n: number) =>
  Array.from({ length: n }, (_, i) =>
    satir({ id: satirId(i), title: `İşyeri ${i + 1}`, merchantName: `İşyeri ${i + 1}`, occurredAt: new Date(Date.now() - i * 3_600_000).toISOString() }),
  );

test("imleç: 50'şer, sona yaklaşınca sonraki sayfa, klavyeyle Daha fazla yükle; geçersiz imleçte baştan", async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  const a = await listeAc(page, cok(130));
  await expect(satirBul(page, "İşyeri 1")).toBeVisible();
  const imlecler = () =>
    a.istekler.filter((x) => x.yol.startsWith("/transactions?")).map((x) => new URL(x.yol, "http://x").searchParams.get("cursor"));
  expect(imlecler()).toEqual([null]);
  // Sona kaydırınca ikinci sayfa.
  await page.mouse.wheel(0, 50 * 80);
  await expect.poll(imlecler).toEqual([null, "c50"]);
  // Klavyeyle: düğmeye odaklanıp Enter (üçüncü sayfa sona gelmeden de).
  const dugme = page.getByRole("button", { name: "Daha fazla yükle" });
  await dugme.focus();
  await page.keyboard.press("Enter");
  await expect.poll(imlecler).toEqual([null, "c50", "c100"]);
  await expect(dugme).toHaveCount(0);
  // Hepsi yüklenince satır sayısı bilinir (yüklenirken -1).
  await expect(tablo(page)).not.toHaveAttribute("aria-rowcount", "-1");

  // Geçersiz imleç: liste baştan yüklenir.
  a.bugun.hareketler = cok(130);
  await page.reload();
  await expect(satirBul(page, "İşyeri 1")).toBeVisible();
  a.istekler.length = 0;
  a.zorla.set("/transactions", { durum: 400, code: "invalid_cursor", title: "Geçersiz sayfa imleci.", kez: 1 });
  await page.getByRole("button", { name: "Daha fazla yükle" }).click();
  // Baştan yüklenir; sayfa hâlâ sondaysa sonraki sayfalar da kendiliğinden gelebilir (yalnız ilk ikisi denetlenir).
  await expect.poll(() => imlecler().slice(0, 2)).toEqual(["c50", null]);
  await expect(satirBul(page, "İşyeri 1")).toBeVisible();
  await expect(page.getByText("Devamı alınamadı.")).toHaveCount(0);
});

test("600+ satırda DOM sınırlı, kaydırma akıcı", async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await listeAc(page, cok(650));
  await expect(satirBul(page, "İşyeri 1")).toBeVisible();
  // Kaydırdıkça sayfalar kendiliğinden gelir (13 sayfa).
  const dugme = page.getByRole("button", { name: "Daha fazla yükle" });
  for (let i = 0; i < 40 && (await dugme.count()) > 0; i++) {
    await page.mouse.wheel(0, 4_000);
    await page.waitForTimeout(150);
  }
  await expect(dugme).toHaveCount(0);
  await page.evaluate(() => window.scrollTo(0, document.body.scrollHeight));
  await expect(satirBul(page, "İşyeri 650")).toBeVisible();
  const satirSayisi = await tablo(page).locator('[role="row"]').count();
  expect(satirSayisi).toBeLessThan(60);
  // Kaydırma sırasında ana iş parçacığında uzun görev yok; kare süresinin ortancası ≤ 2 kare (dev sunucusunda).
  // Tek tek kare sürelerine bakılmaz: sıçramadan sonraki ilk kare tarayıcının çizimini bekler, uygulamanın işi değildir.
  const olcum = await page.evaluate(async () => {
    const kare = () => new Promise((r) => requestAnimationFrame(r));
    window.scrollTo(0, 0);
    await kare();
    await kare();
    const uzun: number[] = [];
    const izleyici = new PerformanceObserver((l) => l.getEntries().forEach((e) => uzun.push(e.duration)));
    izleyici.observe({ type: "longtask" });
    const sureler: number[] = [];
    let son = performance.now();
    for (let i = 0; i < 60; i++) {
      window.scrollBy(0, 400);
      await kare();
      const t = performance.now();
      sureler.push(t - son);
      son = t;
    }
    izleyici.disconnect();
    sureler.sort((x, y) => x - y);
    return { enUzunGorev: Math.max(0, ...uzun), ortanca: sureler[30]! };
  });
  expect(olcum.enUzunGorev).toBeLessThan(100);
  expect(olcum.ortanca).toBeLessThan(34);
});

test("boş hâller: hiç hareket yok / filtreye uyan yok", async ({ page }) => {
  await listeAc(page, []);
  await expect(page.getByText("Henüz hareket yok")).toBeVisible();
  await expect(page.getByRole("button", { name: "Filtreleri temizle" })).toHaveCount(0);
  await page.goto("/hareketler?kategorisiz=1");
  await expect(page.getByText("Bu filtreye uyan hareket yok")).toBeVisible();
  await page.getByRole("button", { name: "Filtreleri temizle" }).last().click();
  await expect(page).toHaveURL(/\/hareketler$/);
  await expect(page.getByText("Henüz hareket yok")).toBeVisible();
});

test("360 px'te liste, ayrıntı ve kategori taşmaz; liste hatası bölüme özel", async ({ page }) => {
  await page.setViewportSize({ width: 360, height: 780 });
  const uzun = "IYZICO*Butik Ela Moda Mağazacılık Ticaret Limited Şirketi";
  const a = await listeAc(page, [
    satir({ title: uzun, amount: 1_234_567.89, spendingAmount: 1_234_567.89, isProvisional: true, lowConfidence: true, installment: { no: 12, count: 12, total: 14_814_814.68, label: "12/12" }, description: "IYZICO*BUTIKELAMODAMAGAZACILIKTICARETLIMITEDSIRKETIISTANBULTR" }),
    ...cok(5),
  ]);
  await expect(satirBul(page, uzun)).toBeVisible();
  const tasma = () => page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
  expect(await tasma()).toBe(0);
  await satirBul(page, uzun).getByRole("link").click();
  const p = page.getByRole("dialog");
  await expect(p).toContainText("IYZICO*BUTIK");
  const icTasma = () => p.evaluate((d) => [...d.querySelectorAll("*")].filter((e) => e.scrollWidth > e.clientWidth + 1 && getComputedStyle(e).overflowX === "visible").map((e) => `${e.tagName}.${e.className} ${e.scrollWidth}/${e.clientWidth}`));
  expect(await icTasma()).toEqual([]);
  await p.getByRole("link", { name: /Değiştir/ }).click();
  await expect(p.getByRole("button", { name: "Kategoriyi kaydet" })).toBeVisible();
  expect(await icTasma()).toEqual([]);
  expect(await tasma()).toBe(0);
  await page.goto("/hareketler");
  await expect(satirBul(page, "İşyeri 1")).toBeVisible();
  a.zorla.set("/transactions", { durum: 500, title: "Sunucu hatası" });
  await page.reload();
  await expect(page.getByText("Hareketler alınamadı.")).toBeVisible();
});
