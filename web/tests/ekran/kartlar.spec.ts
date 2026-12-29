import { type Page, expect, test } from "@playwright/test";
import type { SahteBugun } from "../destek/sahte-arka-uc";
import { KOKEN } from "./destek";
import { K1, K2, dongu, gun, kartId, kartlarAc, oneriBolumu, oneriYaniti, secim, tutarKutusu, yuz } from "./kartlar.destek";

/** Kartlar ekranı (W5): kart yüzleri, hâller, banka/sanal kartlar, ekstre özetleri, "Hangi kartla alayım?", düzen. */

const NB = "\u00a0";
const tl = (s: string) => s.replace(/ ₺/g, `${NB}₺`);
const oneriIstekleri = (a: Awaited<ReturnType<typeof kartlarAc>>) => a.istekler.filter((i) => i.yol === "/cards/recommend" && i.yontem === "POST");

test.describe("kart yüzleri", () => {
  test("limit, kalan borç ve son ödeme DTO'dan; renkler sırayla; ekstre özeti; banka kartı ayrı ve küçük", async ({ page }) => {
    await kartlarAc(page, {
      veri: (b, a) => {
        b.kartDongu = [dongu(), dongu({ cardId: K2, bankName: "Ege Bank", cardName: "Gold Kart", sonNo: "1093", availableLimit: 21885.4, creditLimit: 25000, remainingDebt: 3115, periodDebt: 3115, minPayment: 623, remainingMinPayment: 623, daysUntilDue: 14, dueDate: gun(14), upcomingDueDate: gun(14) })];
        a.banka.veri.cards = [
          { id: K1, hhsKod: "9003", bankName: "Marmara Bank", sonNo: "4821", kartTipi: "K", name: "Bonus Kart", lastStatement: null },
          { id: kartId(9), hhsKod: "9002", bankName: "Ege Bank", sonNo: "7788", kartTipi: "B", name: "Ege Banka Kartı", lastStatement: null },
        ];
      },
    });
    const y1 = yuz(page);
    await expect(y1).toContainText(tl("27.600,00 ₺"));
    await expect(y1).toContainText(tl("Kalan borç 8.240,00 ₺"));
    await expect(y1).toContainText(/Limit 40\.000/);
    await expect(y1).toContainText(`••••${NB}4821`);
    await expect(y1.locator("[data-durum]")).toHaveAttribute("data-durum", "notr");
    await expect(y1).toHaveAttribute("data-renk", "mavi");
    await expect(yuz(page, K2)).toHaveAttribute("data-renk", "lacivert");
    await expect(yuz(page, K2)).toContainText(tl("21.885,40 ₺"));
    // Yüzde yazılmaz (doluluk çubuğu yalnız görsel).
    await expect(y1).not.toContainText("%");
    // Ekstre özeti: kalan borç esas, asgari, yeni dönem harcaması (bekleyenler dahil).
    const o = page.locator(`[data-ozet="${K1}"]`);
    await expect(o.getByRole("heading", { name: "Bonus Kart ekstresi" })).toBeVisible();
    await expect(o.locator("[data-kalan]")).toHaveText(tl("8.240,00 ₺"));
    await expect(o).toContainText(tl("1.648,00 ₺"));
    await expect(o.getByText("Yeni dönem harcaması (bekleyenler dahil)")).toBeVisible();
    await expect(o.locator("[data-yeni-donem]")).toHaveText(tl("4.160,00 ₺"));
    await expect(o.getByRole("link", { name: "Ödeme seçenekleri" })).toHaveAttribute("href", `/kartlar/${K1}`);
    // Banka kartı: ad ve son 4 hane, limit/borç yok.
    const bk = page.locator("[data-banka-kartlari]");
    await expect(bk).toContainText("Ege Banka Kartı");
    await expect(bk).toContainText(`••${NB}7788`);
    await expect(bk).not.toContainText("₺");
    // Kredi kartı /cards'ta da var ama banka kartı listesine girmez.
    await expect(bk).not.toContainText("Bonus");
    await y1.click();
    await expect(page).toHaveURL(new RegExp(`/kartlar/${K1}$`));
  });

  test("hâller: ≤ 3 gün kırmızı, 4 gün nötr; gecikme kırmızı; son ödeme geçti asgari ödendi nötr; ödendi; fazla ödeme; limit bilinmiyor; ekstresiz", async ({ page }) => {
    const id = (n: number) => kartId(100 + n);
    await kartlarAc(page, {
      veri: (b) => {
        b.kartDongu = [
          dongu({ cardId: id(1), cardName: "Üç Gün", daysUntilDue: 3, dueDate: gun(3), upcomingDueDate: gun(3) }),
          dongu({ cardId: id(2), cardName: "Dört Gün", daysUntilDue: 4, dueDate: gun(4), upcomingDueDate: gun(4) }),
          dongu({ cardId: id(3), cardName: "Gecikmiş", overdue: true, dueDate: gun(-2), upcomingDueDate: gun(28), daysUntilDue: 28 }),
          dongu({ cardId: id(4), cardName: "Asgarisi Ödenmiş", overdue: false, dueDate: gun(-2), upcomingDueDate: gun(28), daysUntilDue: 28, remainingMinPayment: 0, remainingDebt: 5000 }),
          dongu({ cardId: id(5), cardName: "Ödenmiş", remainingDebt: 0, remainingMinPayment: 0, upcomingDueDate: gun(37), daysUntilDue: 37 }),
          dongu({ cardId: id(6), cardName: "Fazla Ödenmiş", periodDebt: -500, remainingDebt: 0, remainingMinPayment: 0, minPayment: 0 }),
          dongu({ cardId: id(7), cardName: "Limitsiz", creditLimit: null, availableLimit: null, limitSource: null }),
          dongu({ cardId: id(8), cardName: "Yeni Kart", hasStatement: false, statementDate: null, dueDate: null, periodDebt: null, minPayment: null, upcomingDueDate: null, daysUntilDue: null, remainingDebt: 0, remainingMinPayment: 0, interestIfMinPaid: null, nextStatementDate: gun(12) }),
          dongu({ cardId: id(9), cardName: "Hesaplanan", limitSource: "calculated", minPaymentSource: "calculated" }),
        ];
      },
    });
    const durum = (n: number) => yuz(page, id(n)).locator("[data-durum]");
    await expect(durum(1)).toHaveAttribute("data-durum", "risk");
    await expect(durum(1)).toHaveText(/3 gün$/);
    await expect(durum(2)).toHaveAttribute("data-durum", "notr");
    await expect(durum(3)).toHaveAttribute("data-durum", "risk");
    await expect(durum(3)).toContainText("asgari ödenmedi");
    await expect(durum(4)).toHaveAttribute("data-durum", "notr");
    await expect(durum(4)).toContainText("kalan borca faiz işliyor");
    await expect(yuz(page, id(4))).toContainText(tl("Kalan borç 5.000,00 ₺ · ekstre 8.240,00 ₺"));
    await expect(durum(5)).toHaveText(/^Ödendi · sıradaki son ödeme/);
    await expect(durum(5)).toHaveAttribute("data-durum", "notr");
    await expect(yuz(page, id(5)).locator("[data-borc]")).toHaveCount(0);
    await expect(durum(6)).toHaveText("Ödendi · fazla ödeme var");
    await expect(page.locator(`[data-ozet="${id(6)}"]`)).toContainText(tl("−500,00 ₺"));
    await expect(page.locator(`[data-ozet="${id(6)}"]`)).toContainText("(fazla ödeme)");
    await expect(yuz(page, id(7))).toContainText("Limit bilinmiyor");
    await expect(yuz(page, id(7)).locator("[data-limit]")).toHaveCount(0);
    await expect(durum(8)).toContainText("Henüz ekstre yok · ilk kesim");
    // Ekstresiz kartın ekstre özeti yok.
    await expect(page.locator(`[data-ozet="${id(8)}"]`)).toHaveCount(0);
    // Yaklaşık değerler belli ve açıklamalı.
    await expect(yuz(page, id(9))).toContainText("yaklaşık");
    await expect(page.locator(`[data-ozet="${id(9)}"]`)).toContainText("Kullanılabilir limit bankadan gelmedi");
    await expect(page.locator(`[data-ozet="${id(9)}"]`)).toContainText("BDDK oranıyla hesaplandı");
    // Kırmızı yalnız risk: yakın ve gecikmiş kart.
    expect(await page.locator('[data-durum="risk"]').count()).toBe(2);
  });

  test("sanal kart: ayrı küçük listede, tutar yok, kart yüzü değil", async ({ page }) => {
    await kartlarAc(page, { veri: (b) => void b.kartDongu.push(dongu({ cardId: K2, cardName: "Bonus Sanal", sonNo: "9001", isVirtual: true })) });
    await expect(yuz(page, K2)).toHaveCount(0);
    const s = page.locator("[data-sanallar]");
    await expect(s).toContainText("Bonus Sanal");
    await expect(s).toContainText("Sanal");
    await expect(s).not.toContainText("₺");
    await expect(page.locator(`[data-ozet="${K2}"]`)).toHaveCount(0);
  });

  test("beş kart: hepsi, backend sırasıyla, renkler sırayla", async ({ page }) => {
    await kartlarAc(page, { veri: (b) => void (b.kartDongu = [1, 2, 3, 4, 5].map((n) => dongu({ cardId: kartId(n), cardName: `Kart ${n}` }))) });
    const yuzler = page.locator("[data-kart]");
    await expect(yuzler).toHaveCount(5);
    expect(await yuzler.evaluateAll((e) => e.map((x) => x.getAttribute("data-renk")))).toEqual(["mavi", "lacivert", "mavi", "lacivert", "mavi"]);
  });

  test("kart yok (yalnız hesap bağlı); yalnız banka kartı", async ({ page }) => {
    const a = await kartlarAc(page, { veri: (b, a) => { b.kartDongu = []; a.banka.veri.cards = []; } });
    await expect(page.getByText("Bağlı kartın yok", { exact: true })).toBeVisible();
    await expect(page.getByRole("link", { name: "Banka bağla" })).toHaveAttribute("href", "/banka");

    a.banka.veri.cards = [{ id: kartId(9), hhsKod: "9002", bankName: "Ege Bank", sonNo: "7788", kartTipi: "B", name: null, lastStatement: null }];
    await page.reload();
    await expect(page.getByText("Kredi kartın yok. Öneri ve ekstre için bağlı bir kredi kartı gerekir.")).toBeVisible();
    await expect(page.locator("[data-banka-kartlari]")).toContainText("Banka kartı");
    await expect(oneriBolumu(page)).toHaveCount(0);
  });

  test("bir ucun hatası yalnız kendi bölümünü etkiler", async ({ page }) => {
    const a = await kartlarAc(page, {
      veri: (b, a) => {
        a.zorla.set("/cards/cycles", { durum: 500 });
        a.banka.veri.cards = [{ id: kartId(9), hhsKod: "9002", bankName: "Ege Bank", sonNo: "7788", kartTipi: "B", name: "Ege Banka Kartı", lastStatement: null }];
      },
    });
    await expect(page.getByText("Kredi kartların alınamadı.")).toBeVisible();
    await expect(page.locator("[data-banka-kartlari]")).toContainText("Ege Banka Kartı");

    a.zorla.clear();
    a.zorla.set("/cards", { durum: 500 });
    await page.reload();
    await expect(yuz(page)).toBeVisible();
    await expect(page.getByText("Banka kartların alınamadı.")).toBeVisible();
    await expect(oneriBolumu(page)).toBeVisible();
  });
});

