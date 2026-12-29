import { type Page, expect, test } from "@playwright/test";
import { OTP, PIN, TELEFON } from "../destek/sahte-arka-uc";
import { GORUNTU, KOKEN, apiIleGiris, arkaUc, hidrasyonIzle, kilitliYap, tuslaGir, tuslarHazir, yaziTipiHazir } from "./destek";

/**
 * W1 giriş ekranları, sahte backend'le (gerçek backend kuralları: tests/destek/sahte-arka-uc.ts). Ekran kilidi bu
 * sunucuda 30 sn (playwright.config.ts).
 */
// Kilit ve iki sekme testleri 30 sn kilidi bekler.
test.describe.configure({ timeout: 120_000 });

const YENI = "05551112233";
const YENI_E164 = "+905551112233";

test.beforeEach(async () => {
  const a = await arkaUc();
  a.sifirla();
  a.ayar.otpBeklemeMs = 0;
  a.ayar.otpSaatlik = 1000;
});

/** Adres çubuğu, depolama, konsol ve istek adresleri: numara, bilet, PIN yok. */
function sizintiIzle(page: Page) {
  const adresler: string[] = [];
  const konsol: string[] = [];
  page.on("framenavigated", (f) => adresler.push(f.url()));
  page.on("request", (r) => adresler.push(r.url()));
  page.on("console", (m) => konsol.push(m.text()));
  return async (gizliler: string[]) => {
    const depo = await page.evaluate(() => JSON.stringify({ l: { ...localStorage }, s: { ...sessionStorage }, c: document.cookie }));
    for (const g of gizliler) {
      for (const a of adresler) expect(decodeURIComponent(a), `adres: ${a}`).not.toContain(g);
      for (const k of konsol) expect(k).not.toContain(g);
      expect(depo).not.toContain(g);
    }
  };
}

async function telefonGir(page: Page, telefon: string) {
  await page.getByLabel("Cep telefonu").fill(telefon);
  await page.getByRole("button", { name: "Kod gönder" }).click();
  await page.waitForURL(/\/(giris|pin-sifirla)\/kod$/);
}

async function koduGir(page: Page, kod = OTP) {
  await page.getByLabel("Doğrulama kodu (6 hane)").fill(kod);
}

const sayac = (page: Page) => page.getByTestId("pin-sayac");
/** Ekranın hata mesajı (Next'in sayfa duyurucusu da role=alert; o hariç). */
const uyari = (page: Page) => page.locator("main [role=alert], dialog [role=alert]");
/** Oturum kapısının dinleyicileri kuruldu (hydrate oldu). */
const kapiHazir = (page: Page) => page.waitForFunction(() => document.documentElement.dataset.oturumKapisi === "hazir");

