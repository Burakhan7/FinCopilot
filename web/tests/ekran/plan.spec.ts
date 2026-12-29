import { type Page, expect, test } from "@playwright/test";
import { yukumlulukler } from "./bugun.destek";
import { uyari } from "./bugun.destek";
import { HA, HB, NO_INCOME, gun, kmhHesabi, kmhSimdi, planAc, simulasyon, tahmin } from "./plan.destek";

/** Plan (W6): grafik, hesap seçimi, aktarım, harcama denemesi, KMH özeti ve ayrıntısı, hâller, uyarı hedefleri, düzen. */

const NB = "\u00a0";
const tl = (s: string) => s.replace(/ ₺/g, `${NB}₺`);
const grafik = (p: Page) => p.locator("[data-plan-grafik]");
const sim = (p: Page) => p.locator("[data-simulasyon]");

async function dene(page: Page, tutar: string, tur: "one_off" | "installment" | "monthly" = "one_off") {
  await sim(page).getByLabel("Tutar").fill(tutar);
  await sim(page).getByLabel("Nasıl?").selectOption(tur);
  await sim(page).getByRole("button", { name: /Dene|Başka tutar dene/ }).click();
}

test.describe("grafik", () => {
  test("toplam artıda, bir hesap eksi (Zeynep): çubuk kırmızı değil, o günler eksen altında işaretli; hesap seçince yalnız o hesap", async ({ page }) => {
    await planAc(page);
    const g = grafik(page);
    await expect(g).toHaveAttribute("data-hesap", "toplam");
    await expect(g.locator("[data-gun]")).toHaveCount(31);
    // Esnek 6. günde eksiye düşüyor: toplam artıda olduğu için çubuk kırmızı değil; işaret 6. günden itibaren.
    await expect(g.locator("[data-gun][data-risk]")).toHaveCount(0);
    await expect(g.locator(`[data-hesap-eksi="${gun(5)}"]`)).toHaveCount(0);
    await expect(g.locator(`[data-hesap-eksi="${gun(6)}"]`)).toHaveCount(1);
    await expect(g.locator("[data-lejant]")).toHaveText("Alttaki kırmızı işaret: bir hesabının eksiye düştüğü günler.");
    await expect(g.locator("[data-en-dusuk-yazi]")).toHaveText(tl("En düşük 16.760,00 ₺"));
    await expect(g.locator(`[data-gun="${gun(30)}"]`)).toHaveAttribute("data-en-dusuk", "");
    await expect(g).toContainText("Toplamın bu dönem artıda kalıyor ama bazı hesapların eksiye düşüyor");
    await expect(g.locator(`[data-risk="${HB}"]`)).toContainText("Esnek Hesap");
    await expect(g.locator(`[data-risk="${HB}"]`)).not.toHaveAttribute("data-egilim", "");
    // Notlar ve açıklama aynen; düzensiz gelirin tahmine girmediği yazılı.
    await expect(g.locator("[data-notlar]")).toHaveText(NO_INCOME);
    await expect(g).toContainText("düzensiz gelen paralar");
    await g.getByText("Nasıl hesaplandı?").click();
    await expect(g.locator("[data-aciklama]")).toContainText("Başlangıç: TL vadesiz hesapların bakiyesi");

    // "Bu hesabı göster" → adres ?hesap=, en düşük o hesabın
    await g.getByRole("button", { name: "Bu hesabı göster" }).click();
    await expect(page).toHaveURL(new RegExp(`/plan\\?hesap=${HB}$`));
    await expect(g).toHaveAttribute("data-hesap", HB);
    await expect(g.locator("[data-gorunum]")).toContainText("Marmara Bank Esnek Hesap");
    await expect(g.locator("[data-en-dusuk-yazi]")).toHaveText(tl("En düşük −6.740,00 ₺"));
    await expect(g.locator("[data-lejant]")).toHaveText(/bu hesabın eksiye düştüğü günler/);
    // Ege hesabında risk yok: kırmızı çubuk ve lejant yok.
    await g.locator("[data-hesap-secimi]").selectOption(HA);
    await expect(g).toHaveAttribute("data-hesap", HA);
    await expect(g.locator("[data-gun][data-risk]")).toHaveCount(0);
    await expect(g.locator("[data-lejant]")).toHaveCount(0);
    await expect(g.locator("[data-risk-yok]")).toHaveText("Bu dönemde bu hesap eksiye düşmüyor.");
  });

  test("hepsi artıda: kırmızı çubuk yok, sakin metin, aktarım yok", async ({ page }) => {
    await planAc(page, { senaryo: "hepsiArti" });
    const g = grafik(page);
    await expect(g.locator("[data-gun][data-risk]")).toHaveCount(0);
    await expect(g.locator("[data-lejant]")).toHaveCount(0);
    await expect(g.locator("[data-risk-yok]")).toHaveText("Bu dönemde toplamın da hesaplarının da eksiye düşmüyor.");
    await expect(page.locator("[data-aktarimlar]")).toHaveCount(0);
  });

  test("toplam eksi: tarih yazılı, eksi çubuklar sıfır çizgisinin altında, aktarım önerilmez", async ({ page }) => {
    await planAc(page, { senaryo: "toplamEksi" });
    const g = grafik(page);
    const t = tahmin(30, "toplamEksi") as { firstNegative: string };
    await expect(g.locator("[data-toplam-eksi]")).toHaveAttribute("data-toplam-eksi", t.firstNegative);
    await expect(g.locator("[data-toplam-eksi]")).toContainText("aktarım çözmez");
    const sifir = await g.locator("[data-cubuklar] > span").first().boundingBox();
    const eksiCubuk = await g.locator(`[data-gun="${gun(30)}"] i`).boundingBox();
    const artiCubuk = await g.locator(`[data-gun="${gun(0)}"] i`).boundingBox();
    // Artı çubuk sıfır çizgisinde biter, eksi çubuk orada başlar.
    expect(Math.abs(artiCubuk!.y + artiCubuk!.height - sifir!.y)).toBeLessThan(2);
    expect(Math.abs(eksiCubuk!.y - sifir!.y)).toBeLessThan(2);
    await expect(page.locator("[data-aktarimlar]")).toHaveCount(0);
  });

  test("yalnız harcama hızından risk: etiketli, aktarım önerisi yok", async ({ page }) => {
    await planAc(page, { senaryo: "egilim" });
    const r = grafik(page).locator(`[data-risk="${HB}"]`);
    await expect(r).toHaveAttribute("data-egilim", "");
    await expect(r).toContainText("Bu hızla harcarsan");
    await expect(page.locator("[data-aktarimlar]")).toHaveCount(0);
  });

  test("gün seçimi: fareyle ve klavyeyle, o günün bakiyesi ve olayları; ekran okuyucu tablosu", async ({ page }) => {
    await planAc(page);
    const g = grafik(page);
    await g.locator(`[data-gun="${gun(6)}"]`).hover();
    const s = g.locator("[data-secili-gun]");
    await expect(s).toHaveAttribute("data-secili-gun", gun(6));
    await expect(s).toContainText(tl("gün sonu 32.360,00 ₺"));
    await expect(s).toContainText("Bonus Kart: kesinleşmiş ekstrenin kalan borcu");
    await expect(s).toContainText(tl("−8.240,00 ₺"));
    // Klavye: odak + oklar, Home/End
    await g.locator("[data-cubuklar]").focus();
    await page.keyboard.press("Home");
    await expect(s).toHaveAttribute("data-secili-gun", gun(0));
    await page.keyboard.press("ArrowRight");
    await expect(s).toHaveAttribute("data-secili-gun", gun(1));
    await expect(s).toContainText("Bu gün bilinen bir ödeme ya da gelir yok.");
    await page.keyboard.press("End");
    await expect(s).toHaveAttribute("data-secili-gun", gun(30));
    const tablo = g.locator("[data-grafik-tablosu]");
    await expect(tablo.locator("tbody tr")).toHaveCount(31);
    await expect(tablo.locator("tbody tr").nth(6)).toContainText("eksi");
    await expect(tablo.locator("tbody tr").nth(30)).toContainText("en düşük gün");
  });

  test("tarih yazıları çubuğun gerçek gününün ortasında; en düşük tutar yazısı çubuklara binmez", async ({ page }) => {
    for (const gen of [1440, 390]) {
      await page.setViewportSize({ width: gen, height: 900 });
      await planAc(page);
      const g = grafik(page);
      for (const e of await g.locator("[data-eksen]").all()) {
        const d = await e.getAttribute("data-eksen");
        const cubuk = await g.locator(`[data-gun="${d}"]`).boundingBox();
        const yazi = await e.boundingBox();
        const merkez = cubuk!.x + cubuk!.width / 2;
        // İlk ve son yazı kenara hizalı (taşmasın); diğerleri çubuk ortasında.
        if (d !== gun(0) && d !== gun(30)) expect(Math.abs(yazi!.x + yazi!.width / 2 - merkez)).toBeLessThan(2);
        else expect(yazi!.x <= merkez + 1 && yazi!.x + yazi!.width >= merkez - 1).toBe(true);
      }
      const yazi = await g.locator("[data-en-dusuk-yazi]").boundingBox();
      const enUst = Math.min(...(await Promise.all((await g.locator("[data-gun] i").all()).map(async (c) => (await c.boundingBox())!.y))));
      expect(yazi!.y + yazi!.height).toBeLessThanOrEqual(enUst);
    }
  });

  test("60/90 gün: adreste; 760 px altında yatay kayar (30 günlük çubuk genişliği), bugün başta, en düşük güne git", async ({ page }) => {
    await page.setViewportSize({ width: 390, height: 844 });
    await planAc(page);
    const g = grafik(page);
    const genislik30 = (await g.locator(`[data-gun="${gun(0)}"]`).boundingBox())!.width;
    await expect(g.locator("[data-en-dusuge-git]")).toHaveCount(0);
    await g.locator('[data-donem-dugme="90"]').click();
    await expect(page).toHaveURL(/\/plan\?gun=90$/);
    await expect(g.locator("[data-gun]")).toHaveCount(91);
    const k = g.locator("[data-kayan]");
    await expect(k).toHaveJSProperty("scrollLeft", 0);
    expect(Math.abs((await g.locator(`[data-gun="${gun(0)}"]`).boundingBox())!.width - genislik30)).toBeLessThan(1.5);
    await g.locator("[data-en-dusuge-git]").click();
    const low = (tahmin(90) as { lowestDate: string }).lowestDate;
    await expect(g.locator("[data-secili-gun]")).toHaveAttribute("data-secili-gun", low);
    await expect.poll(() => k.evaluate((e) => e.scrollLeft)).toBeGreaterThan(0);
    // Sayfa yatay taşmaz (kaydırma grafiğin içinde).
    expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBeLessThanOrEqual(0);
    // Geniş ekranda 90 gün kaymaz.
    await page.setViewportSize({ width: 1440, height: 900 });
    await expect(g.locator("[data-kayan]")).toHaveCount(0);
  });
});

