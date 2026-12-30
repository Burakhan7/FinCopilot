import { type Page, expect, test } from "@playwright/test";
import { HESAP, KAT, KART, gunOnce, listeAc, satir, satirBul, satirId, tablo } from "./hareketler.destek";

/** Hareket ayrıntısı ve kategori düzeltme (W4): kendi adresi, geri tuşu, alanlar, yön kuralı, üç sonuç ve geri alma. */

const pencere = (page: Page) => page.getByRole("dialog");
const secenekler = (page: Page) => pencere(page).getByRole("radio");

/** Kategori → ayrıntı → liste (her Esc bir pencere; ikincisi ayrıntı yeniden açılınca). */
async function hepsiniKapat(page: Page) {
  // Arama kutusunda yazı varken ilk Esc kutuyu temizler (tarayıcı davranışı), sonraki pencereyi kapatır.
  await expect(async () => {
    await page.keyboard.press("Escape");
    await expect(page).not.toHaveURL(/\/kategori/, { timeout: 500 });
  }).toPass();
  await expect(pencere(page).getByRole("link", { name: /Değiştir/ })).toBeVisible();
  await page.keyboard.press("Escape");
  await expect(pencere(page)).toHaveCount(0);
}

async function kategoriAc(page: Page, ad: string) {
  await satirBul(page, ad).getByRole("link").click();
  await expect(pencere(page)).toBeVisible();
  await pencere(page).getByRole("link", { name: /Değiştir/ }).click();
  await expect(pencere(page).getByRole("button", { name: "Kategoriyi kaydet" })).toBeVisible();
}

const cok = (n: number) =>
  Array.from({ length: n }, (_, i) =>
    satir({ id: satirId(i), title: `İşyeri ${i + 1}`, merchantName: `İşyeri ${i + 1}`, occurredAt: new Date(Date.now() - i * 3_600_000).toISOString() }),
  );

test("ayrıntı kendi adresinde; geri tuşu ve Esc kapatır, liste ve kaydırma yerinde kalır", async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  const a = await listeAc(page, cok(120));
  await expect(satirBul(page, "İşyeri 1")).toBeVisible();
  await page.mouse.wheel(0, 2_400);
  await expect(satirBul(page, "İşyeri 40")).toBeVisible();
  // Tıklanacak satırlar görünür alanda (Playwright tıklamadan önce kaydırmasın).
  await satirBul(page, "İşyeri 41").scrollIntoViewIfNeeded();
  await page.waitForTimeout(300);
  const y = await page.evaluate(() => window.scrollY);
  expect(y).toBeGreaterThan(1_500);
  const istek = a.sayi("/transactions");
  await satirBul(page, "İşyeri 40").getByRole("link").click();
  await expect(pencere(page)).toBeVisible();
  await expect(page).toHaveURL(new RegExp(`/hareketler/card/${satirId(39)}$`));
  await expect(pencere(page).getByRole("heading", { name: "İşyeri 40" })).toBeVisible();
  // Listeden açılınca satır önbellekten: tek hareket ucu beklenmez.
  await page.goBack();
  await expect(pencere(page)).toHaveCount(0);
  await expect(page).toHaveURL(/\/hareketler$/);
  expect(Math.abs((await page.evaluate(() => window.scrollY)) - y)).toBeLessThan(4);
  await expect(satirBul(page, "İşyeri 40")).toBeVisible();
  expect(a.sayi("/transactions")).toBe(istek);

  // Esc ve kapat düğmesi: geri gider (geçmişte iz kalmaz).
  await satirBul(page, "İşyeri 41").getByRole("link").click();
  await expect(pencere(page)).toBeVisible();
  await page.keyboard.press("Escape");
  await expect(pencere(page)).toHaveCount(0);
  await expect(page).toHaveURL(/\/hareketler$/);
  expect(Math.abs((await page.evaluate(() => window.scrollY)) - y)).toBeLessThan(4);
  await page.goBack();
  await expect(page).not.toHaveURL(/\/hareketler\//);
});

