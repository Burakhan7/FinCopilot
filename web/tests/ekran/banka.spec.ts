import { type BrowserContext, type Page, expect, test } from "@playwright/test";
import { OTP, PIN, TELEFON } from "../destek/sahte-arka-uc";
import { GORUNTU, KOKEN, apiIleGiris, arkaUc, hidrasyonIzle, kilitliYap, tuslaGir, yaziTipiHazir } from "./destek";

/**
 * W2 banka bağlama ekranları, sahte backend ve sahte banka sayfasıyla (tests/destek/sahte-arka-uc.ts; backend
 * kuralları: Consents, SetTckn). Kilit bu sunucuda 30 sn.
 */
test.describe.configure({ timeout: 120_000 });

const TCKN = "10000000146";

test.beforeEach(async () => {
  const a = await arkaUc();
  a.sifirla();
  a.ayar.otpBeklemeMs = 0;
  a.ayar.otpSaatlik = 1000;
});

/** Bizim kökenimizdeki adresler (bankanın sayfası hariç) ve konsol: dönüş kodları, kimlik no yok. */
function sizintiIzle(page: Page) {
  const adresler: string[] = [];
  const konsol: string[] = [];
  page.on("framenavigated", (f) => adresler.push(f.url()));
  page.on("console", (m) => konsol.push(m.text()));
  return async (gizliler: string[]) => {
    const html = await page.content();
    const depo = await page.evaluate(() => JSON.stringify({ l: { ...localStorage }, s: { ...sessionStorage }, c: document.cookie, h: history.length }));
    for (const g of gizliler.filter(Boolean)) {
      for (const a of adresler.filter((x) => x.startsWith(KOKEN))) expect(decodeURIComponent(a), `adres: ${a}`).not.toContain(g);
      for (const k of konsol) expect(k).not.toContain(g);
      expect(depo).not.toContain(g);
      expect(html).not.toContain(g);
    }
  };
}

async function tcknKayitli() {
  const a = await arkaUc();
  a.kullanicilar.get(TELEFON)!.tckn = TCKN;
}

/** Bankanın verdiği sonuçlardan "bulunanlar" verisi. */
async function veriHazirla() {
  const a = await arkaUc();
  a.banka.veri.accounts = [
    { id: crypto.randomUUID(), hhsKod: "9001", bankName: "Anadolu Bank" },
    { id: crypto.randomUUID(), hhsKod: "9001", bankName: "Anadolu Bank" },
    { id: crypto.randomUUID(), hhsKod: "9002", bankName: "Ege Bank" },
  ];
  a.banka.veri.cards = [{ id: crypto.randomUUID(), hhsKod: "9001", bankName: "Anadolu Bank", kartTipi: "K" }];
}
async function duzenliHazirla() {
  const a = await arkaUc();
  const k = (o: object) => ({ status: "suggested", activity: "active", nextExpectedDate: null, ...o });
  a.banka.veri.recurring = [
    k({ type: "salary", direction: "B", dayOfMonth: 15 }),
    k({ type: "rent", direction: "A", dayOfMonth: 1 }),
    k({ type: "subscription", direction: "A", dayOfMonth: 9 }),
    k({ type: "bill", direction: "A", dayOfMonth: 20, status: "rejected" }),
  ];
}

/** Bekleme ekranının sorduğu GET /consents/{id} sayısı. */
async function durumSorgusu() {
  const a = await arkaUc();
  return a.istekler.filter((i) => i.yontem === "GET" && /^\/consents\/[0-9a-f-]{36}$/.test(i.yol)).length;
}

async function listedenBagla(page: Page, banka: string) {
  await page.goto("/banka");
  await page.locator(`[data-banka="${banka}"]`).getByRole("button", { name: "Bağla" }).click();
}