test.describe("akış", () => {
  test("kayıt: karşılama → telefon → kod → ad + PIN iki kez → banka bağlama (atlanabilir) → Bugün; sır adreste/depoda/konsolda yok", async ({ page }) => {
    const denetle = sizintiIzle(page);
    await page.goto("/");
    await expect(page).toHaveURL(/\/giris$/);
    await page.getByRole("link", { name: "Başla" }).click();
    await telefonGir(page, YENI);
    await expect(page.getByText("+90 555 ••• 22 33 numarasına gönderdik.")).toBeVisible();
    await koduGir(page);
    await page.waitForURL(/\/giris\/kayit$/);

    // Ad zorunlu, kolay PIN ve uyuşmayan tekrar istemcide yakalanır (backend'e gitmez).
    await page.getByLabel("Adın").fill("T");
    await page.getByLabel("PIN", { exact: true }).fill("123456");
    await page.getByLabel("PIN tekrar").fill("123456");
    await page.getByRole("button", { name: "Devam et" }).click();
    await expect(page.getByText("Adını yaz (en az 2 karakter).")).toBeVisible();
    await expect(page.getByText("PIN çok kolay tahmin edilebilir")).toBeVisible();
    expect((await arkaUc()).sayi("/auth/register")).toBe(0);

    await page.getByLabel("Adın").fill("Test Kullanıcı");
    await page.getByLabel("PIN", { exact: true }).fill("482915");
    await page.getByLabel("PIN tekrar").fill("482916");
    await page.getByRole("button", { name: "Devam et" }).click();
    await expect(page.getByText("PIN'ler aynı değil.")).toBeVisible();
    await page.getByLabel("PIN tekrar").fill("482915");
    await page.getByRole("button", { name: "Devam et" }).click();
    await page.waitForURL(`${KOKEN}/banka?ilk=1`);
    await expect(page.getByRole("heading", { name: "Bankanı bağla" })).toBeVisible();
    await page.getByRole("link", { name: "Şimdilik geç" }).click();
    await page.waitForURL(`${KOKEN}/`);
    await expect(page.getByRole("link", { name: "FinCopilot, Bugün" })).toBeVisible();
    expect((await arkaUc()).kullanicilar.get(YENI_E164)?.ad).toBe("Test Kullanıcı");
    await denetle([YENI_E164, YENI, "5551112233", "482915", "482916"]);
  });

  test("PIN kutuları parola alanı değil (kaydetme önerisi yok), maskeli", async ({ page }) => {
    await page.goto("/giris/telefon");
    await telefonGir(page, YENI);
    await koduGir(page);
    await page.waitForURL(/\/giris\/kayit$/);
    await expect(page.locator('input[type="password"]')).toHaveCount(0);
    const pin = page.getByLabel("PIN", { exact: true });
    await expect(pin).toHaveAttribute("autocomplete", "off");
    expect(await pin.evaluate((e) => getComputedStyle(e).getPropertyValue("-webkit-text-security"))).toBe("disc");
  });

  test("giriş: dönüş sayfasına; klavyeyle PIN; sayfa yenilenince akış sürer", async ({ page }) => {
    const denetle = sizintiIzle(page);
    await page.goto("/kartlar");
    await expect(page).toHaveURL(/\/giris\?donus=%2Fkartlar$/);
    await page.getByRole("link", { name: "Hesabım var, giriş yap" }).click();
    await telefonGir(page, "0555 000 00 01");
    await page.reload();
    await expect(page).toHaveURL(/\/giris\/kod$/);
    await koduGir(page);
    await page.waitForURL(/\/giris\/pin$/);
    await page.reload();
    await expect(page.getByRole("heading", { name: "PIN'ini gir" })).toBeVisible();
    await tuslarHazir(page);
    await page.keyboard.type(PIN.slice(0, 3));
    await expect(sayac(page)).toHaveText("3 / 6 hane girildi");
    await page.keyboard.press("Backspace");
    await expect(sayac(page)).toHaveText("2 / 6 hane girildi");
    await page.keyboard.type(PIN.slice(2));
    await page.waitForURL(`${KOKEN}/kartlar`);
    await denetle([TELEFON, "5550000001", PIN]);
  });

  test("yapıştırılan PIN ve kod çalışır; ekran okuyucu yalnız hane sayısını duyurur", async ({ page }) => {
    await page.goto("/giris/telefon");
    await telefonGir(page, TELEFON);
    await koduGir(page);
    await page.waitForURL(/\/giris\/pin$/);
    await tuslarHazir(page);
    // Noktalar erişilebilirlik ağacında yok; canlı bölge yalnız sayı.
    await expect(page.locator('[aria-hidden="true"] i').first()).toBeAttached();
    await page.evaluate((pin) => {
      const v = new DataTransfer();
      v.setData("text", pin);
      window.dispatchEvent(new ClipboardEvent("paste", { clipboardData: v, bubbles: true }));
    }, PIN);
    await page.waitForURL(`${KOKEN}/`);
  });

  test("dış dönüş adresi kabul edilmez; giriş yapmış kullanıcı giriş ekranlarını görmez", async ({ page }) => {
    await page.goto("/giris?donus=%2F%2Fkotu.example");
    await page.getByRole("link", { name: "Başla" }).click();
    await telefonGir(page, TELEFON);
    await koduGir(page);
    await page.waitForURL(/\/giris\/pin$/);
    await tuslaGir(page, PIN);
    await page.waitForURL(`${KOKEN}/`);
    for (const y of ["/giris", "/giris/telefon", "/giris/pin", "/kilit"]) {
      await page.goto(y);
      await expect(page, y).toHaveURL(`${KOKEN}/`);
    }
  });

  test("çift gönderim yok: istek sürerken ek tuş ve ikinci deneme gitmez", async ({ page }) => {
    const a = await arkaUc();
    await page.goto("/giris/telefon");
    await telefonGir(page, TELEFON);
    await koduGir(page);
    await page.waitForURL(/\/giris\/pin$/);
    a.gecikme.giris = 1500;
    await tuslarHazir(page);
    await page.keyboard.type(PIN);
    await page.keyboard.type("1");
    await page
      .getByRole("button", { name: "2", exact: true })
      .click({ timeout: 300 })
      .catch(() => {}); // tuşlar kapalı
    await page.waitForURL(`${KOKEN}/`);
    expect(a.sayi("/auth/login")).toBe(1);
    expect(a.sayi("/auth/otp/verify")).toBe(1);
  });

  test("süresi dolan kod ve bilet: açıklamayla telefon adımına", async ({ page }) => {
    const a = await arkaUc();
    a.ayar.otpOmruMs = 2_000;
    await page.goto("/giris/telefon");
    await telefonGir(page, TELEFON);
    await expect(page.getByText("Kodun süresi doldu. Yeni kod iste.")).toBeVisible({ timeout: 5_000 });
    await page.reload();
    await expect(page).toHaveURL(/\/giris\/telefon\?neden=kod$/);
    await expect(page.getByText("Kodun süresi doldu. Numaranı kontrol edip yeni kod iste.")).toBeVisible();
    // Numara korunur ("Numarayı değiştir" gibi), adreste yok.
    await expect(page.getByLabel("Cep telefonu")).toHaveValue("0555 000 00 01");

    a.ayar.otpOmruMs = 180_000;
    a.ayar.biletOmruMs = 2_000;
    await page.getByRole("button", { name: "Kod gönder" }).click();
    await koduGir(page);
    await page.waitForURL(/\/giris\/pin$/);
    await page.waitForTimeout(2_200);
    await page.reload();
    await expect(page).toHaveURL(/\/giris\/telefon\?neden=bilet$/);
    await expect(page.getByText("SMS doğrulamasının süresi doldu. Yeni kod iste.")).toBeVisible();
  });
});