test("ayrıntı alanları: tutar, tarih, kart, banka metni, taksit, provizyon, iade bağlantısı, harcamaya giren", async ({ page }) => {
  const orijinal = satir({ id: satirId(1), title: "LC Waikiki", category: KAT.giyim, occurredAt: gunOnce(5), amount: 1_200, spendingAmount: 1_200 });
  await listeAc(page, [
    satir({ id: satirId(2), title: "Teknosa", installment: { no: 3, count: 6, total: 7_500, label: "3/6" }, amount: 1_250, spendingAmount: 1_250, description: "TEKNOSA ATASEHIR TAKSIT 3/6", category: KAT.elektronik, categorySource: "match", categoryEvidence: null }),
    satir({ id: satirId(3), title: "Opet", isProvisional: true, lowConfidence: true, categoryEvidence: ["model"] }),
    satir({ id: satirId(4), title: "İade LC", isRefund: true, direction: "A", amount: 399.99, spendingAmount: -399.99, refundOf: { kind: "card", id: satirId(1) }, category: KAT.giyim, categorySource: "match", categoryEvidence: null }),
    satir({ id: satirId(5), title: "Can Aydın", kind: "account", cardId: null, accountId: HESAP, bankCode: "9002", isTransfer: true, spendingAmount: null, category: KAT.transferGiden, categorySource: "yeni_kaynak", categoryEvidence: null }),
    orijinal,
  ]);
  await satirBul(page, "Teknosa").getByRole("link").click();
  const p = pencere(page);
  await expect(p.getByRole("heading", { name: "Teknosa" })).toBeVisible();
  await expect(p).toContainText("−1.250,00");
  await expect(p).toContainText("Marmara Bank, Bonus\u00a0••\u00a04821");
  await expect(p).toContainText("6 taksitli alışverişin 3. taksidi, toplam 7.500,00");
  await expect(p).toContainText("TEKNOSA ATASEHIR TAKSIT 3/6");
  await expect(p).toContainText("Bağlı olduğu işlemden");
  await expect(p).toContainText("1.250,00\u00a0₺ (bu dönemin taksidi)");
  await page.keyboard.press("Escape");

  await satirBul(page, "Opet").getByRole("link").click();
  await expect(p).toContainText("Banka henüz kesinleştirmedi (provizyon)");
  await expect(p.getByRole("definition").filter({ hasText: "Tahmin" })).toContainText("Tahmini");
  await page.keyboard.press("Escape");

  // Transfer: harcamaya girmez (spendingAmount null → satır yok); bilinmeyen kaynak bozmaz.
  await satirBul(page, "Can Aydın").getByRole("link").click();
  await expect(p).toContainText("Transfer: harcamana ve gelirine sayılmaz.");
  await expect(p).toContainText("Ege Bank, Vadesiz");
  await expect(p).toContainText("Otomatik belirlendi");
  await expect(p.getByText("Harcamaya giren")).toHaveCount(0);
  await page.keyboard.press("Escape");

  // İade → orijinal alışveriş; geri tuşu iadeye döner.
  await satirBul(page, "İade LC").getByRole("link").click();
  await expect(p).toContainText("+399,99");
  await expect(p).toContainText("−399,99\u00a0₺ (harcamadan düşüldü)");
  await p.getByRole("link", { name: "İade edilen alışverişi gör" }).click();
  await expect(p.getByRole("heading", { name: "LC Waikiki" })).toBeVisible();
  await expect(page).toHaveURL(new RegExp(`/hareketler/card/${satirId(1)}$`));
  await page.goBack();
  await expect(p.getByRole("heading", { name: "İade LC" })).toBeVisible();
});

test("doğrudan açılan ayrıntı tek hareket ucundan; kapatınca listeye; olmayan hareket ve bozuk adres", async ({ page }) => {
  const a = await listeAc(page, [satir({ id: satirId(7), title: "Migros" })], { adres: `/hareketler/card/${satirId(7)}?kategorisiz=1` });
  await expect(pencere(page).getByRole("heading", { name: "Migros" })).toBeVisible();
  expect(a.sayi(`/transactions/card/${satirId(7)}`)).toBe(1);
  await pencere(page).getByRole("button", { name: "Kapat" }).first().click();
  await expect(page).toHaveURL(/\/hareketler\?kategorisiz=1$/);
  await expect(pencere(page)).toHaveCount(0);

  await page.goto(`/hareketler/account/${satirId(99)}`);
  await expect(pencere(page)).toContainText("Bu hareket artık yok ya da listede gösterilmiyor.");
  const r = await page.goto(`/hareketler/baska/${satirId(7)}`);
  expect(r?.status()).toBe(404);
  const r2 = await page.goto(`/hareketler/card/abc`);
  expect(r2?.status()).toBe(404);
});