test.describe("Hangi kartla alayım?", () => {
  test("yazarken her tuşta istek gitmez; Türkçe tutar; taksit ve ileri tarih gövdede", async ({ page }) => {
    const a = await kartlarAc(page);
    await tutarKutusu(page).pressSequentially("6.000,50", { delay: 40 });
    await expect(oneriBolumu(page).locator("[data-onerilen]")).toBeVisible();
    expect(oneriIstekleri(a)).toHaveLength(1);
    expect(JSON.parse(oneriIstekleri(a)[0]!.govde)).toEqual({ amount: 6000.5, installments: null, date: null });
    // Tek aday: "en iyisi" denmez.
    await expect(oneriBolumu(page)).toContainText("Bu kartla alabilirsin");
    await expect(oneriBolumu(page)).toContainText("Bonus Kart, 37 gün faizsiz");
    await expect(oneriBolumu(page)).toContainText("37 gün faizsiz, harcamadan sonra kalan limit 21.600,00 TL (bankadan).");

    // Taksit ve tarih aynı bekleme penceresinde değişince tek istek gider.
    await oneriBolumu(page).getByLabel("Taksit").selectOption("3");
    await oneriBolumu(page).getByLabel("Ne zaman?").fill(gun(30));
    await expect.poll(() => JSON.parse(oneriIstekleri(a).at(-1)!.govde)).toEqual({ amount: 6000.5, installments: 3, date: gun(30) });
    expect(oneriIstekleri(a).length).toBeLessThanOrEqual(3);
  });

  test("geçersiz tutar: noktalı kuruş, eksi, çok büyük, boş; istek gitmez", async ({ page }) => {
    const a = await kartlarAc(page);
    const k = tutarKutusu(page);
    const hata = oneriBolumu(page).getByRole("alert");
    for (const [g, m] of [
      ["6000.50", "Kuruş için virgül kullan: 6.000,50 gibi."],
      ["-100", "Tutar sıfırdan büyük olmalı."],
      ["0", "Tutar sıfırdan büyük olmalı."],
      ["200.000.000", "Tutar en çok 100.000.000 ₺ olabilir."],
      ["6,000.50", "Tutarı 6.000 ya da 6.000,50 gibi yaz."],
    ] as const) {
      await k.fill(g);
      await expect(hata).toHaveText(m);
      await expect(k).toHaveAttribute("aria-invalid", "true");
    }
    await k.fill("");
    await expect(hata).toHaveCount(0);
    await expect(oneriBolumu(page)).toContainText("Tutarı yaz");
    await page.waitForTimeout(600);
    expect(oneriIstekleri(a)).toHaveLength(0);
  });

  test("eski isteğin geç gelen yanıtı yenisinin üstüne yazmaz", async ({ page }) => {
    const a = await kartlarAc(page, {
      veri: (b) => {
        b.oneriGecikmesi = (amount) => (amount === 1000 ? 2500 : 0);
        b.oneri = (g) => oneriYaniti(g, { recommended: secim({ reason: `Tutar ${g.amount} için öneri.` }) });
      },
    });
    await tutarKutusu(page).fill("1.000");
    await expect.poll(() => oneriIstekleri(a).length).toBe(1);
    await tutarKutusu(page).fill("2.000");
    await expect(oneriBolumu(page)).toContainText("Tutar 2000 için öneri.");
    await page.waitForTimeout(3000); // 1.000'in yanıtı bu arada geldi
    await expect(oneriBolumu(page)).toContainText("Tutar 2000 için öneri.");
    await expect(oneriBolumu(page)).not.toContainText("Tutar 1000");
  });

  test("diğer kartlar, kapalı başlayan elenenler; öneri yoksa açıklama; backend doğrulama hatası", async ({ page }) => {
    const a = await kartlarAc(page, {
      veri: (b) => {
        b.oneri = (g) =>
          oneriYaniti(g, {
            alternatives: [secim({ cardId: K2, cardName: "Gold Kart", interestFreeDays: 16, reason: "16 gün faizsiz, harcamadan sonra kalan limit 15.885,00 TL (hesaplandı)." })],
            excluded: [{ cardId: kartId(3), bankName: "Anadolu Bank", cardName: "World", sonNo: "5555", reason: "Önceki dönemin asgari ödemesi yapılmamış (gecikmede)." }],
          });
      },
    });
    await tutarKutusu(page).fill("6000");
    await expect(oneriBolumu(page)).toContainText("Önerilen kart");
    await expect(oneriBolumu(page).locator("[data-alternatif]")).toContainText("Gold Kart, 16 gün faizsiz");
    const el = oneriBolumu(page).locator("details");
    await expect(el).not.toHaveAttribute("open", "");
    await expect(el.getByText("Önceki dönemin asgari ödemesi yapılmamış (gecikmede).")).toBeHidden();
    await el.getByText("Uygun olmayan kartlar (1)").click();
    await expect(el.getByText("Önceki dönemin asgari ödemesi yapılmamış (gecikmede).")).toBeVisible();

    a.bugun.oneri = (g) => oneriYaniti(g, { recommended: null, explanation: "Uygun kredi kartı yok: kartlar gecikmede ya da kalan limit yetmiyor." });
    await tutarKutusu(page).fill("7000");
    await expect(oneriBolumu(page).locator("[data-oneri-yok]")).toHaveText("Uygun kredi kartı yok: kartlar gecikmede ya da kalan limit yetmiyor.");

    a.zorla.set("/cards/recommend", { durum: 400, code: "invalid_date", title: "Harcama tarihi bugün ile bir yıl sonrası arasında olmalı." });
    await tutarKutusu(page).fill("8000");
    await expect(oneriBolumu(page).getByRole("alert")).toHaveText("Harcama tarihi bugün ile bir yıl sonrası arasında olmalı.");
  });
});

