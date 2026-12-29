import { type Page, expect, test } from "@playwright/test";
import { K1, K2, bankalar, gunSonra, hesapAc } from "./hesap.destek";
import { uyari } from "./bugun.destek";

/**
 * Hesap (W8): bağlı bankalar (izin bitişi, yenileme, kaldırma), bankanın izni, kategori kuralları, profil, oturum.
 * Sahte backend D23 kurallarıyla (renew; yeni izin K olunca eski I/01).
 */
test.describe.configure({ timeout: 90_000 });

const pencere = (p: Page) => p.locator("dialog[open]");
const banka = (p: Page, k: string) => bankalar(p).locator(`[data-banka="${k}"]`);

test("liste: bağlı bankalar bitiş ve eşitlemeyle, 7 gün kala kırmızı + İzni yenile; kapananlar kapalı listede; kurallar, profil, bildirimler göstermelik", async ({ page }) => {
  await hesapAc(page);
  const b = bankalar(page);
  await expect(b.locator("ul[aria-label='Bağlı bankalar'] > [data-banka]")).toHaveCount(2);
  await expect(banka(page, "9001")).toContainText("tarihine kadar, eşitleme");
  await expect(banka(page, "9001")).toContainText("Bağlı");
  await expect(banka(page, "9001").getByRole("button", { name: "İzni yenile" })).toHaveCount(0);
  await expect(banka(page, "9003")).toHaveAttribute("data-bitiyor", "");
  await expect(banka(page, "9003")).toContainText("5 gün sonra bitiyor");
  await expect(banka(page, "9003")).toContainText("5 gün kaldı");
  await expect(banka(page, "9003").getByRole("button", { name: "İzni yenile" })).toBeVisible();
  // Anadolu'nun eski (I/01) bağlantısı görünmez; Ege yalnız kapalı listede.
  const kapali = b.locator("[data-kapali]");
  await expect(kapali).not.toHaveAttribute("open", "");
  await expect(kapali.locator("summary")).toHaveText("Kapanan bağlantılar (1)");
  await expect(kapali.locator("[data-banka]")).toHaveCount(1);
  await expect(kapali.locator('[data-banka="9002"]')).toContainText("Bağlantıyı sen kaldırdın");
  await expect(b.getByRole("link", { name: "Banka ekle" })).toHaveAttribute("href", "/banka");

  const k = page.locator("[data-kurallar]");
  await expect(k.locator("[data-kural]")).toHaveCount(2);
  await expect(k.locator(`[data-kural="${K1}"]`)).toContainText("Yeme-içme · İşyeri · 23 hareket");
  await expect(k.locator(`[data-kural="${K2}"]`)).toContainText("Kira · Kişi · 6 hareket");

  const h = page.locator("[data-hesap-ayarlari]");
  await expect(page.locator("[data-profil]")).toContainText("Deneme Kişi+90 555 000 00 01");
  await expect(h.getByRole("link", { name: "SMS kodu ile değiştir" })).toHaveAttribute("href", "/pin-sifirla");
  await expect(h.locator("[data-yakinda] [inert]")).toHaveCount(1);
  await expect(h.getByRole("button", { name: "Çıkış yap" })).toBeVisible();
});

test("izin bitiyor uyarısı bankanın ayrıntısını açar: izinler sade Türkçe, başlangıç/bitiş, hesaplar ve kartlar", async ({ page }) => {
  await hesapAc(page, {
    adres: "/uyarilar",
    bekle: false,
    veri: (a) => {
      a.bugun.uyarilar = [
        uyari({ type: "consent_expiring", severity: "warning", subtype: null, title: "Marmara Bank bağlantınızın süresi doluyor", payload: { consentId: "c", hhsKod: "9003", erisimIzniSonTrh: gunSonra(5) } }),
      ];
    },
  });
  await page.getByRole("link", { name: "İzni yenile" }).click();
  await expect(page).toHaveURL(/\/hesap\?banka=9003$/);
  const p = pencere(page);
  await expect(p.getByRole("heading", { name: "Marmara Bank" })).toBeVisible();
  await expect(p.locator("[data-ayrinti]")).toContainText("5 gün kaldı");
  await expect(p.locator("[data-izinler] li")).toHaveCount(9);
  await expect(p.locator("[data-izinler]")).toContainText("Kart hareketlerin");
  await expect(p.locator("[data-izinler]")).not.toContainText(/\b0\d\b/);
  await expect(p.locator("[data-kapsam] li")).toHaveText(["Esnek Hesap · TR12 **** 0044", "Marmara Kart · •••• 3307"]);
  await page.keyboard.press("Escape");
  await expect(page).toHaveURL(/\/hesap$/);
});

