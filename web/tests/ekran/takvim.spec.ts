import { type Page, expect, test } from "@playwright/test";
import { uyari } from "./bugun.destek";
import { HESAP, K, KART, gun, takvimAc } from "./takvim.destek";

/** Takvim (W7): önümüzdeki ödemeler, taksit takvimi, düzenli ödemeler (ekle, düzenle, reddet/geri al, sil), hâller, uyarı hedefi. */

const NB = "\u00a0";
const tl = (s: string) => s.replace(/ ₺/g, `${NB}₺`);
const odemeler = (p: Page) => p.locator("[data-odemeler-bolumu]");
const duzenli = (p: Page) => p.locator("[data-duzenli-bolumu]");
const pencere = (p: Page) => p.locator("dialog[open]");

test("ana akış: ödemeler toplamla, eksik kira Plan'a, kart ödemesi karta; taksitler; düzenli kalemler gruplu ve etiketli", async ({ page }) => {
  const a = await takvimAc(page);
  const o = odemeler(page);
  await expect(o.locator("[data-odeme-toplami]")).toHaveText(tl("3 ödeme, toplam 27.750,50 ₺"));
  await expect(o.locator("[data-olay]")).toHaveCount(4);
  // Eksik kira: kırmızı, Bugün'le aynı metin, Plan'a hesabıyla.
  const kira = o.locator("[data-olay][data-risk]");
  await expect(kira).toHaveCount(1);
  await expect(kira).toContainText(tl("3.250,00 ₺ eksik"));
  await expect(kira.locator("[data-hedef]")).toHaveAttribute("href", `/plan?hesap=${HESAP}`);
  await expect(o.locator(`[data-hedef="/kartlar/${KART}"]`)).toHaveText("Kartı gör");
  await expect(o.locator('[data-olay="gelir"]')).toContainText(tl("+42.000,00 ₺"));

  // 60 gün: adreste, kasko da girer.
  await o.locator('[data-ufuk-dugme="60"]').click();
  await expect(page).toHaveURL(/\/takvim\?gun=60$/);
  await expect(o.locator("[data-odeme-toplami]")).toHaveText(tl("4 ödeme, toplam 33.750,50 ₺"));

  // Taksitler: aylar DTO toplamıyla, alışveriş bir kez, açıklanamayan fark ve not.
  const t = page.locator("[data-taksit-bolumu]");
  await expect(t.locator("[data-ay]")).toHaveCount(3);
  await expect(t.locator("[data-alisverisler]")).toContainText("Teknosa");
  await expect(t.locator("[data-alisverisler]")).toContainText("3/6");
  await expect(t.locator("[data-aciklanamayan]")).toContainText("İade edilmiş olabilir.");
  await expect(t.locator("[data-taksit-notlari]")).toHaveText("Bir taksit tutarı bankanın planından hesaplandı.");

  // Düzenli: gelir/gider ayrı, otomatik bulunan soru sormaz (etiket), fiyat artışı görünür, kendi aktarımı sakin, reddedilen kapalı.
  const d = duzenli(page);
  await expect(d.locator('[data-grup="gelir"] [data-kalem]')).toHaveCount(1);
  await expect(d.locator('[data-grup="gider"] [data-kalem]')).toHaveCount(3);
  await expect(d.locator(`[data-kalem="${K.netflix}"]`)).toHaveAttribute("data-fiyat-artisi", "");
  await expect(d.locator(`[data-kalem="${K.netflix}"]`)).toContainText("Fiyat arttı");
  await expect(d.locator(`[data-kalem="${K.netflix}"]`)).toContainText(tl("199,99 ₺ yerine 229,99 ₺"));
  await expect(d.locator(`[data-kalem="${K.maas}"]`)).toContainText("Otomatik bulundu");
  await expect(d.locator(`[data-kalem="${K.kendi}"]`)).toContainText("Tahmine girmiyor");
  await expect(d.locator("[data-reddedilenler]")).not.toHaveAttribute("open", "");
  await expect(d.getByRole("button", { name: /onayla|düzenli mi/i })).toHaveCount(0);
  expect(a.istekler.some((i) => i.yol.startsWith("/recurring?") && i.yol.includes("includeRejected=true"))).toBe(true);
});