/** Sahte banka sayfasında karar (yönlendirmeli onay). */
async function bankada(page: Page, karar: "Onayla" | "Vazgeç" | "Kimlik uyuşmadı") {
  await page.waitForURL(/127\.0\.0\.1:18181\/sahte-banka\/gkd\//);
  await page.getByRole("button", { name: karar }).click();
}

async function oturumuSil(context: BrowserContext) {
  for (const name of ["fc_at", "fc_rt", "fc_etkin"]) await context.clearCookies({ name });
}

test.describe("akış", () => {
  test("ilk kez: kimlik no → banka uygulamasında onay (A) → eşitleme → bulunanlar → Bugün; sır sızmıyor", async ({ page }) => {
    const denetle = sizintiIzle(page);
    await apiIleGiris(page.request);
    await veriHazirla();
    const a = await arkaUc();
    await page.goto("/");
    await page.getByRole("link", { name: "Banka bağla" }).click();
    await page.waitForURL(/\/banka$/);
    await expect(page.getByText("Neyi göreceğiz?")).toBeVisible();
    await expect(page.getByText(/İzin 6 ay geçerli \(bugün bağlarsan \d{1,2} \p{L}+ \d{4} tarihine kadar\)/u)).toBeVisible();
    await page.locator('[data-banka="9001"]').getByRole("button", { name: "Bağla" }).click();
    await page.waitForURL(/\/banka\/kimlik\/9001$/);
    await expect(page.getByText("Anadolu Bank seni bu numarayla tanıyor.")).toBeVisible();

    // İstemcide backend'in kuralı: geçersiz numara backend'e gitmez.
    await page.getByLabel("T.C. kimlik no").fill("10000000147");
    await page.getByRole("button", { name: "Bankada onaya git" }).click();
    await expect(page.getByText("Bu T.C. kimlik numarası geçerli değil")).toBeVisible();
    expect(a.sayi("/me/tckn")).toBe(0);
    await page.getByLabel("T.C. kimlik no").fill(TCKN);
    await page.getByRole("button", { name: "Bankada onaya git" }).click();
    await page.waitForURL(/\/banka\/onay$/);
    await expect(page.getByRole("heading", { name: "Onay bekleniyor" })).toBeVisible();
    await expect(page.getByText("Anadolu Bank uygulamasına bildirim gönderdik.")).toBeVisible();
    // Geri sayım yok (S7).
    await expect(page.getByText(/\d:\d\d/)).toHaveCount(0);

    const c = a.banka.sonRiza()!;
    a.banka.bankadaOnayla(c.id);
    await page.waitForURL(/\/banka\/esitleme\/9001$/);
    await expect(page.getByRole("heading", { name: "Hareketlerin geliyor" })).toBeVisible();
    await expect(page.getByText("Hesapların ve kartların aranıyor")).toBeVisible();
    await expect(page.locator("[data-yakinda]")).toContainText("Yakında");

    a.banka.ilkYuklemeBitir(c.id);
    await expect(page.getByRole("heading", { name: "Hareketlerin geldi" })).toBeVisible();
    // Örnek sayaç yalnız eşitleme sürerken ("kategoriler hazırlanıyor" bitince yanlış olur).
    await expect(page.locator("[data-yakinda]")).toHaveCount(0);
    await expect(page.getByText(/hareket, kategoriler hazırlanıyor/)).toHaveCount(0);
    await expect(page.getByText("2 hesap ve 1 kart")).toBeVisible();
    await expect(page.getByText("Maaş günün ve düzenli ödemeler aranıyor")).toBeVisible();
    await duzenliHazirla();
    await expect(page.getByText("Maaş günün: her ayın 15'i")).toBeVisible({ timeout: 15_000 });
    await expect(page.getByText("2 düzenli ödeme")).toBeVisible();
    await page.getByRole("link", { name: "Bugün'e geç" }).click();
    await page.waitForURL(`${KOKEN}/`);
    await expect(page.getByRole("link", { name: "Banka bağla" })).toHaveCount(0);
    await denetle([TCKN, c.id]);
  });

  test("bildirim gelmedi → bağlantıyla (Y): banka sayfası → dönüş → eşitleme; kodlar adreste, geçmişte, HTML'de yok", async ({ page }) => {
    const denetle = sizintiIzle(page);
    await tcknKayitli();
    await apiIleGiris(page.request);
    const a = await arkaUc();
    await listedenBagla(page, "9002");
    await page.waitForURL(/\/banka\/onay$/);
    await page.getByRole("button", { name: "Bildirim gelmedi, bağlantıyla aç" }).click();
    await bankada(page, "Onayla");
    await page.waitForURL(/\/banka\/esitleme\/9002$/);
    const c = a.banka.sonRiza()!;
    expect(c.gkdYontem).toBe("Y");
    expect(a.istekler.filter((i) => i.yol.endsWith("/callback")).length).toBe(1);
    const yetKod = (c.banka as { yetKod: string }).yetKod;
    await denetle([c.rizaNo, yetKod, c.id]);
  });

  test("ikinci banka: düzenli ödemeler başka bankadan doluyken arama sürer, sayılar yeni bankanınkiyle güncellenir", async ({ page }) => {
    await tcknKayitli();
    await apiIleGiris(page.request);
    const a = await arkaUc();
    await duzenliHazirla(); // ilk bankadan: maaş + 2 düzenli ödeme
    await listedenBagla(page, "9002");
    await page.waitForURL(/\/banka\/onay$/);
    const c = a.banka.sonRiza()!;
    a.banka.bankadaOnayla(c.id);
    await page.waitForURL(/\/banka\/esitleme\/9002$/);
    a.banka.ilkYuklemeBitir(c.id);
    await expect(page.getByText("2 düzenli ödeme")).toBeVisible();
    await expect(page.getByText("Bu bankadaki düzenli ödemeler de aranıyor; sayılar güncellenebilir")).toBeVisible();
    // Yeni bankanın kategorizasyonu bitti: bir düzenli ödeme daha.
    const okuma = () => a.istekler.filter((i) => i.yol === "/recurring").length;
    const once = okuma();
    a.banka.veri.recurring = [
      ...a.banka.veri.recurring,
      { type: "bill", direction: "A", dayOfMonth: 5, status: "suggested", activity: "active", nextExpectedDate: null },
    ];
    await expect(page.getByText("3 düzenli ödeme")).toBeVisible({ timeout: 15_000 });
    // Arama süresince tazelenmeye devam eder (ilk bankada olduğu gibi ilk dolu yanıtta durmaz).
    await expect.poll(okuma, { timeout: 15_000 }).toBeGreaterThan(once + 1);
    await expect(page.getByText("Bu bankadaki düzenli ödemeler de aranıyor; sayılar güncellenebilir")).toBeVisible();
  });

  test("ilk banka: düzenli ödeme bulununca tazeleme durur, 'de aranıyor' satırı yok", async ({ page }) => {
    await tcknKayitli();
    await apiIleGiris(page.request);
    const a = await arkaUc();
    await listedenBagla(page, "9001");
    await page.waitForURL(/\/banka\/onay$/);
    const c = a.banka.sonRiza()!;
    a.banka.bankadaOnayla(c.id);
    await page.waitForURL(/\/banka\/esitleme\/9001$/);
    a.banka.ilkYuklemeBitir(c.id);
    await expect(page.getByText("Maaş günün ve düzenli ödemeler aranıyor")).toBeVisible();
    await duzenliHazirla();
    await expect(page.getByText("2 düzenli ödeme")).toBeVisible({ timeout: 15_000 });
    const okuma = () => a.istekler.filter((i) => i.yol === "/recurring").length;
    const sonra = okuma();
    await page.waitForTimeout(6_000);
    expect(okuma()).toBe(sonra);
    await expect(page.getByText(/de aranıyor/)).toHaveCount(0);
  });

  test("yeniden bağlama: aynı bankanın önceki (kapanmış, eşitlenmiş) bağlantısı eşitleme ekranında görünmez", async ({ page }) => {
    await tcknKayitli();
    await apiIleGiris(page.request);
    const a = await arkaUc();
    await listedenBagla(page, "9001");
    await page.waitForURL(/\/banka\/onay$/);
    const eski = a.banka.sonRiza()!;
    a.banka.bankadaOnayla(eski.id);
    await page.waitForURL(/\/banka\/esitleme\/9001$/);
    a.banka.ilkYuklemeBitir(eski.id);
    await expect(page.getByRole("heading", { name: "Hareketlerin geldi" })).toBeVisible();
    expect((await page.request.delete(`/api/consents/${eski.id}`, { headers: { origin: KOKEN } })).status()).toBe(204);

    // Liste ekranı önbelleğe eski bağlantıyı (I, ilk yükleme succeeded) koyar; eşitleme ekranı taze liste gelene kadar
    // ona bakmamalı (liste yavaş gelsin ki ara durum görünsün).
    await listedenBagla(page, "9001");
    await page.waitForURL(/\/banka\/onay$/);
    const yeni = a.banka.sonRiza()!;
    expect(yeni.id).not.toBe(eski.id);
    const basliklar: string[] = [];
    await page.exposeFunction("baslikGor", (b: string) => basliklar.push(b));
    // İstemci içi geçişte de, tam yüklemede de (addInitScript yeni belgede, evaluate şimdiki belgede) izlenir.
    const izle = () => {
      const w = window as unknown as { baslikGor: (b: string) => void; __izliyor?: boolean };
      if (w.__izliyor) return;
      w.__izliyor = true;
      new MutationObserver(() => {
        const h = document.querySelector("h1")?.textContent;
        if (h) w.baslikGor(h);
      }).observe(document, { subtree: true, childList: true, characterData: true });
    };
    await page.addInitScript(izle);
    await page.evaluate(izle);
    a.gecikme.rizalar = 1_500;
    a.banka.bankadaOnayla(yeni.id);
    await page.waitForURL(/\/banka\/esitleme\/9001$/);
    await expect(page.getByRole("heading", { name: "Hareketlerin geliyor" })).toBeVisible();
    await page.waitForTimeout(2_500);
    await expect(page.getByRole("heading", { name: "Hareketlerin geliyor" })).toBeVisible();
    expect(basliklar).not.toContain("Hareketlerin geldi");
    a.gecikme.rizalar = 0;
    a.banka.ilkYuklemeBitir(yeni.id);
    await expect(page.getByRole("heading", { name: "Hareketlerin geldi" })).toBeVisible();
  });

  test("uygulamadan onayı desteklemeyen banka doğrudan banka sayfasına; vazgeçince nedeni", async ({ page }) => {
    await tcknKayitli();
    await apiIleGiris(page.request);
    await listedenBagla(page, "9003");
    await bankada(page, "Vazgeç");
    await expect(page.getByRole("heading", { name: "Bağlantı tamamlanmadı" })).toBeVisible();
    await expect(page.getByText("Bankada onayı vermekten vazgeçtin.")).toBeVisible();
    await page.getByRole("link", { name: "Yeniden başlat" }).click();
    await page.waitForURL(/\/banka$/);
    await expect(page.locator('[data-banka="9003"]')).toContainText("Bankada onayı vermekten vazgeçtin.");
  });

  test("kimlik uyuşmadı (08) → Kimlik numaramı düzelt: SMS + yeni numara + PIN", async ({ page }) => {
    await tcknKayitli();
    await apiIleGiris(page.request);
    const a = await arkaUc();
    await listedenBagla(page, "9003");
    await bankada(page, "Kimlik uyuşmadı");
    await expect(page.getByText("Bankaya kayıtlı kimlik numaran bizdekiyle uyuşmadı.")).toBeVisible();
    await page.getByRole("link", { name: "Kimlik numaramı düzelt" }).click();
    await page.waitForURL(/\/banka\/kimlik-duzelt$/);
    await page.getByRole("button", { name: "SMS kodu gönder" }).click();
    await page.waitForURL(/adim=kod$/);
    await expect(page.getByText("+90 555 ••• 00 01 numarasına gönderdik.")).toBeVisible();
    await page.getByLabel("Doğrulama kodu (6 hane)").fill(OTP);
    await page.waitForURL(/adim=numara$/);
    await page.getByLabel("Yeni T.C. kimlik no").fill("10000000214");
    await page.getByLabel("PIN").fill("000001");
    await page.getByRole("button", { name: "Numarayı güncelle" }).click();
    await expect(page.getByText(/PIN hatalı\. \d deneme hakkın kaldı\./)).toBeVisible();
    await page.getByLabel("PIN").fill(PIN);
    await page.getByRole("button", { name: "Numarayı güncelle" }).click();
    await expect(page.getByText("Kimlik numaran güncellendi.")).toBeVisible();
    expect(a.kullanicilar.get(TELEFON)!.tckn).toBe("10000000214");
  });

  test("bağlı banka varken kimlik düzeltme: yalnız mesaj (Hesap'a bağlantı yok)", async ({ page }) => {
    await tcknKayitli();
    await apiIleGiris(page.request);
    const a = await arkaUc();
    await listedenBagla(page, "9001");
    await page.waitForURL(/\/banka\/onay$/);
    a.banka.bankadaOnayla(a.banka.sonRiza()!.id);
    await page.waitForURL(/\/banka\/esitleme/);
    await page.goto("/banka/kimlik-duzelt");
    await page.getByRole("button", { name: "SMS kodu gönder" }).click();
    await page.getByLabel("Doğrulama kodu (6 hane)").fill(OTP);
    await page.waitForURL(/adim=numara$/);
    await page.getByLabel("Yeni T.C. kimlik no").fill("10000000214");
    await page.getByLabel("PIN").fill(PIN);
    await page.getByRole("button", { name: "Numarayı güncelle" }).click();
    await expect(page.getByText("Bağlı bankan varken kimlik numarası değiştirilemez.")).toBeVisible();
    await expect(page.getByRole("link", { name: /Hesap/ })).toHaveCount(0);
  });
});

test.describe("ayrık onay bekleme", () => {
  test("bankada reddedildi (A): nedeni; sayfa yenilenince bekleme sürer", async ({ page }) => {
    await tcknKayitli();
    await apiIleGiris(page.request);
    const a = await arkaUc();
    await listedenBagla(page, "9001");
    await page.waitForURL(/\/banka\/onay$/);
    await page.reload();
    await expect(page.getByRole("heading", { name: "Onay bekleniyor" })).toBeVisible();
    a.banka.bankadaReddet(a.banka.sonRiza()!.id, "13");
    await expect(page.getByText("Bankada onayı vermekten vazgeçtin.")).toBeVisible({ timeout: 10_000 });
  });

  test("gizli sekmeden sorgu gitmez, görünür olunca hemen sorar", async ({ page }) => {
    await tcknKayitli();
    await apiIleGiris(page.request);
    await listedenBagla(page, "9001");
    await page.waitForURL(/\/banka\/onay$/);
    await expect.poll(durumSorgusu).toBeGreaterThan(0);
    const gorunurluk = (gizli: boolean) =>
      page.evaluate((g) => {
        Object.defineProperty(document, "hidden", { configurable: true, get: () => g });
        Object.defineProperty(document, "visibilityState", { configurable: true, get: () => (g ? "hidden" : "visible") });
        document.dispatchEvent(new Event("visibilitychange"));
      }, gizli);
    await gorunurluk(true);
    await page.waitForTimeout(500);
    const once = await durumSorgusu();
    await page.waitForTimeout(7_000);
    expect(await durumSorgusu()).toBe(once);
    await gorunurluk(false);
    await expect.poll(durumSorgusu, { timeout: 1_500 }).toBe(once + 1);
  });

  test("5 dk sonra durur, 'Tekrar dene' yeniden başlatır", async ({ page }) => {
    await tcknKayitli();
    await apiIleGiris(page.request);
    await page.clock.install();
    await listedenBagla(page, "9001");
    await page.waitForURL(/\/banka\/onay$/);
    await expect.poll(durumSorgusu).toBeGreaterThan(0);
    await page.clock.fastForward("05:05");
    await page.clock.runFor(4_000);
    await expect(page.getByText("5 dakikadır onay gelmedi.")).toBeVisible();
    const once = await durumSorgusu();
    await page.clock.runFor(10_000);
    expect(await durumSorgusu()).toBe(once);
    await page.getByRole("button", { name: "Tekrar dene" }).click();
    await expect.poll(durumSorgusu).toBe(once + 1);
  });

  test("beklerken kilitlenirse PIN'den sonra aynı ekrana döner ve sürer", async ({ page, context }) => {
    await tcknKayitli();
    await apiIleGiris(page.request);
    const a = await arkaUc();
    await listedenBagla(page, "9001");
    await page.waitForURL(/\/banka\/onay$/);
    await kilitliYap(context);
    await page.waitForURL(/\/kilit\?donus=%2Fbanka%2Fonay$/, { timeout: 10_000 });
    await tuslaGir(page, PIN);
    await page.waitForURL(/\/banka\/onay$/);
    a.banka.bankadaOnayla(a.banka.sonRiza()!.id);
    await page.waitForURL(/\/banka\/esitleme\/9001$/);
  });
});

test.describe("bankadan dönüş", () => {
  test("dönüşte kilitli: kilit ekranında açıklama, PIN'den sonra tamamlanır", async ({ page, context }) => {
    await tcknKayitli();
    await apiIleGiris(page.request);
    await listedenBagla(page, "9003");
    await page.waitForURL(/sahte-banka/);
    await kilitliYap(context);
    await bankada(page, "Onayla");
    await page.waitForURL(/\/kilit\?donus=%2Fgkd-donus$/);
    await expect(page.getByText("Banka onayını tamamlamak için PIN'ini gir.")).toBeVisible();
    await tuslaGir(page, PIN);
    await page.waitForURL(/\/banka\/esitleme\/9003$/);
  });

  test("dönüşte oturum yok: girişte açıklama, girişten sonra tamamlanır", async ({ page, context }) => {
    await tcknKayitli();
    await apiIleGiris(page.request);
    await listedenBagla(page, "9003");
    await page.waitForURL(/sahte-banka/);
    await oturumuSil(context);
    await bankada(page, "Onayla");
    await page.waitForURL(/\/giris\?donus=%2Fgkd-donus$/);
    await expect(page.getByText("Banka onayını tamamlamak için giriş yap")).toBeVisible();
    await page.getByRole("link", { name: "Hesabım var, giriş yap" }).click();
    await page.getByLabel("Cep telefonu").fill("0555 000 00 01");
    await page.getByRole("button", { name: "Kod gönder" }).click();
    await page.getByLabel("Doğrulama kodu (6 hane)").fill(OTP);
    await page.waitForURL(/\/giris\/pin$/);
    await expect(page.getByText("Banka onayını tamamlamak için PIN'ini gir.")).toBeVisible();
    await tuslaGir(page, PIN);
    await page.waitForURL(/\/banka\/esitleme\/9003$/);
  });

  test("iki sekme aynı dönüşle: callback bir kez, ikisi de eşitlemeye", async ({ page, context }) => {
    await tcknKayitli();
    await apiIleGiris(page.request);
    const a = await arkaUc();
    await listedenBagla(page, "9003");
    await page.waitForURL(/sahte-banka/);
    // Bankanın döndüreceği adres (banka sayfasındaki "Onayla" ile aynı); callback yavaş: ikinci sekme birinci sürerken gelir.
    const c = a.banka.sonRiza()!;
    a.banka.bankadaOnayla(c.id);
    const yetKod = (c.banka as { yetKod: string }).yetKod;
    a.gecikme.veri = 800;
    const ikinci = await context.newPage();
    await page.goto(`/gkd-donus?rizaNo=${c.rizaNo}&drmKod=${c.drmKod}&yetKod=${yetKod}`);
    await ikinci.goto("/gkd-donus");
    await Promise.all([page.waitForURL(/\/banka\/esitleme/), ikinci.waitForURL(/\/banka\/esitleme/)]);
    a.gecikme.veri = 0;
    expect(a.istekler.filter((i) => i.yol.endsWith("/callback")).length).toBe(1);
  });

  test("yanlış drmKod: doğrulanamadı + yeniden başlat; süresi geçmiş yetKod: banka reddetti", async ({ page }) => {
    await tcknKayitli();
    await apiIleGiris(page.request);
    const a = await arkaUc();
    await listedenBagla(page, "9003");
    await page.waitForURL(/sahte-banka/);
    await page.goto(`/gkd-donus?rizaNo=${a.banka.sonRiza()!.rizaNo}&drmKod=baskasinin&yetKod=x`);
    await expect(page.getByText("Bankadan dönüş doğrulanamadı.")).toBeVisible();
    await page.getByRole("link", { name: "Yeniden başlat" }).click();

    // Bankanın hatası (bank_error), bağlantı hâlâ bekliyor: dönüş durur, "Tekrar dene"; banka düzelince bağlanır.
    a.banka.yetKodOmruMs = -1;
    await page.locator('[data-banka="9003"]').getByRole("button", { name: "Baştan başla" }).click();
    await bankada(page, "Onayla");
    await expect(page.getByText(/Banka onayı şu an tamamlayamadı \(kod TR\.OHVPS\.Resource\.InvalidFormat\)/)).toBeVisible();
    await expect(page.getByRole("link", { name: "Baştan başla" })).toBeVisible();
    const c = a.banka.sonRiza()!;
    expect(c.rizaDrm).toBe("B");
    (c.banka as { bitis: number }).bitis = Date.now() + 60_000;
    await page.getByRole("button", { name: "Tekrar dene" }).click();
    await page.waitForURL(/\/banka\/esitleme\/9003$/);
    expect(a.istekler.filter((i) => i.yol === `/consents/${c.id}/callback`).length).toBe(2);
  });

  test("banka base64 kod döndürür (kodlanmamış +, /, =) ve tanımadığımız alanlar ekler: kod bozulmadan bağlanır", async ({ page }) => {
    const denetle = sizintiIzle(page);
    await tcknKayitli();
    await apiIleGiris(page.request);
    const a = await arkaUc();
    a.banka.hamBase64Donus = true;
    await listedenBagla(page, "9003");
    await page.waitForURL(/sahte-banka/);
    const c = a.banka.sonRiza()!;
    const drmKod = c.drmKod!;
    expect(drmKod).toMatch(/^Dr\+\/.*=$/);
    const donusler: string[] = [];
    page.on("request", (q) => q.url().includes("/gkd-donus?") && donusler.push(q.url()));
    await bankada(page, "Onayla");
    await page.waitForURL(/\/banka\/esitleme\/9003$/);
    // Banka adresi gerçekten kodlanmamış + ve fazladan alanlarla döndürdü; callback'e giden kod aynı (sahte backend birebir karşılaştırır).
    expect(donusler).toHaveLength(1);
    // "+" kodlanmamış (URLSearchParams bunu boşluk okurdu), "/" ve "=" yüzde kodlu.
    expect(donusler[0]).toMatch(/[?&]drmKod=Dr\+%2F/);
    expect(donusler[0]).toContain("islemTarihi=");
    expect(a.istekler.filter((i) => i.yol.endsWith("/callback")).length).toBe(1);
    // Callback'e giden kod bankanınkiyle aynıydı: drmKod harcandı, bağlantı K.
    expect([c.drmKod, c.rizaDrm]).toEqual([null, "K"]);
    await denetle([drmKod.slice(4, 20), (c.banka as { yetKod: string }).yetKod.slice(4, 20)]);
  });

  test("bekleyen bağlantı yokken dönüş adresi: açıklama + yeniden başlat", async ({ page }) => {
    await apiIleGiris(page.request);
    await page.goto("/gkd-donus?rizaNo=a&drmKod=b&yetKod=c");
    await expect(page).toHaveURL(`${KOKEN}/gkd-donus`);
    await expect(page.getByRole("heading", { name: "Bağlantı isteği bulunamadı" })).toBeVisible();
    await expect(page.getByRole("link", { name: "Yeniden başlat" })).toBeVisible();
  });
});

test.describe("banka listesi ve hata kodları", () => {
  test("durumlar: Bağlı (izin sonu), Onay bekliyor (Devam et / Baştan başla), Bağla", async ({ page }) => {
    await tcknKayitli();
    await apiIleGiris(page.request);
    const a = await arkaUc();
    await listedenBagla(page, "9001");
    await page.waitForURL(/\/banka\/onay$/);
    a.banka.bankadaOnayla(a.banka.sonRiza()!.id);
    await page.waitForURL(/\/banka\/esitleme/);
    await listedenBagla(page, "9002");
    await page.waitForURL(/\/banka\/onay$/);
    await page.goto("/banka");
    const k = a.banka.rizalar.get([...a.banka.rizalar.values()].find((c) => c.hhsKod === "9001")!.id)!;
    const sonTarih = new Intl.DateTimeFormat("tr-TR", { day: "numeric", month: "long", year: "numeric", timeZone: "Europe/Istanbul" }).format(
      new Date(k.erisimIzniSonTrh!),
    );
    await expect(page.locator('[data-banka="9001"]')).toContainText("Bağlı");
    await expect(page.locator('[data-banka="9001"]')).toContainText(`İzin ${sonTarih} tarihine kadar`);
    await expect(page.locator('[data-banka="9002"]')).toContainText("Onay bekliyor");
    await expect(page.locator('[data-banka="9002"]').getByRole("button", { name: "Devam et" })).toBeVisible();
    await expect(page.locator('[data-banka="9003"]').getByRole("button", { name: "Bağla" })).toBeVisible();
    await page.locator('[data-banka="9002"]').getByRole("button", { name: "Devam et" }).click();
    await page.waitForURL(/\/banka\/onay$/);
  });

  test("390 px: tek düğme ve etiket satırın sağında (adın altında değil); iki düğme alta geçer, taşma yok", async ({ page }) => {
    await page.setViewportSize({ width: 390, height: 844 });
    await tcknKayitli();
    await apiIleGiris(page.request);
    const a = await arkaUc();
    await listedenBagla(page, "9001");
    await page.waitForURL(/\/banka\/onay$/);
    a.banka.bankadaOnayla(a.banka.sonRiza()!.id);
    await page.waitForURL(/\/banka\/esitleme/);
    await listedenBagla(page, "9002");
    await page.waitForURL(/\/banka\/onay$/);
    await page.goto("/banka");
    const kutu = async (satir: string, l: (s: ReturnType<Page["locator"]>) => ReturnType<Page["locator"]>) => {
      const b = await l(page.locator(`[data-banka="${satir}"]`)).boundingBox();
      expect(b).not.toBeNull();
      return b!;
    };
    for (const [satir, ad, eylem] of [
      ["9003", "Marmara Bank", (s: ReturnType<Page["locator"]>) => s.getByRole("button", { name: "Bağla" })],
      ["9001", "Anadolu Bank", (s: ReturnType<Page["locator"]>) => s.getByText("Bağlı", { exact: true })],
    ] as const) {
      const adK = await kutu(satir, (s) => s.getByText(ad, { exact: true }));
      const durumK = await kutu(satir, (s) => s.locator("span").nth(2));
      const e = await kutu(satir, eylem);
      expect(e.x, `${satir}: eylem adın sağında`).toBeGreaterThanOrEqual(adK.x + 120);
      expect(e.y, `${satir}: eylem adın altında değil`).toBeLessThan(durumK.y + durumK.height);
      expect(e.x + e.width).toBeLessThanOrEqual(390);
    }
    const ad2 = await kutu("9002", (s) => s.getByText("Ege Bank", { exact: true }));
    const devam = await kutu("9002", (s) => s.getByRole("button", { name: "Devam et" }));
    const bastan = await kutu("9002", (s) => s.getByRole("button", { name: "Baştan başla" }));
    expect(devam.y).toBeGreaterThan(ad2.y + ad2.height);
    expect(Math.max(devam.x + devam.width, bastan.x + bastan.width)).toBeLessThanOrEqual(390);
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(390);
  });

  test("390 px: Yakında etiketi örnek yazının üstüne binmez, alta geçer; yazı taşmaz", async ({ page }) => {
    await page.setViewportSize({ width: 390, height: 844 });
    await tcknKayitli();
    await apiIleGiris(page.request);
    const a = await arkaUc();
    await listedenBagla(page, "9001");
    await page.waitForURL(/\/banka\/onay$/);
    a.banka.bankadaOnayla(a.banka.sonRiza()!.id);
    await page.waitForURL(/\/banka\/esitleme\/9001$/);
    const y = page.locator("[data-yakinda]");
    const yazi = (await y.locator("p").boundingBox())!;
    const etiket = (await y.getByText("Yakında", { exact: true }).boundingBox())!;
    const aciklama = (await y.getByText("Hareket sayacı yakında").boundingBox())!;
    const ust = (p: typeof yazi, q: typeof yazi) =>
      p.x < q.x + q.width && q.x < p.x + p.width && p.y < q.y + q.height && q.y < p.y + p.height;
    expect(ust(yazi, etiket)).toBe(false);
    expect(ust(yazi, aciklama)).toBe(false);
    expect(etiket.y).toBeGreaterThanOrEqual(yazi.y + yazi.height - 1);
    const kap = (await y.boundingBox())!;
    for (const b of [yazi, etiket, aciklama]) expect(b.x + b.width).toBeLessThanOrEqual(kap.x + kap.width + 0.5);
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(390);
  });

  for (const [kod, durum, metin] of [
    ["bank_not_found", 404, "Bu banka şu an listede yok."],
    ["consent_already_active", 409, "Bu banka zaten bağlı."],
    ["redirect_uri_not_allowed", 400, "dönüş adresi izinli değil"],
  ] as const)
    test(`${kod}: ekran mesajı`, async ({ page }) => {
      await tcknKayitli();
      await apiIleGiris(page.request);
      const a = await arkaUc();
      await page.goto("/banka");
      await expect(page.locator('[data-banka="9001"]')).toBeVisible();
      a.zorla.set("/consents", { durum, code: kod, title: "backend", kez: 1 });
      await page.locator('[data-banka="9001"]').getByRole("button", { name: "Bağla" }).click();
      await expect(page.locator("main [role=alert]")).toContainText(metin);
    });

  test("tckn_in_use: kimlik adımında mesaj, numara backend'e bir kez", async ({ page }) => {
    const a = await arkaUc();
    a.kullaniciEkle("+905550000002", PIN);
    a.kullanicilar.get("+905550000002")!.tckn = TCKN;
    await apiIleGiris(page.request);
    await listedenBagla(page, "9001");
    await page.waitForURL(/\/banka\/kimlik\/9001$/);
    await page.getByLabel("T.C. kimlik no").fill(TCKN);
    await page.getByRole("button", { name: "Bankada onaya git" }).click();
    await expect(page.locator("main [role=alert]")).toContainText("Bu kimlik numarası başka bir hesapta kayıtlı.");
    expect(a.sayi("/me/tckn")).toBe(1);
  });

  test("tckn_required: kimlik adımına; ağ yoksa (backend_unavailable) tekrar denenebilir mesaj", async ({ page }) => {
    await apiIleGiris(page.request);
    const a = await arkaUc();
    // /me eski: kimlik no var sanılır, istemci doğrudan başlatır, backend tckn_required der.
    await page.route("**/api/me", (r) => r.fulfill({ status: 200, contentType: "application/json", body: JSON.stringify({ hasTckn: true }) }));
    await page.goto("/banka");
    await expect(page.locator('[data-banka="9001"]')).toBeVisible();
    await page.locator('[data-banka="9001"]').getByRole("button", { name: "Bağla" }).click();
    await page.waitForURL(/\/banka\/kimlik\/9001$/);
    await page.unroute("**/api/me");
    await page.getByLabel("T.C. kimlik no").fill(TCKN);
    a.zorla.set("/consents", { durum: 0, kopar: true, kez: 1 });
    await page.getByRole("button", { name: "Bankada onaya git" }).click();
    await expect(page.locator("main [role=alert]")).toContainText("Sunucuya şu an ulaşılamıyor");
  });
});

test.describe("ekran görüntüleri (1440 ve 390 px, açık/koyu)", () => {
  for (const tema of ["acik", "koyu"] as const)
    for (const g of [1440, 390])
      test(`${tema} ${g}px`, async ({ page, context }) => {
        const hidrasyon = hidrasyonIzle(page);
        await tcknKayitli();
        await apiIleGiris(page.request);
        await veriHazirla();
        const a = await arkaUc();
        await context.addCookies([{ name: "fc_tema", value: tema, url: KOKEN }]);
        await page.setViewportSize({ width: g, height: g === 390 ? 844 : 900 });
        const cek = async (ad: string) => {
          await yaziTipiHazir(page);
          const tasma = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);
          expect(tasma, `${ad} @${g}px`).toBeLessThanOrEqual(0);
          await page.screenshot({ ...GORUNTU, path: `tests/ekran/cikti/banka-${ad}-${tema}-${g}.png`, fullPage: true });
        };
        await page.goto("/banka");
        await expect(page.locator('[data-banka="9003"]')).toBeVisible();
        await cek("01-banka-sec");
        a.kullanicilar.get(TELEFON)!.tckn = null;
        await page.goto("/banka/kimlik/9002");
        await expect(page.getByText("Ege Bank seni bu numarayla tanıyor.")).toBeVisible();
        await page.getByLabel("T.C. kimlik no").fill(TCKN);
        await cek("02-kimlik");
        a.kullanicilar.get(TELEFON)!.tckn = TCKN;
        await listedenBagla(page, "9001");
        await page.waitForURL(/\/banka\/onay$/);
        await expect(page.getByText("Anadolu Bank uygulamasına")).toBeVisible();
        await cek("03-onay");
        a.banka.bankadaOnayla(a.banka.sonRiza()!.id);
        await page.waitForURL(/\/banka\/esitleme/);
        await expect(page.locator("[data-yakinda]")).toBeVisible();
        await cek("04-esitleme-suruyor");
        // İlk banka: düzenli kalemler kategorizasyondan sonra gelir.
        a.banka.ilkYuklemeBitir(a.banka.sonRiza()!.id);
        await expect(page.getByText("2 hesap ve 1 kart")).toBeVisible();
        await duzenliHazirla();
        await expect(page.getByText("Maaş günün: her ayın 15'i")).toBeVisible({ timeout: 15_000 });
        await cek("04-esitleme");
        expect(hidrasyon).toEqual([]);
      });
});