test.describe("hata kodları", () => {
  async function pinEkranina(page: Page) {
    await page.goto("/giris/telefon");
    await telefonGir(page, TELEFON);
    await koduGir(page);
    await page.waitForURL(/\/giris\/pin$/);
  }

  test("invalid_credentials: sabit metin, PIN temizlenir, numara kalır; 5. yanlışta account_locked: mesaj + sıfırlama, yönlendirme yok", async ({ page }) => {
    await pinEkranina(page);
    await tuslaGir(page, "000000");
    await expect(uyari(page)).toHaveText("Telefon numarası veya PIN hatalı.");
    await expect(sayac(page)).toHaveText("0 / 6 hane girildi");
    await expect(page.getByText("+90 555 ••• 00 01 numarasıyla giriş yapıyorsun.")).toBeVisible();
    for (let i = 0; i < 4; i++) await tuslaGir(page, "000000");
    await expect(uyari(page)).toContainText("Çok fazla hatalı PIN. 15 dakika sonra");
    await expect(page).toHaveURL(/\/giris\/pin$/);
    await expect(page.getByRole("button", { name: "5", exact: true })).toBeDisabled();
    await page.getByRole("link", { name: "PIN'imi unuttum, SMS ile sıfırla" }).click();
    // Sıfırlama sayfasına bu sunucuda ilk geçiş: geliştirme sunucusu sayfayı o an derleyebilir (5 sn'yi aşabiliyor).
    await expect(page).toHaveURL(/\/pin-sifirla$/, { timeout: 15_000 });
  });

  test("otp_invalid: mesaj, kod temizlenir; otp_cooldown ve otp_rate_limited yeniden gönderimde", async ({ page }) => {
    const a = await arkaUc();
    await page.goto("/giris/telefon");
    await telefonGir(page, TELEFON);
    await koduGir(page, "000000");
    await expect(uyari(page)).toHaveText("Doğrulama kodu hatalı veya süresi dolmuş.");
    await expect(page.getByLabel("Doğrulama kodu (6 hane)")).toHaveValue("");
    // 60 sn beklemesi istemcide; bekleme bitmiş gibi davranan sunucu yanıtları zorlanır.
    await expect(page.getByText(/Yeni kod için \d:\d\d bekle\./)).toBeVisible();
    await page.evaluate(() => {
      const now = performance.now.bind(performance);
      performance.now = () => now() + 61_000;
    });
    await page.getByRole("button", { name: "Kodu yeniden gönder" }).click({ timeout: 3_000 });
    await expect(page.getByText("Yeni kodu gönderdik.")).toBeVisible();
    a.zorla.set("/auth/otp", { durum: 429, code: "otp_cooldown", title: "Yeni kod istemeden önce biraz bekleyin.", kez: 1 });
    await page.evaluate(() => {
      const now = performance.now.bind(performance);
      performance.now = () => now() + 61_000;
    });
    await page.getByRole("button", { name: "Kodu yeniden gönder" }).click({ timeout: 3_000 });
    await expect(uyari(page)).toHaveText("Yeni kod istemeden önce biraz bekleyin.");
    a.zorla.set("/auth/otp", { durum: 429, code: "otp_rate_limited", title: "Çok fazla kod istendi. Daha sonra tekrar deneyin.", kez: 1 });
    await page.getByRole("button", { name: "Kodu yeniden gönder" }).click();
    await expect(uyari(page)).toHaveText("Çok fazla kod istendi. Daha sonra tekrar deneyin.");
    await expect(page.getByRole("button", { name: "Kodu yeniden gönder" })).toHaveCount(0);
  });

  test("verification_invalid, bilet çerezi yok (flow_expired) ve device_verification_required: doğru adım ve metin", async ({ page, context }) => {
    const a = await arkaUc();
    await pinEkranina(page);
    a.zorla.set("/auth/login", { durum: 400, code: "verification_invalid", title: "SMS doğrulamasının süresi dolmuş. Yeni kod isteyin.", kez: 1 });
    await tuslaGir(page, PIN);
    await expect(page).toHaveURL(/\/giris\/telefon\?neden=bilet$/);
    await expect(page.getByText("SMS doğrulamasının süresi doldu. Yeni kod iste.")).toBeVisible();

    await page.getByRole("button", { name: "Kod gönder" }).click();
    await koduGir(page);
    await page.waitForURL(/\/giris\/pin$/);
    await context.clearCookies({ name: "fc_bilet" });
    await tuslaGir(page, PIN);
    await expect(page).toHaveURL(/\/giris\/telefon\?neden=bilet$/);

    await page.getByRole("button", { name: "Kod gönder" }).click();
    await koduGir(page);
    await page.waitForURL(/\/giris\/pin$/);
    a.zorla.set("/auth/login", { durum: 403, code: "device_verification_required", title: "Yeni cihaz: SMS ile doğrulama gerekli.", kez: 1 });
    await tuslaGir(page, PIN);
    await expect(page).toHaveURL(/\/giris\/telefon\?neden=cihaz$/);
    await expect(page.getByText("Bu tarayıcıdan ilk kez giriyorsun")).toBeVisible();
  });

  test("phone_already_registered: aynı biletle PIN ekranına", async ({ page }) => {
    const a = await arkaUc();
    await page.goto("/giris/telefon");
    await telefonGir(page, YENI);
    await koduGir(page);
    await page.waitForURL(/\/giris\/kayit$/);
    a.kullaniciEkle(YENI_E164, "482915", "Test Başka Sekme");
    await page.getByLabel("Adın").fill("Test Kullanıcı");
    await page.getByLabel("PIN", { exact: true }).fill("482915");
    await page.getByLabel("PIN tekrar").fill("482915");
    await page.getByRole("button", { name: "Devam et" }).click();
    await expect(page).toHaveURL(/\/giris\/pin\?neden=kayitli$/);
    await expect(page.getByText("Bu numara zaten kayıtlı. PIN'inle giriş yap.")).toBeVisible();
    await tuslaGir(page, "482915");
    await page.waitForURL(`${KOKEN}/`);
  });

  test("backend_unavailable: girilen kalır, Tekrar dene; PIN isteği kendiliğinden tekrarlanmaz", async ({ page }) => {
    const a = await arkaUc();
    await pinEkranina(page);
    a.zorla.set("/auth/login", { durum: 0, kopar: true, kez: 1 });
    await tuslaGir(page, PIN);
    await expect(uyari(page)).toContainText("Sunucuya şu an ulaşılamıyor");
    await expect(sayac(page)).toHaveText("6 / 6 hane girildi");
    await page.waitForTimeout(1_500);
    expect(a.sayi("/auth/login")).toBe(1);
    await page.getByRole("button", { name: "Tekrar dene" }).click();
    await page.waitForURL(`${KOKEN}/`);
    expect(a.sayi("/auth/login")).toBe(2);
  });

  test("ağ hatası: numara kalır, Tekrar dene", async ({ page, context }) => {
    await page.goto("/giris/telefon");
    await page.getByLabel("Cep telefonu").fill(TELEFON);
    await context.setOffline(true);
    await page.getByRole("button", { name: "Kod gönder" }).click();
    await expect(uyari(page)).toContainText("Bağlantı kurulamadı");
    await expect(page.getByLabel("Cep telefonu")).toHaveValue(TELEFON);
    await context.setOffline(false);
    await page.getByRole("button", { name: "Tekrar dene" }).click();
    await page.waitForURL(/\/giris\/kod$/);
  });

  test("kilitte invalid_pin: kalan hak backend'den, PIN temizlenir; invalid_refresh_token: girişe", async ({ page, context }) => {
    const a = await arkaUc();
    await apiIleGiris(page.request);
    await kilitliYap(context);
    await page.goto("/kartlar");
    await expect(page).toHaveURL(/\/kilit\?donus=%2Fkartlar$/);
    await expect(page.getByRole("heading", { name: "Tekrar hoş geldin, Deneme" })).toBeVisible();
    await tuslaGir(page, "000000");
    await expect(uyari(page)).toHaveText("PIN hatalı. 4 deneme hakkın kaldı.");
    await expect(sayac(page)).toHaveText("0 / 6 hane girildi");
    await tuslaGir(page, PIN);
    await page.waitForURL(`${KOKEN}/kartlar`);

    await kilitliYap(context);
    await page.goto("/");
    await expect(page).toHaveURL(/\/kilit$/);
    a.oturumlariKapat("revoked");
    await tuslaGir(page, PIN);
    await page.waitForURL(/\/giris$/);
    expect((await context.cookies()).some((c) => c.name === "fc_rt")).toBe(false);
  });
});