test("ekle: form backend kurallarıyla; kayıttan sonra kalem listede ve günlük limit, tahmin, ödemeler tazelenir", async ({ page }) => {
  const a = await takvimAc(page);
  const d = duzenli(page);
  await d.locator("[data-ekle]").click();
  const p = pencere(page);
  await p.getByLabel("Tür").selectOption("salary");
  await expect(p.getByLabel("Yön")).toHaveValue("A");
  await p.getByLabel("Tür").selectOption("bill");
  await expect(p.getByLabel("Yön")).toHaveValue("B");
  // Eksik alanlar: istek gitmez.
  await p.locator("[data-ekle-kaydet]").click();
  await expect(p.locator("[data-pencere-hatasi]")).toHaveText("Bir ad yaz.");
  await p.getByLabel("Ad", { exact: true }).fill("Okul servisi");
  await p.getByLabel("Tutar").fill("1.250,50");
  await p.getByLabel("Sıklık").selectOption("30");
  await p.getByLabel("Sonraki tarih").fill(gun(-1));
  await p.locator("[data-ekle-kaydet]").click();
  await expect(p.locator("[data-pencere-hatasi]")).toHaveText("Sonraki tarih bugünden önce olamaz.");
  expect(a.istekler.filter((i) => i.yontem === "POST" && i.yol === "/recurring")).toHaveLength(0);

  const once = { limit: a.sayi("/safe-to-spend"), yuk: a.sayi("/obligations"), tahmin: a.sayi("/forecast") };
  await p.getByLabel("Sonraki tarih").fill(gun(31));
  await p.locator("[data-ekle-kaydet]").click();
  await expect(pencere(page)).toHaveCount(0);
  const govde = JSON.parse(a.istekler.find((i) => i.yontem === "POST" && i.yol === "/recurring")!.govde);
  expect(govde).toEqual({ name: "Okul servisi", type: "bill", amount: 1250.5, periodDays: 30, nextExpectedDate: gun(31), direction: "B" });
  await expect(d.locator('[data-grup="gider"]')).toContainText("Okul servisi");
  await expect(d.locator("[data-bildirim]")).toContainText("Okul servisi eklendi");
  expect(a.sayi("/obligations")).toBeGreaterThan(once.yuk);
  expect(a.sayi("/forecast")).toBeGreaterThan(once.tahmin);
  // Bugün'e gidince günlük limit yeniden sorulur (önbellek bayat).
  await page.getByRole("link", { name: "Bugün" }).first().click();
  await expect.poll(() => a.sayi("/safe-to-spend")).toBeGreaterThan(once.limit);
});

test("düzenle: satır adreste açılır, yalnız değişen alan gider; kapatınca adres temizlenir", async ({ page }) => {
  const a = await takvimAc(page);
  await duzenli(page).locator(`[data-kalem="${K.kira}"]`).getByRole("button").click();
  await expect(page).toHaveURL(new RegExp(`/takvim\\?kalem=${K.kira}$`));
  const p = pencere(page);
  await expect(p.locator("[data-kaydet]")).toBeDisabled();
  await p.getByLabel("Tutar").fill("15.000");
  await p.locator("[data-kaydet]").click();
  await expect(pencere(page)).toHaveCount(0);
  await expect(page).toHaveURL(/\/takvim$/);
  const put = a.istekler.find((i) => i.yontem === "PUT" && i.yol === `/recurring/${K.kira}`)!;
  expect(JSON.parse(put.govde)).toMatchObject({ expectedAmount: 15_000 });
  expect(JSON.parse(put.govde).name ?? null).toBeNull();
  await expect(duzenli(page).locator(`[data-kalem="${K.kira}"]`)).toContainText(tl("15.000,00 ₺"));
});

test("reddet: 'Bu düzenli değil' kalemi kapalı listeye alır; geri al öneriye döndürür", async ({ page }) => {
  await takvimAc(page, { adres: `/takvim?kalem=${K.netflix}` });
  const p = pencere(page);
  await expect(p.locator(`[data-kalem-penceresi="${K.netflix}"]`)).toBeVisible();
  await expect(p.locator("[data-sil]")).toHaveCount(0);
  await p.locator("[data-reddet]").click();
  await expect(pencere(page)).toHaveCount(0);
  const d = duzenli(page);
  await expect(d.locator('[data-grup="gider"]')).not.toContainText("Netflix");
  const r = d.locator("[data-reddedilenler]");
  await expect(r.locator("summary")).toHaveText("Düzenli değil dediklerin (2)");
  await r.locator("summary").click();
  await r.locator(`[data-geri-al="${K.netflix}"]`).click();
  await expect(d.locator('[data-grup="gider"]')).toContainText("Netflix");
  await expect(r.locator("summary")).toHaveText("Düzenli değil dediklerin (1)");
});

