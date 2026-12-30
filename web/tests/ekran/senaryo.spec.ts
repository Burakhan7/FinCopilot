import { expect, test } from "@playwright/test";
import { OTP } from "../destek/sahte-arka-uc";
import { KOKEN, arkaUc } from "./destek";
import { HESAP, KART, satir, satirId } from "./hareketler.destek";
import { dongu, oneriYaniti, plan } from "./kartlar.destek";
import { simulasyon, tahmin } from "./plan.destek";

/**
 * W9 baştan sona senaryo (sahte backend): kayıt → banka bağla → Bugün → hareketin kategorisini düzelt → kart önerisi →
 * harcama denemesi → düzenli ödeme ekle → izni yenile → çıkış. Konsolda hata yok. Aynı akış gerçek ortamda Deniz'le:
 * gercek.spec.ts'teki senaryo.
 */
test.describe.configure({ timeout: 180_000 });

const YENI = "05551112244";
const TCKN = "10000000146";

test("baştan sona: kayıt → banka → Bugün → kategori → kart önerisi → harcama denemesi → düzenli ödeme → izin yenileme → çıkış", async ({ page }) => {
  const hatalar: string[] = [];
  page.on("console", (m) => void (m.type() === "error" && hatalar.push(m.text())));
  page.on("pageerror", (e) => hatalar.push(e.message));

  const a = await arkaUc();
  a.sifirla();
  a.ayar.otpBeklemeMs = 0;
  a.ayar.otpSaatlik = 1000;
  a.bugun.esitleme.atla = true;
  a.banka.veri.accounts = [
    { id: HESAP, hhsKod: "9001", bankName: "Anadolu Bank", hspNoMasked: "TR** **** 1234", name: "Vadesiz", paraBirimi: "TRY", hspTip: null, balance: null },
  ];
  a.banka.veri.cards = [{ id: KART, hhsKod: "9001", bankName: "Anadolu Bank", sonNo: "4821", kartTipi: "K", name: "Bonus Kart", lastStatement: null }];
  a.bugun.hareketler = [satir({ id: satirId(1), title: "Migros" })];
  a.bugun.kartDongu = [dongu({ cardId: KART })];
  a.bugun.odemePlani.set(KART, plan({ cardId: KART }));
  a.bugun.oneri = (g) => oneriYaniti(g);
  a.bugun.tahmin = (n) => tahmin(n, "hepsiArti");
  a.bugun.simulasyon = (g) => simulasyon(g);

  // 1. Kayıt
  await page.goto("/");
  await page.getByRole("link", { name: "Başla" }).click();
  await page.getByLabel("Cep telefonu").fill(YENI);
  await page.getByRole("button", { name: "Kod gönder" }).click();
  await page.getByLabel("Doğrulama kodu (6 hane)").fill(OTP);
  await page.waitForURL(/\/giris\/kayit$/);
  await page.getByLabel("Adın").fill("Senaryo Kullanıcı");
  await page.getByLabel("PIN", { exact: true }).fill("482915");
  await page.getByLabel("PIN tekrar").fill("482915");
  await page.getByRole("button", { name: "Devam et" }).click();
  await page.waitForURL(`${KOKEN}/banka?ilk=1`);

  // 2. Banka bağla (bankanın uygulamasında onay) → ilk eşitleme → Bugün
  await page.locator('[data-banka="9001"]').getByRole("button", { name: "Bağla" }).click();
  await page.getByLabel("T.C. kimlik no").fill(TCKN);
  await page.getByRole("button", { name: "Bankada onaya git" }).click();
  await expect(page.getByRole("heading", { name: "Onay bekleniyor" })).toBeVisible();
  const riza = a.banka.sonRiza("+905551112244")!;
  a.banka.bankadaOnayla(riza.id);
  await expect(page.getByRole("heading", { name: "Hareketlerin geliyor" })).toBeVisible();
  a.banka.ilkYuklemeBitir(riza.id);
  await expect(page.getByRole("heading", { name: "Hareketlerin geldi" })).toBeVisible();
  await page.getByRole("link", { name: "Bugün'e geç" }).click();
  await page.waitForURL(`${KOKEN}/`);
  await expect(page.getByRole("heading", { level: 1 })).toBeVisible();
  await expect(page.locator("main")).not.toContainText("Banka bağla");

  // 3. Hareketin kategorisini düzelt
  await page.getByRole("navigation").getByRole("link", { name: "Hareketler" }).click();
  const tablo = page.getByRole("table", { name: "Hareketler" });
  await tablo.getByRole("link", { name: "Migros" }).click();
  const pencere = page.getByRole("dialog");
  await pencere.getByRole("link", { name: /Değiştir/ }).click();
  await pencere.getByRole("radio", { name: "Giyim" }).check();
  await pencere.getByRole("button", { name: "Kategoriyi kaydet" }).click();
  await expect(pencere).toContainText("Kaydedildi.");
  expect(a.bugun.duzeltmeler).toEqual([{ kind: "card", id: satirId(1), categoryId: 5, applyToMerchant: false }]);
  await page.keyboard.press("Escape");
  await page.keyboard.press("Escape");
  await expect(page.getByRole("dialog")).toHaveCount(0);

  // 4. Kart önerisi
  await page.getByRole("navigation").getByRole("link", { name: "Kartlar" }).click();
  const oneri = page.locator("[data-oneri]");
  await oneri.getByLabel("Tutar").fill("6.000");
  await expect(oneri).toContainText("Bu kartla alabilirsin");

  // 5. Harcama denemesi
  await page.getByRole("navigation").getByRole("link", { name: "Plan" }).click();
  const sim = page.locator("[data-simulasyon]");
  await sim.getByLabel("Tutar").fill("12.000");
  await sim.getByRole("button", { name: "Dene" }).click();
  await expect(sim.locator("[data-cevap]")).toBeVisible();

  // 6. Düzenli ödeme ekle
  await page.getByRole("navigation").getByRole("link", { name: "Takvim" }).click();
  const duzenli = page.locator("[data-duzenli-bolumu]");
  await duzenli.locator("[data-ekle]").click();
  const ekle = page.locator("dialog[open]");
  await ekle.getByLabel("Ad", { exact: true }).fill("Okul servisi");
  await ekle.getByLabel("Tür").selectOption("bill");
  await ekle.getByLabel("Tutar").fill("1.250");
  await ekle.getByLabel("Sıklık").selectOption("30");
  const sonraki = new Date(Date.now() + 20 * 86_400_000).toLocaleDateString("sv-SE", { timeZone: "Europe/Istanbul" });
  await ekle.getByLabel("Sonraki tarih").fill(sonraki);
  await ekle.locator("[data-ekle-kaydet]").click();
  await expect(page.locator("dialog[open]")).toHaveCount(0);
  await expect(duzenli.locator('[data-grup="gider"]')).toContainText("Okul servisi");

  // 7. İzni yenile (bankanın sayfasında onay; eski izin onaya kadar sürer)
  await page.getByRole("navigation").getByRole("link", { name: "Hesap" }).click();
  await page.locator('[data-bankalar] [data-banka="9001"]').getByRole("button").first().click();
  await page.getByRole("dialog").getByRole("button", { name: "İzni yenile" }).click();
  if (!/sahte-banka\/gkd\//.test(page.url())) {
    // Uygulamadan onay (A): bildirim yerine bağlantıyla devam.
    await page.getByRole("button", { name: /bağlantıyla aç/ }).click();
  }
  await page.waitForURL(/127\.0\.0\.1:18181\/sahte-banka\/gkd\//);
  expect(riza.rizaDrm).toBe("K");
  await page.getByRole("button", { name: "Onayla" }).click();
  await page.waitForURL(/\/hesap\?banka=9001&yenileme=tamam$/);
  await expect(page.locator("[data-yenileme-mesaji]")).toHaveText(/^İznin \d+ \S+ \d{4} tarihine kadar yenilendi\.$/);
  expect(riza).toMatchObject({ rizaDrm: "I", rizaIptDtyKod: "01" });
  await page.keyboard.press("Escape");

  // 8. Çıkış
  await page.getByRole("button", { name: "Çıkış yap" }).click();
  await page.getByRole("dialog").getByRole("button", { name: "Çıkış yap" }).click();
  await page.waitForURL(/\/giris$/);

  expect(hatalar, "konsol hataları").toEqual([]);
});