test("yön kuralı: gider → gider + transfer, gelir → gelir + transfer, iade → gider + transfer + İade; arama", async ({ page }) => {
  await listeAc(page, [
    satir({ title: "Gider" }),
    satir({ title: "Gelir", direction: "A", category: KAT.maas, spendingAmount: null }),
    satir({ title: "İade", direction: "A", isRefund: true, category: KAT.giyim, spendingAmount: -10 }),
  ]);
  await kategoriAc(page, "Gider");
  const adlar = () => secenekler(page).evaluateAll((e) => e.map((x) => x.closest("label")!.textContent!.replace(/ \(.*\)$/, "")));
  let s = await adlar();
  expect(s).toContain("Market");
  expect(s).toContain("Elektrik");
  expect(s).toContain("Giden Transfer");
  expect(s).toContain("Hesaplarım Arası");
  expect(s).not.toContain("Maaş");
  expect(s).not.toContain("Gelen Transfer");
  expect(s).not.toContain("İade");
  // Mevcut kategori seçili; değişmeden kaydet kapalı. "Hepsine uygula" kapalı başlar, not yazar.
  await expect(pencere(page).getByRole("radio", { name: "Market" })).toBeChecked();
  await expect(pencere(page).getByRole("button", { name: "Kategoriyi kaydet" })).toBeDisabled();
  const hepsi = pencere(page).getByRole("checkbox", { name: "Bu işyerinin hepsine uygula" });
  await expect(hepsi).not.toBeChecked();
  await expect(hepsi).toHaveAccessibleDescription("Geçmiş işlemlere de uygulanır, tek tek değiştirdiklerin korunur.");
  await pencere(page).getByRole("searchbox", { name: "Kategori ara" }).fill("fatura");
  expect(await adlar()).toEqual(["Fatura", "Elektrik", "Doğalgaz", "Su", "Telefon ve İnternet"]);
  await hepsiniKapat(page);

  await kategoriAc(page, "Gelir");
  s = await adlar();
  expect(s).toEqual(expect.arrayContaining(["Maaş", "Gelen Transfer", "İade", "Hesaplarım Arası", "Kredi Kartı Ödemesi"]));
  expect(s).not.toContain("Market");
  expect(s).not.toContain("Giden Transfer");
  await hepsiniKapat(page);

  await kategoriAc(page, "İade");
  s = await adlar();
  expect(s).toEqual(expect.arrayContaining(["Market", "Giyim", "İade", "Gelen Transfer", "Hesaplarım Arası"]));
  expect(s).not.toContain("Maaş");
  expect(s).not.toContain("Giden Transfer");
});

test("yalnız bu hareket: iyimser güncelleme, Kaydedildi, liste yerinde; diğer veriler tazelenir", async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  const a = await listeAc(page, [satir({ id: satirId(1), title: "Migros" }), satir({ id: satirId(2), title: "Migros 2", merchantName: "Migros" })]);
  a.yolGecikmesi.set("/category", 1_500);
  await expect(page.getByRole("heading", { name: /harcaman$/ })).toBeVisible();
  const dagilim = a.sayi("/spending/breakdown");
  await kategoriAc(page, "Migros");
  await pencere(page).getByRole("radio", { name: "Giyim" }).check();
  await pencere(page).getByRole("button", { name: "Kategoriyi kaydet" }).click();
  // Yanıt gelmeden satır yeni kategoride (iyimser).
  await expect(satirBul(page, "Migros")).toContainText("Giyim");
  await expect(satirBul(page, "Migros")).toContainText("Senin seçimin");
  await expect(pencere(page)).toContainText("Kaydedildi.", { timeout: 5_000 });
  await expect(pencere(page)).toContainText("Giyim");
  expect(a.bugun.duzeltmeler).toEqual([{ kind: "card", id: satirId(1), categoryId: 5, applyToMerchant: false }]);
  await expect(page).toHaveURL(new RegExp(`/hareketler/card/${satirId(1)}$`));
  await page.keyboard.press("Escape");
  await expect(page).toHaveURL(/\/hareketler$/);
  // N = 0: liste bildirimi yok; öteki Migros satırı değişmedi; dağılım tazelendi.
  await expect(page.getByText("hareket daha güncellendi")).toHaveCount(0);
  await expect(satirBul(page, "Migros 2")).toContainText("Market");
  await expect.poll(() => a.sayi("/spending/breakdown")).toBeGreaterThan(dagilim);
});