test.describe("düzen", () => {
  const ikiKart = (b: SahteBugun) =>
    void (b.kartDongu = [dongu(), dongu({ cardId: K2, cardName: "Gold Kart" })]);

  test("1440: iki sütun (kartlar + ekstreler solda, öneri sağda); 760 altı: kartlar → öneri → ekstreler", async ({ page }) => {
    await page.setViewportSize({ width: 1440, height: 900 });
    await kartlarAc(page, { veri: ikiKart });
    let k = (await yuz(page).boundingBox())!;
    let o = (await oneriBolumu(page).boundingBox())!;
    let e = (await page.locator(`[data-ozet="${K1}"]`).boundingBox())!;
    expect(o.x).toBeGreaterThan(k.x + k.width - 1);
    expect(e.y).toBeGreaterThan(k.y);
    expect(Math.abs(e.x - k.x)).toBeLessThan(2);

    await page.setViewportSize({ width: 390, height: 844 });
    k = (await yuz(page, K2).boundingBox())!;
    o = (await oneriBolumu(page).boundingBox())!;
    e = (await page.locator(`[data-ozet="${K1}"]`).boundingBox())!;
    expect(o.y).toBeGreaterThan(k.y + k.height - 1);
    expect(e.y).toBeGreaterThan(o.y + o.height - 1);
  });

  for (const [g, y] of [[1440, 900], [390, 844]] as const) {
    test(`${g} px: başlık ilk karta yapışık değil; büyük tutarlar geniş Archivo (125%)`, async ({ page }) => {
      await page.setViewportSize({ width: g, height: y });
      await kartlarAc(page, { veri: ikiKart });
      const h1 = (await page.getByRole("heading", { name: "Kartlar", level: 1 }).boundingBox())!;
      const kart = (await yuz(page).boundingBox())!;
      expect(kart.y - (h1.y + h1.height)).toBeGreaterThanOrEqual(16);
      expect(await yuz(page).locator("[data-limit]").evaluate((e) => getComputedStyle(e).fontStretch)).toBe("125%");
      await page.goto(`/kartlar/${K1}`);
      expect(await page.locator("[data-kalan-borc]").evaluate((e) => getComputedStyle(e).fontStretch)).toBe("125%");
    });
  }

  for (const g of [360, 390]) {
    test(`${g} px'te taşma yok (uzun adlar, büyük tutarlar)`, async ({ page }) => {
      await page.setViewportSize({ width: g, height: 800 });
      await kartlarAc(page, {
        veri: (b) => void (b.kartDongu = [dongu({ cardName: "Çok Uzun Adlı Platinum Business Kredi Kartı", availableLimit: 12345678.9, creditLimit: 99999999, remainingDebt: 1234567.89, periodDebt: 2234567.89 })]),
      });
      await expect(yuz(page)).toBeVisible();
      await tutarKutusu(page).fill("100.000.000");
      await expect(oneriBolumu(page).locator("[data-onerilen]")).toBeVisible();
      const tasma = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
      expect(tasma).toBeLessThanOrEqual(0);
    });
  }

  for (const tema of ["acik", "koyu"] as const) {
    test(`${tema}: kart yüzü yazılarının kontrastı ≥ 4,5; lacivert kart zeminden ayrılır`, async ({ page, context }) => {
      await context.addCookies([{ name: "fc_tema", value: tema, url: KOKEN }]);
      await kartlarAc(page, { veri: ikiKart });
      await expect(yuz(page, K2)).toBeVisible();
      const olcum = await kontrastlar(page);
      for (const o of olcum.yazilar) expect(o.oran, `${o.renk}: ${o.metin}`).toBeGreaterThanOrEqual(4.5);
      // Lacivert kartın zemini (ya da çerçevesi) sayfa zemininden ayrılır.
      expect(olcum.lacivertZemin).toBeGreaterThanOrEqual(tema === "koyu" ? 1.3 : 3);
    });
  }
});