test.describe("koruma", () => {
  test("kilitliyken menüden geçiş: korumalı sayfa bir an bile görünmez", async ({ page, context }) => {
    await apiIleGiris(page.request);
    // Her belgede (tam yükleme olsa da) "Kartlar" başlığı bir an bile görünürse sekme deposuna yazılır.
    await page.addInitScript(() => {
      new MutationObserver(() => {
        const h = [...document.querySelectorAll("h1")].find((x) => x.textContent?.includes("Kartlar"));
        if (h && h.checkVisibility()) sessionStorage.setItem("goruldu", "1");
      }).observe(document, { subtree: true, childList: true, characterData: true });
    });
    await page.goto("/");
    await kapiHazir(page);
    await kilitliYap(context);
    await page.getByRole("link", { name: "Kartlar" }).first().click();
    // Tıklamanın etkinlik bildirimi 423 alıp önce kilitleyebilir (dönüş o zaman /): ikisi de doğru.
    await page.waitForURL(/\/kilit/);
    await expect(page.getByRole("heading", { name: /Tekrar hoş geldin/ })).toBeVisible();
    expect(await page.evaluate(() => sessionStorage.getItem("goruldu"))).toBeNull();
  });

  test("hareketsizlikte kendiliğinden kilit (423 beklenmez); geri tuşu eski sayfayı göstermez", async ({ page }) => {
    await apiIleGiris(page.request);
    await page.goto("/");
    await page.getByRole("link", { name: "Kartlar" }).first().click();
    await page.waitForURL(/\/kartlar$/);
    // Kartlar ekranının kendi istekleri (W5: /cards/cycles, /cards) bitince sayılır.
    await page.waitForLoadState("networkidle");
    const once = (await arkaUc()).istekler.length;
    await page.waitForURL(/\/kilit\?donus=%2Fkartlar$/, { timeout: 40_000 });
    // Kilide geçiş backend'e istek atmadan (yalnız BFF'nin çerez denetimi).
    expect((await arkaUc()).istekler.length).toBe(once);
    await page.goBack();
    await expect(page).toHaveURL(/\/kilit/);
    await expect(page.getByRole("link", { name: "FinCopilot, Bugün" })).toHaveCount(0);
  });

  test("okuyan (istek atmayan) etkin kullanıcı kilitlenmez", async ({ page }) => {
    await apiIleGiris(page.request);
    await page.goto("/hesap");
    for (let i = 0; i < 9; i++) {
      await page.mouse.wheel(0, 50);
      await page.waitForTimeout(5_000);
    }
    await expect(page).toHaveURL(/\/hesap$/);
    await expect(page.getByRole("heading", { name: "Hesap", exact: true })).toBeVisible();
  });

  test("iki sekme: bir sekmedeki etkinlik diğerini kilitlemez; kilit ve çıkış diğer sekmeye geçer; geri tuşu veri göstermez", async ({
    page,
    context,
  }) => {
    await apiIleGiris(page.request);
    await page.goto("/");
    const ikinci = await context.newPage();
    await ikinci.goto("/kartlar");
    // Yalnız ilk sekme etkin; ikincinin zamanlayıcısı sunucuya sorar, çerez uzadığı için kilitlenmez.
    for (let i = 0; i < 9; i++) {
      await page.bringToFront();
      await page.mouse.wheel(0, 30);
      await page.waitForTimeout(5_000);
    }
    await expect(ikinci).toHaveURL(/\/kartlar$/);

    // İlk sekme kilitlendi (uyanış denetimi sunucudan "kilitli" aldı): ikinci de kilit ekranına.
    await kilitliYap(context);
    await kapiHazir(page);
    await page.evaluate(() => window.dispatchEvent(new PageTransitionEvent("pageshow", { persisted: true })));
    await page.waitForURL(/\/kilit/);
    await ikinci.waitForURL(/\/kilit\?donus=%2Fkartlar$/, { timeout: 3_000 });

    // Kilit açılınca diğer sekme de açılır; çıkış her sekmeyi girişe götürür.
    await tuslaGir(page, PIN);
    await page.waitForURL(`${KOKEN}/`);
    await ikinci.waitForURL(/\/kartlar$/, { timeout: 5_000 });
    await page.goto("/hesap");
    await page.getByRole("button", { name: "Çıkış yap" }).click();
    await page.getByRole("dialog").getByRole("button", { name: "Çıkış yap" }).click();
    await page.waitForURL(/\/giris$/);
    await ikinci.waitForURL(/\/giris/, { timeout: 3_000 });
    await page.goBack();
    await expect(page).toHaveURL(/\/giris/);
    await expect(page.getByRole("heading", { name: "Hesap", exact: true })).toHaveCount(0);
  });

  test("uyku: süre belirsizse içerik gizlenir ve sunucuya sorulur; yanıt yoksa kapalı kalır, Tekrar dene", async ({ page, context }) => {
    await apiIleGiris(page.request);
    await page.goto("/hesap");
    await kapiHazir(page);
    // Bilgisayar uyudu: Date.now ilerledi, performance.now ilerlemedi.
    await context.setOffline(true);
    await page.evaluate(() => {
      const gercek = Date.now;
      Date.now = () => gercek() + 10 * 60_000;
      document.dispatchEvent(new Event("visibilitychange"));
    });
    await expect(page.getByTestId("oturum-perdesi")).toContainText("sunucuya ulaşılamıyor");
    await expect(page.getByRole("heading", { name: "Hesap", exact: true })).toBeHidden();
    await context.setOffline(false);
    await page.getByRole("button", { name: "Tekrar dene" }).click();
    await expect(page.getByRole("heading", { name: "Hesap", exact: true })).toBeVisible();
  });

  test("PIN sıfırlama kilitliyken açılır, vazgeçince kilide döner; sıfırlama sonrası yeni PIN, diğer oturumlar kapalı", async ({
    page,
    context,
    browser,
  }) => {
    const a = await arkaUc();
    const baska = await browser.newContext({ baseURL: KOKEN });
    await apiIleGiris(baska.request); // başka cihaz
    await apiIleGiris(page.request);
    await kilitliYap(context);
    await page.goto("/");
    await expect(page).toHaveURL(/\/kilit$/);
    await page.getByRole("link", { name: "PIN'imi unuttum, SMS ile sıfırla" }).click();
    await expect(page).toHaveURL(/\/pin-sifirla$/);
    await expect(page.getByText("bütün cihazlardaki oturumların kapanır")).toBeVisible();
    await page.getByRole("link", { name: "Vazgeç" }).click();
    await expect(page).toHaveURL(/\/kilit$/);

    await page.getByRole("link", { name: "PIN'imi unuttum, SMS ile sıfırla" }).click();
    await page.getByLabel("Cep telefonu").fill(TELEFON);
    await page.getByRole("button", { name: "Kod gönder" }).click();
    await page.waitForURL(/\/pin-sifirla\/kod$/);
    await koduGir(page);
    await page.waitForURL(/\/pin-sifirla\/yeni$/);
    await page.getByLabel("Yeni PIN", { exact: true }).fill("111111");
    await page.getByLabel("Yeni PIN tekrar").fill("111111");
    await page.getByRole("button", { name: "PIN'i değiştir" }).click();
    await expect(page.getByText("PIN çok kolay tahmin edilebilir")).toBeVisible();
    await page.getByLabel("Yeni PIN", { exact: true }).fill("246813");
    await page.getByLabel("Yeni PIN tekrar").fill("246813");
    await page.getByRole("button", { name: "PIN'i değiştir" }).click();
    await page.waitForURL(`${KOKEN}/`);
    expect(a.kullanicilar.get(TELEFON)?.pin).toBe("246813");
    expect((await baska.request.get("/api/me")).status()).toBe(401);
    await baska.close();
  });

  test("kayıtsız numarayla PIN sıfırlama kayda yönlenir", async ({ page }) => {
    await page.goto("/pin-sifirla");
    await page.getByLabel("Cep telefonu").fill(YENI);
    await page.getByRole("button", { name: "Kod gönder" }).click();
    await koduGir(page);
    await page.waitForURL(/\/giris\/kayit$/);
    await expect(page.getByText("numarasıyla kayıtlı hesap yok")).toBeVisible();
  });

  test("Başka hesapla gir: çıkış yapılacağını söyler, onayla çıkar", async ({ page, context }) => {
    await apiIleGiris(page.request);
    await kilitliYap(context);
    await page.goto("/kilit");
    await page.getByRole("button", { name: "Başka hesapla gir" }).click();
    await expect(page.getByRole("dialog")).toContainText("Bu hesaptan çıkış yapılacak.");
    await page.getByRole("dialog").getByRole("button", { name: "Çıkış yap" }).click();
    await page.waitForURL(/\/giris$/);
    expect((await context.cookies()).map((c) => c.name).filter((n) => n !== "fc_cihaz")).toEqual([]);
  });
});