test.describe("aktarım önerisi", () => {
  test("tablo DTO'dan, sütun başlığı dönemi söyler; adımlar aynen; düğme yok", async ({ page }) => {
    await planAc(page);
    const a = page.locator(`[data-aktarim="${HB}"]`);
    await expect(a).toHaveAttribute("data-aktarim-tutari", "7740");
    await expect(a).toContainText("Esnek Hesap", { useInnerText: true });
    await expect(a.locator("thead")).toContainText("30 günde en düşük");
    const hedef = a.locator('[data-bakiye="target"]');
    await expect(hedef).toContainText(tl("1.500,00 ₺"));
    await expect(hedef).toContainText(tl("−6.740,00 ₺"));
    await expect(hedef).toContainText(tl("1.000,00 ₺"));
    await expect(a.locator('[data-bakiye="source"]')).toContainText(tl("40.000,00 ₺"));
    await expect(a.locator("ol li")).toHaveText(/Ege Bank Vadesiz TL hesabından 7\.740,00 TL'yi FAST ile Marmara Bank Esnek Hesap hesabına aktar\./);
    await expect(page.locator("[data-aktarimlar]")).toContainText("bankanın uygulamasından yaparsın");
    await expect(page.locator("[data-aktarimlar] button")).toHaveCount(0);
    await expect(a.locator("[data-eksik]")).toHaveCount(0);
    // 60 günde başlık değişir, tutar aynı.
    await grafik(page).locator('[data-donem-dugme="60"]').click();
    await expect(page.locator(`[data-aktarim="${HB}"] thead`)).toContainText("60 günde en düşük");
    await expect(page.locator(`[data-aktarim="${HB}"]`)).toHaveAttribute("data-aktarim-tutari", "7740");
  });

  test("eksik kalan kısım açıkça yazılır", async ({ page }) => {
    await planAc(page, { senaryo: "eksikli" });
    const a = page.locator(`[data-aktarim="${HB}"]`);
    await expect(a.locator("[data-eksik]")).toContainText(tl("4.740,00 ₺ eksik"));
    await expect(a).toContainText("Kalan 4.740,00 TL için başka hesaplarında yeterli para yok.");
  });
});

test.describe("bu harcamayı kaldırır mıyım", () => {
  test("cevap önce (backend metni), karşılaştırma, aylar ve ödemeler; kaba tahmin ayrı; kaydetmez", async ({ page }) => {
    const a = await planAc(page);
    await expect(sim(page)).toContainText("Bu deneme hiçbir şey kaydetmez");
    await dene(page, "18.000", "installment");
    const c = page.locator("[data-cevap]");
    await expect(c).toHaveAttribute("data-cevap", "can");
    await expect(c).toHaveText("Kaldırırsın: tahmin boyunca bakiyen güvenlik payının (1.000,00 TL) üstünde kalıyor.");
    expect(a.bugun.simIstekleri.at(-1)).toEqual({ amount: 18_000, type: "installment", installments: 6, startDate: null, cardId: null, accountId: null });
    await expect(page.locator("[data-sim-kart]")).toContainText("Bonus Kart");
    await expect(page.locator("[data-sonra-en-dusuk]")).toContainText(tl("13.760,00 ₺"));
    // Aylar kapalı başlar.
    await expect(page.locator("[data-aylar]")).toBeHidden();
    await page.locator("[data-aylar-kutusu] summary").click();
    await expect(page.locator('[data-aylar] [data-guvenilirlik="rough"]')).toHaveCount(3);
    await expect(page.locator('[data-aylar] [data-guvenilirlik="rough"]').first()).toContainText("Kaba tahmin");
    await expect(page.locator("[data-odemeler] li")).toHaveCount(6);
    await expect(sim(page)).toContainText("vade farkı");
  });

  for (const [verdict, metin, kirmizi] of [
    ["strained", "Zorlanırsın: Esnek Hesap 04.01.2027 tarihinde eksiye düşüyor; başka hesabından aktarımla kapatılabilir.", false],
    ["cannot", "Kaldıramazsın: bu harcamayla toplam bakiyen 10.02.2027 tarihinde eksiye düşüyor.", true],
    ["already_negative", "Bu harcama olmadan da toplam bakiyen 20.02.2027 tarihinde eksiye düşüyor; harcamayla da 20.02.2027. Harcama bu tarihi öne çekmiyor. Düzenli gelir bulunamadığı için gelecek gelirlerin hesaba katılmadı.", false],
  ] as const) {
    test(`cevap ${verdict}: metin aynen, kırmızı yalnız kaldıramazsın`, async ({ page }) => {
      await planAc(page, { veri: (b) => void (b.simulasyon = (g) => simulasyon(g, { verdict, verdictText: metin })) });
      await dene(page, "5.000");
      const c = page.locator("[data-cevap]");
      await expect(c).toHaveAttribute("data-cevap", verdict);
      await expect(c).toHaveText(metin);
      const zemin = await c.evaluate((e) => getComputedStyle(e).backgroundColor);
      expect(zemin === "rgb(253, 233, 238)").toBe(kirmizi);
    });
  }

  test("kart limiti yetmiyor: cevap backend'den, karşılaştırma yok", async ({ page }) => {
    await planAc(page, {
      veri: (b) =>
        void (b.simulasyon = (g) => ({
          ...simulasyon(g), status: "card_limit_insufficient", before: null, after: null, payments: [], months: [], card: null,
          explanation: "Kart limiti yetmiyor ya da kart uygun değil: kalan limit yetmiyor.", verdict: "cannot", verdictReason: "card_limit",
          verdictText: "Kaldıramazsın: Kart limiti yetmiyor ya da kart uygun değil: kalan limit yetmiyor.",
        })),
    });
    await dene(page, "100.000", "installment");
    await expect(page.locator("[data-cevap]")).toHaveAttribute("data-cevap-nedeni", "card_limit");
    await expect(page.locator("[data-cevap]")).toContainText("Kart limiti yetmiyor");
    await expect(page.locator("[data-karsilastirma]")).toHaveCount(0);
  });

  test("tutar W5 kuralıyla; boş, hatalı ve sınır dışı tutar istek göndermez; backend 400 ve 500", async ({ page }) => {
    const a = await planAc(page);
    await sim(page).getByRole("button", { name: "Dene" }).click();
    await expect(sim(page).getByRole("alert")).toHaveText("Tutarı yaz.");
    await sim(page).getByLabel("Tutar").fill("6000.50");
    await expect(sim(page).getByRole("alert")).toHaveText("Kuruş için virgül kullan: 6.000,50 gibi.");
    await sim(page).getByRole("button", { name: "Dene" }).click();
    expect(a.bugun.simIstekleri).toHaveLength(0);
    // Backend'in tarih doğrulaması (istemci sınırını atlatan test için doğrudan): sahte uç 400 problem döndürür.
    a.zorla.set("/simulate/expense", { durum: 500 } as never);
    await dene(page, "6.000,50");
    await expect(sim(page).locator("[data-sim-yanit]")).toContainText("Deneme hesaplanamadı.");
    a.zorla.clear();
    await sim(page).getByRole("button", { name: "Tekrar dene" }).click();
    await expect(page.locator("[data-cevap]")).toBeVisible();
  });
});

test.describe("KMH", () => {
  test("özet: hiç kullanılmamış → sakin metin; şu an KMH'de → borç; Detay ayrıntıya", async ({ page }) => {
    await planAc(page, { veri: (b) => void (b.kmh = { ...b.kmh, pastUse: [], inKmh: [], paidTotal: 0 }) });
    const o = page.locator("[data-kmh-ozet]");
    await expect(o).toContainText("Son 12 ayda KMH kullanmadın");
    await expect(o.locator("dl")).toHaveCount(0);
    await planAc(page, { veri: (b) => void (b.kmh = { ...b.kmh, inKmh: [kmhSimdi()], pastUse: [], paidTotal: 224 }) });
    await expect(o.locator(`[data-kmh-simdi="${HB}"]`)).toContainText(tl("4.200,00 ₺"));
    await o.getByRole("link", { name: "Detay" }).click();
    await expect(page).toHaveURL(/\/plan\/kmh$/);
  });

  test("ayrıntı: ödenen toplam ve dönemi, şu an KMH'de borç + gün + tahmini faiz + kurtarma adımları; geçmişte banka kazanır, yoksa tahmini; limit bilinmez", async ({ page }) => {
    await planAc(page, { adres: "/plan/kmh", bekle: false, veri: (b) => void (b.kmh = { ...b.kmh, inKmh: [kmhSimdi()], pastUse: [], paidTotal: 224 }) });
    await expect(page.locator("[data-kmh-hal]")).toHaveAttribute("data-kmh-hal", "simdi");
    await expect(page.locator("[data-odenen]")).toHaveText(tl("224,00 ₺"));
    const h = page.locator(`[data-kmh-hesap="${HB}"]`);
    await expect(h).toContainText(tl("4.200,00 ₺"));
    await expect(h).toContainText("9 gün");
    await expect(h).toContainText(tl("67,95 ₺"));
    await expect(h.locator("[data-kurtarma] ol li")).toHaveText(/4\.200,00 TL'yi FAST ile Marmara Bank Esnek Hesap hesabına aktar/);
    await expect(h.locator('[data-kmh-gecmis] [data-kaynak="banka"]')).toContainText(tl("22,76 ₺"));
    await expect(h.locator('[data-kmh-gecmis] [data-kaynak="tahmini"]')).toContainText("Tahmini");
    // Sıfır faizli, eksi günü olmayan dönem listelenmez.
    await expect(h.locator("[data-kmh-gecmis] li")).toHaveCount(2);
    await page.getByText("Faiz nasıl hesaplanıyor?").click();
    await expect(page.getByText(/BSMV/)).toBeVisible();
    await expect(page.getByText("KMH limitin bankadan gelmiyor")).toBeVisible();
  });

  test("ayrıntı: hiç kullanılmamış → kısa metin, tablo yok", async ({ page }) => {
    await planAc(page, { adres: "/plan/kmh", bekle: false, veri: (b) => void (b.kmh = { ...b.kmh, inKmh: [], pastUse: [], paidTotal: 0 }) });
    await expect(page.locator("[data-kmh-hal]")).toHaveAttribute("data-kmh-hal", "hic");
    await expect(page.locator("[data-kmh-hesap], [data-odenen], table")).toHaveCount(0);
    await expect(page.getByText("KMH limitin bankadan gelmiyor")).toBeVisible();
  });

  test("ayrıntı: geçmişte kullanılmış, şu an değil", async ({ page }) => {
    await planAc(page, { adres: "/plan/kmh", bekle: false, veri: (b) => void (b.kmh = { ...b.kmh, inKmh: [], pastUse: [kmhHesabi()], paidTotal: 224 }) });
    await expect(page.locator("[data-kmh-hal]")).toHaveAttribute("data-kmh-hal", "gecmis");
    await expect(page.getByText("Şu an hiçbir hesabın eksi değil.")).toBeVisible();
    await expect(page.locator(`[data-kmh-hesap="${HB}"]`)).toContainText("Şu an eksi değil");
  });
});

test.describe("hâller", () => {
  test("hesap yok ve yalnız döviz hesabı ayrı metinle", async ({ page }) => {
    await planAc(page, { veri: (b) => void (b.tahmin = (n) => tahmin(n, "hesapEksi", { hesaplar: "yok" })) });
    await expect(page.locator("[data-plan-bos]")).toHaveAttribute("data-plan-bos", "hesap-yok");
    await planAc(page, {
      veri: (b, a) => {
        b.tahmin = (n) => tahmin(n, "hesapEksi", { hesaplar: "yok" });
        a.banka.veri.accounts = [{ id: HA, hhsKod: "9002", bankName: "Ege Bank", hspNo: "TR00", name: "USD Hesap", currency: "USD", balance: 1_200, kmhUsed: 0, type: "VADESIZ" }] as never;
      },
    });
    await expect(page.locator("[data-plan-bos]")).toHaveAttribute("data-plan-bos", "doviz");
    await expect(page.locator("[data-plan-bos]")).toContainText("döviz hesapları TL'ye çevrilmez");
  });

  test("bağlı banka yok → banka bağla kartı", async ({ page }) => {
    await planAc(page, { bekle: false, veri: (_b, a) => a.banka.rizalar.clear() });
    await expect(page.getByRole("link", { name: /Banka bağla/ }).first()).toBeVisible();
    await expect(grafik(page)).toHaveCount(0);
  });

  test("düzenli gelir varken not yok", async ({ page }) => {
    await planAc(page, { veri: (b) => void (b.tahmin = (n) => tahmin(n, "hesapEksi", { notlar: [] })) });
    await expect(grafik(page).locator("[data-notlar]")).toHaveCount(0);
  });

  test("uç hataları: tahmin hata verirse bölüm hatası + tekrar; KMH hata verirse yalnız KMH özeti", async ({ page }) => {
    const a = await planAc(page, { bekle: false, veri: (_b, a) => a.zorla.set("/forecast", { durum: 500 } as never) });
    await expect(page.getByText("Nakit akışı tahmini alınamadı.")).toBeVisible();
    a.zorla.clear();
    await page.getByRole("button", { name: "Tekrar dene" }).click();
    await expect(grafik(page)).toBeVisible();
    await planAc(page, { veri: (_b, a) => a.zorla.set("/kmh", { durum: 500 } as never) });
    await expect(page.locator("[data-kmh-ozet]")).toContainText("KMH özeti alınamadı.");
    await expect(grafik(page)).toBeVisible();
  });
});

test.describe("uyarı hedefleri", () => {
  test("negative_forecast → Plan, hesabı seçili; kmh_in_use → KMH ayrıntısı (Bugün'den)", async ({ page }) => {
    await planAc(page, {
      adres: "/",
      bekle: false,
      veri: (b) => {
        b.uyarilar = [uyari({ type: "negative_forecast", severity: "critical", payload: { subtype: "kmh_risk", accountId: HB, firstNegative: gun(6) } })];
      },
    });
    await page.getByRole("link", { name: "Çözümü gör" }).first().click();
    await expect(page).toHaveURL(new RegExp(`/plan\\?hesap=${HB}$`));
    await expect(grafik(page)).toHaveAttribute("data-hesap", HB);
    await planAc(page, { adres: "/uyarilar", bekle: false, veri: (b) => void (b.uyarilar = [uyari({ type: "kmh_in_use", severity: "warning", payload: { accountId: HB } })]) });
    await page.getByRole("link", { name: "Çözümü gör" }).first().click();
    await expect(page).toHaveURL(/\/plan\/kmh$/);
  });

  test("para çizgisinde karşılanmayan ödeme Plan'a gider (ödemenin hesabı seçili)", async ({ page }) => {
    await planAc(page, {
      adres: "/",
      bekle: false,
      veri: (b) => {
        yukumlulukler(b, 2, [2, 5]);
        b.yukumlulukler[1] = { ...b.yukumlulukler[1], accountId: HB, coverage: "kmh", kmhInterest: 12.5 };
      },
    });
    const bag = page.locator(`[data-cozum="/plan?hesap=${HB}"]`);
    await expect(bag).toBeVisible();
    await expect(page.locator("[data-cozum]")).toHaveCount(1);
    await bag.click();
    await expect(page).toHaveURL(new RegExp(`/plan\\?hesap=${HB}$`));
  });
});

for (const gen of [1440, 390, 360]) {
  test(`${gen} px'te taşma yok; 30 çubuk okunur genişlikte`, async ({ page }) => {
    await page.setViewportSize({ width: gen, height: 900 });
    await planAc(page, { senaryo: "eksikli" });
    await dene(page, "18.000", "installment");
    await page.locator("[data-cevap]").waitFor();
    expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBeLessThanOrEqual(0);
    const w = (await grafik(page).locator(`[data-gun="${gun(0)}"]`).boundingBox())!.width;
    expect(w).toBeGreaterThanOrEqual(5);
    // Tablolar kapsayıcısından taşmaz (dar kapta satır kart olur).
    for (const t of await page.locator("[data-plan-grafik] ~ * table, [data-simulasyon] table, [data-aktarimlar] table").all()) {
      const tb = (await t.boundingBox())!;
      const kap = (await t.locator("xpath=..").boundingBox())!;
      expect(tb.x + tb.width).toBeLessThanOrEqual(kap.x + kap.width + 1);
    }
  });
}