/** Kart yüzlerindeki her metin düğümünün renginin, kartın (ya da yazının kendi kutusunun) zeminine kontrastı. */
async function kontrastlar(page: Page) {
  return page.evaluate(() => {
    const rgb = (c: string) => {
      const m = c.match(/[\d.]+/g)!.map(Number);
      return { r: m[0]!, g: m[1]!, b: m[2]!, a: m[3] ?? 1 };
    };
    const lum = (c: { r: number; g: number; b: number }) => {
      const f = (v: number) => ((v /= 255) <= 0.03928 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4);
      return 0.2126 * f(c.r) + 0.7152 * f(c.g) + 0.0722 * f(c.b);
    };
    const oran = (a: { r: number; g: number; b: number }, b: { r: number; g: number; b: number }) => {
      const [x, y] = [lum(a), lum(b)].sort((p, q) => q - p);
      return (x! + 0.05) / (y! + 0.05);
    };
    const karis = (ust: { r: number; g: number; b: number; a: number }, alt: { r: number; g: number; b: number }) => ({
      r: ust.r * ust.a + alt.r * (1 - ust.a), g: ust.g * ust.a + alt.g * (1 - ust.a), b: ust.b * ust.a + alt.b * (1 - ust.a),
    });
    const yazilar: { metin: string; oran: number; renk: string }[] = [];
    for (const kart of document.querySelectorAll<HTMLElement>("[data-kart]")) {
      const kz = rgb(getComputedStyle(kart).backgroundColor);
      for (const el of kart.querySelectorAll<HTMLElement>("*")) {
        if (![...el.childNodes].some((n) => n.nodeType === 3 && n.textContent!.trim())) continue;
        const st = getComputedStyle(el);
        const kendi = rgb(st.backgroundColor);
        const zemin = kendi.a > 0 ? karis(kendi, kz) : kz;
        yazilar.push({ metin: el.textContent!.trim().slice(0, 30), oran: oran(rgb(st.color), zemin), renk: kart.dataset.renk! });
      }
    }
    const lac = document.querySelector<HTMLElement>('[data-renk="lacivert"]')!;
    const sayfa = [lac.parentElement, document.querySelector("main"), document.body, document.documentElement]
      .map((e) => (e ? rgb(getComputedStyle(e).backgroundColor) : { r: 255, g: 255, b: 255, a: 0 }))
      .find((c) => c.a > 0) ?? { r: 255, g: 255, b: 255, a: 1 };
    const ls = getComputedStyle(lac);
    const lacivertZemin = Math.max(oran(rgb(ls.backgroundColor), sayfa), oran(rgb(ls.borderTopColor), sayfa));
    return { yazilar, lacivertZemin };
  });
}