test.describe("ekran görüntüleri (1440 ve 390 px, açık/koyu)", () => {
  for (const tema of ["acik", "koyu"] as const)
    for (const g of [1440, 390])
      test(`${tema} ${g}px`, async ({ page, context }) => {
        const a = await arkaUc();
        const hidrasyon = hidrasyonIzle(page);
        await context.addCookies([{ name: "fc_tema", value: tema, url: KOKEN }]);
        await page.setViewportSize({ width: g, height: g === 390 ? 844 : 900 });
        const cek = async (ad: string) => {
          await yaziTipiHazir(page);
          const tasma = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);
          expect(tasma, `${ad} @${g}px`).toBeLessThanOrEqual(0);
          await page.screenshot({ ...GORUNTU, path: `tests/ekran/cikti/giris-${ad}-${tema}-${g}.png`, fullPage: true });
        };
        await page.goto("/giris");
        await cek("01-karsilama");
        await page.goto("/giris/telefon");
        await page.getByLabel("Cep telefonu").fill(YENI);
        await cek("02-telefon");
        await page.getByRole("button", { name: "Kod gönder" }).click();
        await page.waitForURL(/\/giris\/kod$/);
        await page.getByLabel("Doğrulama kodu (6 hane)").fill("482");
        await cek("03-kod");
        await page.getByLabel("Doğrulama kodu (6 hane)").fill(OTP);
        await page.waitForURL(/\/giris\/kayit$/);
        await page.getByLabel("Adın").fill("Test Kullanıcı");
        await page.getByLabel("PIN", { exact: true }).fill("4829");
        await cek("04-kayit");

        await page.goto("/giris/telefon");
        await page.getByLabel("Cep telefonu").fill(TELEFON);
        await page.getByRole("button", { name: "Kod gönder" }).click();
        await koduGir(page);
        await page.waitForURL(/\/giris\/pin$/);
        await tuslaGir(page, "1357");
        await cek("05-pin");
        await tuslaGir(page, "00");
        await expect(uyari(page)).toBeVisible();
        await cek("06-pin-hatali");

        await page.goto("/pin-sifirla");
        await cek("07-sifirla-telefon");
        await page.getByRole("button", { name: "Kod gönder" }).click();
        await page.waitForURL(/\/pin-sifirla\/kod$/);
        await cek("08-sifirla-kod");
        await koduGir(page);
        await page.waitForURL(/\/pin-sifirla\/yeni$/);
        await cek("09-sifirla-yeni");

        a.sifirla();
        a.ayar.otpBeklemeMs = 0;
        await apiIleGiris(page.request);
        await kilitliYap(context);
        await page.goto("/kilit");
        await cek("10-kilit");
        await page.getByRole("button", { name: "Başka hesapla gir" }).click();
        await cek("11-baska-hesap");
        await context.clearCookies({ name: "fc_ad" });
        await page.goto("/kilit");
        await cek("12-kilit-adsiz");
        for (let i = 0; i < 5; i++) await tuslaGir(page, "000000");
        await expect(uyari(page)).toContainText("Çok fazla hatalı PIN");
        await cek("13-hesap-kilitli");

        a.sifirla();
        a.ayar.otpBeklemeMs = 0;
        await context.clearCookies();
        await context.addCookies([{ name: "fc_tema", value: tema, url: KOKEN }]);
        await apiIleGiris(page.request);
        await page.goto("/hesap");
        await page.getByRole("button", { name: "Çıkış yap" }).click();
        await cek("14-cikis-onayi");
        expect(hidrasyon, "hidrasyon uyarısı").toEqual([]);
      });
});