test("elle eklenen sil; kendi aktarımında düzenleme yok, reddedilebilir", async ({ page }) => {
  await takvimAc(page, { adres: `/takvim?kalem=${K.spor}` });
  const p = pencere(page);
  await expect(p.locator("[data-reddet]")).toHaveCount(0);
  await p.locator("[data-sil]").click();
  await expect(pencere(page)).toHaveCount(0);
  await expect(duzenli(page).locator(`[data-kalem="${K.spor}"]`)).toHaveCount(0);
  await expect(duzenli(page).locator("[data-bildirim]")).toHaveText("Spor salonu silindi.");

  await duzenli(page).locator(`[data-kalem="${K.kendi}"]`).getByRole("button").click();
  await expect(pencere(page)).toContainText("Tahmine girmiyor");
  await expect(pencere(page).getByLabel("Tutar")).toHaveCount(0);
  await expect(pencere(page).locator("[data-reddet]")).toBeVisible();
});

test("hata: düzenli ödemeler gelmezse yalnız o bölüm hata verir; kayıt hatası pencerede kalır", async ({ page }) => {
  const a = await takvimAc(page, {
    bekle: false,
    veri: (_, a) => {
      a.zorla.set("/recurring", { durum: 500, kez: 2 });
      a.zorla.set(`/recurring/${K.kira}`, { durum: 500 });
    },
  });
  await expect(page.getByText("Düzenli ödemeler alınamadı.")).toBeVisible();
  await expect(odemeler(page).locator("[data-olay]")).toHaveCount(4);
  await page.getByRole("button", { name: "Tekrar dene" }).click();
  await duzenli(page).locator(`[data-kalem="${K.kira}"]`).getByRole("button").click();
  await pencere(page).getByLabel("Ad", { exact: true }).fill("Ev kirası");
  await pencere(page).locator("[data-kaydet]").click();
  await expect(pencere(page).locator("[data-pencere-hatasi]")).not.toBeEmpty();
  await expect(pencere(page)).toHaveCount(1);
  expect(a.istekler.filter((i) => i.yontem === "PUT").length).toBe(1);
});

test("taksit yok ve ödeme yok: kısa metinler", async ({ page }) => {
  await takvimAc(page, {
    veri: (b) => {
      b.yukumlulukler = [];
      b.taksitTakvimi = { ...b.taksitTakvimi, total: 0, unexplainedCount: 0, months: [], notes: [] };
    },
  });
  await expect(odemeler(page).locator("[data-odeme-toplami]")).toHaveText("Önümüzdeki 30 günde bilinen bir ödeme yok.");
  await expect(page.locator("[data-taksit-yok]")).toHaveText("Önümüzdeki 6 ayda kartlarına düşecek taksit yok.");
});

test("uyarı hedefi: fiyat artışı uyarısı Takvim'de ilgili kalemi açar (maaş uyarısı aynı yoldan, birim testinde)", async ({ page }) => {
  await takvimAc(page, {
    adres: "/uyarilar",
    bekle: false,
    veri: (b) => {
      b.uyarilar = [
        uyari({ type: "subscription_price_increase", severity: "info", title: "Netflix zam yaptı", payload: { itemId: K.netflix, oldAmount: 199.99, newAmount: 229.99, yearlyImpact: 360 } }),
      ];
    },
  });
  await page.getByRole("link", { name: "Aboneliği gör" }).click();
  await expect(page).toHaveURL(new RegExp(`/takvim\\?kalem=${K.netflix}$`));
  await expect(pencere(page).locator(`[data-kalem-penceresi="${K.netflix}"]`)).toBeVisible();
});

test("390 px: sayfa yatay taşmaz, bölümler alt alta; 1440'ta iki sütun", async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await takvimAc(page);
  await expect(odemeler(page).locator("[data-olay]")).toHaveCount(4);
  expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBeLessThanOrEqual(0);
  const sol = (await odemeler(page).boundingBox())!;
  const sag = (await duzenli(page).boundingBox())!;
  expect(sag.y).toBeGreaterThan(sol.y + sol.height - 1);
  await duzenli(page).locator("[data-ekle]").click();
  expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBeLessThanOrEqual(0);
  await page.keyboard.press("Escape");
  await page.setViewportSize({ width: 1440, height: 900 });
  const sol2 = (await odemeler(page).boundingBox())!;
  const sag2 = (await duzenli(page).boundingBox())!;
  expect(sag2.x).toBeGreaterThan(sol2.x + sol2.width - 1);
});