test("hepsine uygula: N hareket daha, liste bildirimi, Listeyi yenile; kaydırma korunur", async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 700 });
  const satirlar = [
    ...Array.from({ length: 12 }, (_, i) => satir({ id: satirId(50 + i), title: `Dolgu ${i + 1}`, merchantName: `Dolgu ${i + 1}` })),
    satir({ id: satirId(1), title: "Migros", occurredAt: gunOnce(2) }),
    satir({ id: satirId(2), title: "Migros Kadıköy", merchantName: "Migros", occurredAt: gunOnce(3) }),
    satir({ id: satirId(3), title: "Migros Moda", merchantName: "Migros", occurredAt: gunOnce(4) }),
  ];
  const a = await listeAc(page, satirlar);
  await expect(satirBul(page, "Dolgu 1")).toBeVisible();
  await page.mouse.wheel(0, 700);
  await satirBul(page, "Migros").scrollIntoViewIfNeeded();
  await page.waitForTimeout(200);
  const y = await page.evaluate(() => window.scrollY);
  expect(y).toBeGreaterThan(300);
  await kategoriAc(page, "Migros");
  await pencere(page).getByRole("radio", { name: "Giyim" }).check();
  await pencere(page).getByRole("checkbox", { name: "Bu işyerinin hepsine uygula" }).check();
  await pencere(page).getByRole("button", { name: "Kategoriyi kaydet" }).click();
  await expect(pencere(page)).toContainText("Kaydedildi, 2 hareket daha güncellendi.");
  expect(a.bugun.duzeltmeler.at(-1)).toEqual({ kind: "card", id: satirId(1), categoryId: 5, applyToMerchant: true });
  await page.keyboard.press("Escape");
  await expect(pencere(page)).toHaveCount(0);
  expect(Math.abs((await page.evaluate(() => window.scrollY)) - y)).toBeLessThan(4);
  const bildirim = page.getByRole("status").filter({ hasText: "2 hareket daha güncellendi" });
  await expect(bildirim).toBeInViewport();
  // Liste tazelenmedi: öteki satırlar eski kategoride, "Listeyi yenile" ile güncellenir.
  await expect(satirBul(page, "Migros Kadıköy")).toContainText("Market");
  await bildirim.getByRole("button", { name: "Listeyi yenile" }).click();
  // Yenileme yerinde: kaydırma değişmez.
  expect(Math.abs((await page.evaluate(() => window.scrollY)) - y)).toBeLessThan(80);
  await expect(satirBul(page, "Migros Kadıköy")).toContainText("Giyim");
  await expect(satirBul(page, "Migros Moda")).toContainText("Giyim");
  await expect(bildirim).toHaveCount(0);
});

test("no_rule_key: hepsine uygulanamaz → yalnız bu harekete uygula; arada satır geri alınır", async ({ page }) => {
  const a = await listeAc(page, [satir({ id: satirId(1), title: "Havale", merchantName: null, description: null })]);
  await kategoriAc(page, "Havale");
  await pencere(page).getByRole("radio", { name: "Giyim" }).check();
  await pencere(page).getByRole("checkbox", { name: "Bu işyerinin hepsine uygula" }).check();
  await pencere(page).getByRole("button", { name: "Kategoriyi kaydet" }).click();
  await expect(pencere(page).getByRole("alert")).toContainText("hepsine uygulanamıyor");
  await expect(satirBul(page, "Havale")).toContainText("Market");
  await pencere(page).getByRole("button", { name: "Yalnız bu harekete uygula" }).click();
  await expect(pencere(page)).toContainText("Kaydedildi.");
  await expect(satirBul(page, "Havale")).toContainText("Giyim");
  expect(a.bugun.duzeltmeler.map((d) => d.applyToMerchant)).toEqual([false]);
  expect(a.istekler.filter((i) => i.yontem === "PUT").map((i) => JSON.parse(i.govde).applyToMerchant)).toEqual([true, false]);
});

test("transaction_not_found: liste yenilenir, Listeye dön", async ({ page }) => {
  const a = await listeAc(page, [satir({ id: satirId(1), title: "Silinen" }), satir({ id: satirId(2), title: "Kalan" })]);
  await kategoriAc(page, "Silinen");
  a.zorla.set(`/transactions/card/${satirId(1)}/category`, { durum: 404, code: "transaction_not_found", title: "İşlem bulunamadı.", kez: 1 });
  a.bugun.hareketler = a.bugun.hareketler.filter((h) => h.id !== satirId(1));
  const once = a.sayi("/transactions");
  await pencere(page).getByRole("radio", { name: "Giyim" }).check();
  await pencere(page).getByRole("button", { name: "Kategoriyi kaydet" }).click();
  await expect(pencere(page)).toContainText("Bu hareket artık yok; liste yenilendi.");
  await expect.poll(() => a.sayi("/transactions")).toBeGreaterThan(once);
  await pencere(page).getByRole("button", { name: "Listeye dön" }).click();
  await expect(page).toHaveURL(/\/hareketler$/);
  await expect(tablo(page).getByRole("link")).toHaveText(["Kalan"]);
});