test("yenile (bankanın sayfası): eski izin onaya kadar sürer; onaydan sonra Hesap'ta yeni bitiş, eski izin kapanır", async ({ page }) => {
  const a = await hesapAc(page);
  const eski = [...a.banka.rizalar.values()].find((r) => r.hhsKod === "9003")!;
  await banka(page, "9003").getByRole("button", { name: "İzni yenile" }).click();
  await page.waitForURL(/127\.0\.0\.1:18181\/sahte-banka\/gkd\//);
  // Onaydan önce: eski bağlı, yenisi bekliyor.
  expect(eski.rizaDrm).toBe("K");
  const govde = a.istekler.filter((i) => i.yol === "/consents" && i.yontem === "POST").map((i) => JSON.parse(i.govde));
  expect(govde.at(-1)).toMatchObject({ hhsKod: "9003", renew: true });
  await page.getByRole("button", { name: "Onayla" }).click();
  await page.waitForURL(/\/hesap\?banka=9003&yenileme=tamam$/);
  await expect(pencere(page).locator("[data-yenileme-mesaji]")).toHaveText(/^İznin \d+ \S+ \d{4} tarihine kadar yenilendi\.$/);
  expect(eski).toMatchObject({ rizaDrm: "I", rizaIptDtyKod: "01" });
  await page.keyboard.press("Escape");
  await expect(banka(page, "9003")).toContainText("Bağlı");
  await expect(banka(page, "9003")).not.toHaveAttribute("data-bitiyor", "");
});

test("yenilemeden bankada vazgeçilir: Hesap'ta 'Eski iznin devam ediyor', banka bağlı kalır", async ({ page }) => {
  const a = await hesapAc(page);
  await banka(page, "9003").getByRole("button", { name: "İzni yenile" }).click();
  await page.waitForURL(/127\.0\.0\.1:18181\/sahte-banka\/gkd\//);
  await page.getByRole("button", { name: "Vazgeç" }).click();
  await page.waitForURL(/\/hesap\?banka=9003&yenileme=iptal$/);
  await expect(pencere(page).locator("[data-yenileme-mesaji]")).toContainText("Eski iznin devam ediyor");
  expect([...a.banka.rizalar.values()].filter((r) => r.hhsKod === "9003" && r.rizaDrm === "K")).toHaveLength(1);
});

test("yenile (banka uygulaması): onay beklenir, vazgeç Hesap'a döner; onaylanınca Hesap'ta yenilendi", async ({ page }) => {
  const a = await hesapAc(page);
  await banka(page, "9001").getByRole("button", { name: /ayrıntısı/ }).click();
  await pencere(page).locator("[data-yenile-ayrinti]").click();
  await page.waitForURL(/\/banka\/onay$/);
  await expect(page.getByRole("link", { name: "Vazgeç" })).toHaveAttribute("href", "/hesap?banka=9001&yenileme=iptal");
  a.banka.bankadaOnayla(a.banka.sonRiza()!.id);
  await page.waitForURL(/\/hesap\?banka=9001&yenileme=tamam$/);
  await expect(pencere(page).locator("[data-yenileme-mesaji]")).toContainText("tarihine kadar yenilendi");
});

test("bağlantıyı kaldır: onay metni doğruyu söyler; kaldırınca banka kapalı listeye, diğer ekranların verisi tazelenir", async ({ page }) => {
  const a = await hesapAc(page, { adres: "/", bekle: false });
  await page.locator("nav[aria-label='Ana menü']").getByRole("link", { name: "Hesap" }).click();
  await banka(page, "9003").getByRole("button", { name: /ayrıntısı/ }).click();
  await pencere(page).locator("[data-kaldir]").click();
  const p = pencere(page);
  await expect(p.getByRole("heading")).toHaveText("Marmara Bank bağlantısı kaldırılsın mı?");
  await expect(p).toContainText("günlük limitten, tahminden");
  await expect(p).toContainText("geçmişin silinmez");
  const overviewOnce = a.istekler.filter((i) => i.yol === "/overview").length;
  await p.locator("[data-kaldir-onay]").click();
  await expect(pencere(page)).toHaveCount(0);
  await expect(bankalar(page).locator("[data-bildirim]")).toContainText("Marmara Bank bağlantısı kaldırıldı");
  expect(a.istekler.some((i) => i.yontem === "DELETE" && /^\/consents\/[0-9a-f-]{36}$/.test(i.yol))).toBe(true);
  await expect(bankalar(page).locator("[data-kapali] summary")).toHaveText("Kapanan bağlantılar (2)");
  await page.locator("nav[aria-label='Ana menü']").getByRole("link", { name: "Bugün" }).click();
  await expect.poll(() => a.istekler.filter((i) => i.yol === "/overview").length).toBeGreaterThan(overviewOnce);
});

test("kural sil: kaç hareketin otomatik kategoriye döndüğü yazılır; hepsi silinince kısa metin", async ({ page }) => {
  await hesapAc(page);
  const k = page.locator("[data-kurallar]");
  await k.locator(`[data-sil="${K1}"]`).click();
  await expect(k.locator("[data-bildirim]")).toHaveText("KÖŞEBAŞI KAHVE kuralı silindi. 23 hareket otomatik kategoriye döndü.");
  await expect(k.locator("[data-kural]")).toHaveCount(1);
  await k.locator(`[data-sil="${K2}"]`).click();
  await expect(k.locator("[data-bildirim]")).toContainText("6 hareket");
  await expect(k.locator("[data-kural-yok]")).toBeVisible();
});

test("hata: bağlantılar alınamazsa bölüm hatası ve tekrar dene; kurallar ayrı yüklenir", async ({ page }) => {
  await hesapAc(page, { bekle: false, veri: (a) => a.zorla.set("/consents", { durum: 500, kez: 2 }) });
  await expect(page.getByText("Bankaların alınamadı.")).toBeVisible();
  await expect(page.locator("[data-kural]")).toHaveCount(2);
  await page.getByRole("button", { name: "Tekrar dene" }).click();
  await expect(bankalar(page).locator("[data-banka]").first()).toBeVisible();
});

test("390 px: sayfa ve pencere yatay taşmaz, bölümler alt alta, seçili menü sekmesi görünür; 1440'ta iki sütun", async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await hesapAc(page);
  const tasma = () => page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
  expect(await tasma()).toBeLessThanOrEqual(0);
  const sekme = page.locator("nav[aria-label='Ana menü'] a[aria-current='page']");
  await expect(sekme).toHaveText("Hesap");
  await expect(sekme).toBeInViewport({ ratio: 1 });
  expect(await page.evaluate(() => window.scrollY)).toBe(0);
  const sol = (await bankalar(page).boundingBox())!;
  const sag = (await page.locator("[data-kurallar]").boundingBox())!;
  expect(sag.y).toBeGreaterThan(sol.y + sol.height - 1);
  await banka(page, "9003").getByRole("button", { name: /ayrıntısı/ }).click();
  await expect(pencere(page).locator("[data-kapsam]")).toBeVisible();
  expect(await tasma()).toBeLessThanOrEqual(0);
  await page.keyboard.press("Escape");
  await page.setViewportSize({ width: 1440, height: 900 });
  const sol2 = (await bankalar(page).boundingBox())!;
  const sag2 = (await page.locator("[data-kurallar]").boundingBox())!;
  expect(sag2.x).toBeGreaterThan(sol2.x + sol2.width - 1);
});