test("başka hata: satır geri alınır, hata metni, pencere açık kalır", async ({ page }) => {
  const a = await listeAc(page, [satir({ id: satirId(1), title: "Migros" })]);
  await kategoriAc(page, "Migros");
  a.zorla.set(`/transactions/card/${satirId(1)}/category`, { durum: 500, title: "An error occurred while processing your request.", kez: 1 });
  await pencere(page).getByRole("radio", { name: "Giyim" }).check();
  await pencere(page).getByRole("button", { name: "Kategoriyi kaydet" }).click();
  await expect(pencere(page).getByRole("alert")).toContainText("Bir şeyler ters gitti. Biraz sonra tekrar dene.");
  await expect(satirBul(page, "Migros")).toContainText("Market");
  await expect(pencere(page).getByRole("radio", { name: "Giyim" })).toBeChecked();
  // İkinci deneme başarılı.
  await pencere(page).getByRole("button", { name: "Kategoriyi kaydet" }).click();
  await expect(pencere(page)).toContainText("Kaydedildi.");
});

test("düzeltilen satır filtreden çıkınca yerinde soluk kalır", async ({ page }) => {
  await listeAc(
    page,
    [
      satir({ id: satirId(1), title: "Belirsiz", category: null, categorySource: null, categoryEvidence: null, categoryReason: "baraj altı" }),
      satir({ id: satirId(2), title: "Belirsiz 2", merchantName: "Belirsiz 2", category: null, categorySource: null, categoryEvidence: null, categoryReason: "baraj altı" }),
    ],
    { adres: "/hareketler?kategorisiz=1" },
  );
  await kategoriAc(page, "Belirsiz");
  await pencere(page).getByRole("radio", { name: "Market" }).check();
  await pencere(page).getByRole("button", { name: "Kategoriyi kaydet" }).click();
  await expect(pencere(page)).toContainText("Kaydedildi.");
  await page.keyboard.press("Escape");
  await expect(page).toHaveURL(/\/hareketler\?kategorisiz=1$/);
  await expect(satirBul(page, "Belirsiz")).toContainText("Bu filtreden çıktı");
  await expect(satirBul(page, "Belirsiz 2")).not.toContainText("Bu filtreden çıktı");
});

void KART;

for (const [g, y] of [[390, 844], [1440, 900]] as const) {
  test(`${g} px: uzun listede "hepsine uygula" kaydet düğmesinin hemen üstünde, kaydırmadan görünür; seçim işareti yazıyla aynı hizada`, async ({ page }) => {
    await page.setViewportSize({ width: g, height: y });
    await listeAc(page, [satir({ title: "Gider" })]);
    await kategoriAc(page, "Gider");
    const hepsi = pencere(page).getByRole("checkbox", { name: "Bu işyerinin hepsine uygula" });
    const kaydet = pencere(page).getByRole("button", { name: "Kategoriyi kaydet" });
    // Liste pencereden uzun (gider + transfer seçenekleri): son seçenek görünmüyor ama onay kutusu ve açıklaması görünüyor.
    await expect(secenekler(page).last()).not.toBeInViewport();
    await expect(hepsi).toBeInViewport();
    await expect(pencere(page).getByText("Geçmiş işlemlere de uygulanır, tek tek değiştirdiklerin korunur.")).toBeInViewport();
    await expect(kaydet).toBeInViewport();
    const kutu = (await hepsi.locator("xpath=ancestor::label[1]").boundingBox())!;
    const dugme = (await kaydet.boundingBox())!;
    expect(dugme.y - (kutu.y + kutu.height)).toBeGreaterThanOrEqual(0);
    expect(dugme.y - (kutu.y + kutu.height)).toBeLessThanOrEqual(16);
    // Liste kayınca onay kutusu yerinde kalır.
    await secenekler(page).last().scrollIntoViewIfNeeded();
    await expect(hepsi).toBeInViewport();

    // Radyo düğmesinin dikey ortası yazının dikey ortasıyla aynı (±1 px).
    const fark = await secenekler(page).evaluateAll((e) =>
      e.slice(0, 5).map((r) => {
        const a = r.getBoundingClientRect();
        const b = r.nextElementSibling!.getBoundingClientRect();
        return Math.abs(a.top + a.height / 2 - (b.top + b.height / 2));
      }),
    );
    for (const f of fark) expect(f).toBeLessThanOrEqual(1);
  });
}
