import { type Locator, type Page, expect, test } from "@playwright/test";
import { gunSonra } from "../destek/sahte-arka-uc";
import { hazirla, uyari, yuklendi, yukumlulukler } from "./bugun.destek";

/**
 * Bugün (W3): büyük sayının hâlleri, "Nasıl hesaplandı?" penceresi, para çizgisi, özet, son hareketler, uyarı bölümü,
 * bağlantı hâlleri, bölüm hatası, iskelet yüksekliği, taşma. Sahte backend DTO'ları backend'in biçiminde.
 */
const NB = "\u00a0";
const tl = (s: string) => s.replace(/ ₺/g, `${NB}₺`);
const limit = (p: Page) => p.locator("[data-hal]");
const cizgi = (p: Page) => p.locator("[data-cizgi]");

test.describe("büyük sayı", () => {
  test("normal: kalan büyük, altında limit, harcanan, maaşa gün", async ({ page }) => {
    await hazirla(page);
    await page.goto("/");
    await yuklendi(page);
    await expect(limit(page)).toHaveAttribute("data-hal", "normal");
    await expect(limit(page)).toContainText(tl("1.500,00 ₺bugün kaldı"));
    await expect(limit(page)).toContainText(tl("Günlük limitin 1.725,00 ₺, bugün 225,00 ₺ harcadın. Maaşa 10 gün var."));
    await expect(limit(page).locator(".risk")).toHaveCount(0);
  });

  test("bugün harcama yok", async ({ page }) => {
    await hazirla(page, { veri: (b) => Object.assign(b.safeToSpend, { spentToday: 0, remainingToday: 1725 }) });
    await page.goto("/");
    await yuklendi(page);
    await expect(limit(page)).toHaveAttribute("data-hal", "harcamaYok");
    await expect(limit(page)).toContainText(tl("Bugün henüz harcama yok; günlük limitin 1.725,00 ₺."));
  });

  test("limit aşıldı: iki sayı yan yana, fark yazılmaz, kırmızı değil", async ({ page }) => {
    await hazirla(page, { veri: (b) => Object.assign(b.safeToSpend, { spentToday: 2000, remainingToday: 0 }) });
    await page.goto("/");
    await yuklendi(page);
    await expect(limit(page)).toHaveAttribute("data-hal", "asildi");
    await expect(limit(page)).toContainText("Bugünkü limitini aştın");
    await expect(limit(page)).toContainText(tl("Bugün 2.000,00 ₺ harcadın · günlük limitin 1.725,00 ₺."));
    await expect(limit(page)).not.toContainText("bugün kaldı");
    await expect(limit(page)).not.toContainText("275");
    await expect(limit(page).locator(".risk")).toHaveCount(0);
  });

  test("bütçe açığı: ödemeler nakdi aşıyor, kırmızı", async ({ page }) => {
    await hazirla(page, {
      veri: (b) => Object.assign(b.safeToSpend, { cashStartOfDay: 20000, deficit: 11000, dailyLimit: 0, spentToday: 0, remainingToday: 0 }),
    });
    await page.goto("/");
    await yuklendi(page);
    await expect(limit(page)).toHaveAttribute("data-hal", "acik");
    await expect(limit(page).locator(".risk")).toHaveText(tl("11.000,00 ₺"));
    await expect(limit(page)).toContainText("bütçe açığı");
    await expect(limit(page)).toContainText("Maaşa kadar ayrılan ödemeler gün başı nakdini aşıyor.");
  });

  test("güvenlik payı eksik: ödemelere yetiyor, kırmızı değil", async ({ page }) => {
    await hazirla(page, {
      veri: (b) => Object.assign(b.safeToSpend, { cashStartOfDay: 30500, deficit: 500, dailyLimit: 0, spentToday: 0, remainingToday: 0 }),
    });
    await page.goto("/");
    await yuklendi(page);
    await expect(limit(page)).toHaveAttribute("data-hal", "tampon");
    await expect(limit(page)).toContainText("Bugün için harcama payı kalmadı");
    await expect(limit(page)).toContainText(tl("Ödemelerin karşılanıyor, ama güvenlik payından 500,00 ₺ eksik kalıyor."));
    await expect(limit(page)).not.toContainText("aşıyor");
    await expect(limit(page).locator(".risk")).toHaveCount(0);
  });

  test("limit sıfır (açık yok)", async ({ page }) => {
    await hazirla(page, { veri: (b) => Object.assign(b.safeToSpend, { dailyLimit: 0, spentToday: 0, remainingToday: 0 }) });
    await page.goto("/");
    await yuklendi(page);
    await expect(limit(page)).toHaveAttribute("data-hal", "sifir");
    await expect(limit(page)).toContainText(tl("Bugün için harcama payı kalmadıGünlük limitin 0,00 ₺."));
  });

  for (const [kaynak, metin, cizgiMetni] of [
    ["setting", "Maaşa 10 gün var (maaş günü ayarından).", "Maaşa kadar"],
    ["transfer_in", "Sonraki düzenli gelirine 10 gün var.", "Sonraki düzenli gelirine kadar"],
    ["rolling_30", "Düzenli gelir bulunamadı; limit önümüzdeki 10 güne bölündü.", "Önümüzdeki 10 günde"],
  ] as const) {
    test(`maaş günü kaynağı ${kaynak}`, async ({ page }) => {
      await hazirla(page, { veri: (b) => Object.assign(b.safeToSpend, { paydaySource: kaynak }) });
      await page.goto("/");
      await yuklendi(page);
      await expect(limit(page)).toContainText(metin);
      await expect(page.locator("[data-cizgi-basligi]")).toContainText(cizgiMetni);
      if (kaynak !== "setting") {
        await expect(limit(page)).not.toContainText(/maaş/i);
        await expect(page.locator("[data-cizgi-basligi]")).not.toContainText(/maaş/i);
      }
    });
  }

  test("TL vadesiz hesap yoksa limit yerine açıklama", async ({ page }) => {
    await hazirla(page, { veri: (b) => void (b.overview.dailyLimit = null) });
    await page.goto("/");
    await yuklendi(page);
    await expect(limit(page)).toHaveAttribute("data-hal", "hesapYok");
    await expect(limit(page)).not.toContainText("₺");
  });
});

test.describe("Nasıl hesaplandı?", () => {
  test("kendi adresinde açılır, geri tuşu kapatır; satırlar DTO alanları", async ({ page }) => {
    await hazirla(page);
    await page.goto("/");
    await yuklendi(page);
    await page.getByRole("link", { name: "Nasıl hesaplandı?" }).click();
    await expect(page).toHaveURL(/\/gunluk-limit$/);
    const p = page.getByRole("dialog", { name: "Günlük limitin nasıl hesaplandı?" });
    await expect(p).toBeVisible();
    for (const [ad, deger] of [
      ["Gün başı nakit", "48.250,00 ₺"],
      ["Maaşa kadar ayrılan ödemeler", "30.000,00 ₺"],
      ["Güvenlik payı", "1.000,00 ₺"],
      ["Gün sayısı", "10 gün"],
      ["Günlük limit", "1.725,00 ₺"],
      ["Bugün harcadığın", "225,00 ₺"],
      ["Bugün kalan", "1.500,00 ₺"],
    ] as const)
      await expect(p.locator("div", { has: page.locator("dt", { hasText: ad }) }).last().locator("dd")).toHaveText(tl(deger));
    await expect(p).toContainText("Bugün kartla harcadığın buraya değil");
    await expect(p).toContainText("Gün başı nakit 48.250,00 TL − ayrılan 30.000,00 TL − tampon 1.000,00 TL, 10 güne bölündü.");
    await page.goBack();
    await expect(page).toHaveURL(/\/$/);
    await expect(page.getByRole("dialog")).toHaveCount(0);
    await expect(limit(page)).toBeVisible();
  });

  test("doğrudan açılınca Tamam Bugün'e götürür; harcama yoksa kart notu yok", async ({ page }) => {
    await hazirla(page, { veri: (b) => Object.assign(b.safeToSpend, { spentToday: 0, remainingToday: 1725 }) });
    await page.goto("/gunluk-limit");
    const p = page.getByRole("dialog");
    await expect(p.getByText("Gün başı nakit", { exact: true })).toBeVisible();
    await expect(p).not.toContainText("Bugün kartla harcadığın");
    await expect(page.getByRole("link", { name: "Bugün", exact: true })).toHaveAttribute("aria-current", "page");
    await p.getByRole("button", { name: "Tamam" }).click();
    await expect(page).toHaveURL(/\/$/);
    await expect(page.getByRole("dialog")).toHaveCount(0);
  });

  for (const [g, y] of [[390, 460], [1440, 420]] as const)
    test(`alçak ekranda (${g}×${y}) Tamam görünür ve altta sabit; içerik kayar`, async ({ page }) => {
      await hazirla(page);
      await page.setViewportSize({ width: g, height: y });
      await page.goto("/gunluk-limit");
      const p = page.getByRole("dialog");
      await expect(p.getByText("Gün başı nakit", { exact: true })).toBeVisible();
      const tamam = p.getByRole("button", { name: "Tamam" });
      const ilk = (await tamam.boundingBox())!;
      expect(ilk.y + ilk.height).toBeLessThanOrEqual(y);
      expect(ilk.y).toBeGreaterThanOrEqual(0);
      // Gövde kayar, düğme yerinde kalır; en alttaki açıklamaya kaydırılabilir.
      const aciklama = p.getByText("10 güne bölündü.", { exact: false });
      await aciklama.scrollIntoViewIfNeeded();
      await expect(aciklama).toBeInViewport();
      const son = (await tamam.boundingBox())!;
      expect(Math.abs(son.y - ilk.y)).toBeLessThan(1);
      await tamam.click();
      await expect(page).toHaveURL(/\/$/);
    });

  test("açıkta açık satırı kırmızı, tamponda değil", async ({ page }) => {
    await hazirla(page, { veri: (b) => Object.assign(b.safeToSpend, { cashStartOfDay: 30500, deficit: 500, dailyLimit: 0, spentToday: 0, remainingToday: 0 }) });
    await page.goto("/gunluk-limit");
    const p = page.getByRole("dialog");
    await expect(p.getByText("Güvenlik payından eksik")).toBeVisible();
    await expect(p.locator("dd.risk")).toHaveCount(0);
  });
});

// ---------------------------------------------------------------- para çizgisi

async function cakismaYok(page: Page) {
  const kutular = await page.locator("[data-cizgi] li[data-sira]").evaluateAll((l) =>
    l.map((e) => ({ sira: e.getAttribute("data-sira"), ...JSON.parse(JSON.stringify(e.getBoundingClientRect())) })),
  );
  for (const sira of ["ust", "alt"]) {
    const s = kutular.filter((k) => k.sira === sira).sort((a, b) => a.left - b.left);
    for (let i = 1; i < s.length; i++) expect(s[i]!.left, `${sira}: ${i}. etiket öncekiyle çakışıyor`).toBeGreaterThanOrEqual(s[i - 1]!.right - 0.5);
  }
}

test.describe("para çizgisi", () => {
  test("ödeme yoksa çizgi yok, tek satır metin", async ({ page }) => {
    const a = await hazirla(page, { veri: (b) => yukumlulukler(b, 0) });
    for (const g of [1440, 390]) {
      await page.setViewportSize({ width: g, height: 900 });
      await page.goto("/");
      await yuklendi(page);
      await expect(page.locator("[data-cizgi-basligi]")).toHaveText("Maaşa kadar bilinen ödeme yok.");
      await expect(page.locator("[data-cizgi]")).toHaveCount(0);
      await expect(page.getByRole("region", { name: "Ödemeler" }).locator("[data-bolum-hata], [data-iskelet]")).toHaveCount(0);
    }
    // Mobilde geçmiş hareketler de istenmez (çizgi yok).
    expect(a.istekler.some((i) => i.yol.startsWith("/transactions?from="))).toBe(false);
  });

  for (const n of [1, 5, 12, 20]) {
    test(`${n} ödeme: her kalem bir etikette, etiketler çakışmaz, başlık totalKnown`, async ({ page }) => {
      const a = await hazirla(page, { veri: (b) => yukumlulukler(b, n) });
      for (const g of [1440, 390, 360]) {
        await page.setViewportSize({ width: g, height: 900 });
        await page.goto("/");
        await yuklendi(page);
        await cizgi(page).locator("li[data-etiket='bugun']").waitFor();
        const adet = await page.locator("[data-cizgi] li[data-adet]").evaluateAll((l) => l.reduce((t, e) => t + Number(e.getAttribute("data-adet")), 0));
        expect(adet).toBe(n + 1); // + maaş (gelir, /forecast)
        await cakismaYok(page);
        const toplam = a.bugun.yukumlulukler.reduce((t, i) => t + Number(i.known), 0);
        await expect(page.locator("[data-cizgi-basligi]")).toHaveText(
          `Maaşa kadar ${new Intl.NumberFormat("tr-TR", { minimumFractionDigits: 2 }).format(toplam)}${NB}₺ ödeme var`,
        );
      }
      // Ufuk maaştan önceki son güne kadar (days 10 → 9).
      expect(a.istekler.some((i) => i.yol === "/obligations?days=9")).toBe(true);
      expect(a.istekler.some((i) => i.yol === "/forecast?days=30")).toBe(true);
    });
  }

  test("aynı gün tek işaret ve tek etiket; tutarlar toplanmaz", async ({ page }) => {
    await hazirla(page, { veri: (b) => yukumlulukler(b, 3, [4, 4, 4]) });
    await page.goto("/");
    await yuklendi(page);
    await expect(cizgi(page).locator("[data-isaret]")).toHaveCount(1); // 3 ödeme tek işaret; maaş günü yalnız daire (işaret çizilmez)
    const e = cizgi(page).locator("li[data-adet='3']");
    await expect(e).toContainText("3 ödeme");
    await expect(e).not.toContainText("303"); // 100 + 101 + 102 toplanmaz
    await expect(e.locator(".gorunmez")).toContainText(tl("Fatura 1, 100,00 ₺"));
  });

  test("maaş günü 1 gün sonra: ufuk 0 (yalnız bugün)", async ({ page }) => {
    const a = await hazirla(page, {
      veri: (b) => {
        Object.assign(b.safeToSpend, { until: gunSonra(b.bugun, 1), days: 1 });
        yukumlulukler(b, 2, [0, 1]);
      },
    });
    await page.goto("/");
    await yuklendi(page);
    expect(a.istekler.some((i) => i.yol === "/obligations?days=0")).toBe(true);
    await expect(page.locator("[data-cizgi-basligi]")).toHaveText(tl("Maaşa kadar 100,00 ₺ ödeme var"));
  });

  test("maaş 90 günden uzaksa çizgi 90 günde kesilir", async ({ page }) => {
    const a = await hazirla(page, { veri: (b) => Object.assign(b.safeToSpend, { until: gunSonra(b.bugun, 120), days: 120 }) });
    await page.goto("/");
    await yuklendi(page);
    expect(a.istekler.some((i) => i.yol === "/obligations?days=90")).toBe(true);
    expect(a.istekler.some((i) => i.yol === "/forecast?days=90")).toBe(true);
    await expect(page.locator("[data-cizgi-basligi]")).toContainText("90 gün içinde");
  });

  for (const genislik of [390, 1440]) {
    test(`${genislik} px: etiket ne kadar uzun olursa olsun çizgiye, işarete ve daireye değmez, alandan taşmaz`, async ({ page }) => {
      await hazirla(page, {
        veri: (b) => {
          // Yan yana günler: etiketler iki sıraya dağılır; hepsinde iki satıra saran KMH metni ve uzun ad.
          yukumlulukler(b, 6, [1, 2, 3, 4, 5, 6]);
          b.yukumlulukler.forEach((y, i) =>
            Object.assign(y, { coverage: "kmh", shortAmount: 26000 + i, kmhInterest: 1067.4 + i, label: `Çok uzun bir ödeme adı ${i + 1}` }),
          );
        },
      });
      await page.setViewportSize({ width: genislik, height: 900 });
      await page.goto("/");
      await yuklendi(page);
      const c = cizgi(page);
      await expect(c.locator('li[data-sira="ust"]').first()).toBeVisible();
      await expect(c.locator('li[data-sira="alt"]').first()).toBeVisible();
      const kesisim = await c.evaluate((el) => {
        const k = (e: Element) => e.getBoundingClientRect();
        const ust = (a: DOMRect, b: DOMRect) => a.left < b.right && b.left < a.right && a.top < b.bottom && b.top < a.bottom;
        const engeller = Array.from(el.querySelectorAll("[data-hat], [data-isaret], [data-nokta]"), k);
        const alan = k(el.querySelector("[data-sira]")!.closest("ol")!);
        const sorunlar: string[] = [];
        for (const e of el.querySelectorAll<HTMLElement>("li[data-sira]")) {
          const r = k(e);
          if (r.top < alan.top - 0.5 || r.bottom > alan.bottom + 0.5) sorunlar.push(`${e.dataset.etiket} alandan taşıyor`);
          for (const g of engeller) if (ust(r, g)) sorunlar.push(`${e.dataset.etiket} (${e.dataset.sira}) çizgiye/işarete değiyor`);
        }
        return sorunlar;
      });
      expect(kesisim).toEqual([]);
    });
  }

  test("karşılama: kmh ve short kırmızı ve yazılı; gelirle ve hesabı bilinmeyen kırmızı değil", async ({ page }) => {
    await hazirla(page, {
      veri: (b) => {
        yukumlulukler(b, 4, [1, 3, 5, 7]);
        Object.assign(b.yukumlulukler[0]!, { coverage: "kmh", shortAmount: 2600, kmhInterest: 67.4, label: "Kira" });
        Object.assign(b.yukumlulukler[1]!, { coverage: "short", shortAmount: 3000, label: "Okul" });
        Object.assign(b.yukumlulukler[2]!, { coverage: "covered_after_income", label: "Fatura" });
        Object.assign(b.yukumlulukler[3]!, { coverage: "unknown_account", label: "Kart" });
      },
    });
    await page.goto("/");
    await yuklendi(page);
    const etiket = (ad: string) => cizgi(page).locator("li", { hasText: ad });
    await expect(etiket("Kira")).toContainText(tl("KMH limitin yeterse ~67,40 ₺ faiz"));
    await expect(etiket("Okul")).toContainText(tl("3.000,00 ₺ eksik"));
    await expect(etiket("Fatura")).toContainText("Gelirle karşılanır");
    await expect(etiket("Kart")).toContainText("Hesabı bilinmiyor");
    const renk = (l: Locator) => l.locator("b").evaluate((e) => getComputedStyle(e).color);
    const kirmizi = await renk(etiket("Kira"));
    expect(await renk(etiket("Okul"))).toBe(kirmizi);
    expect(await renk(etiket("Fatura"))).not.toBe(kirmizi);
    expect(await renk(etiket("Kart"))).not.toBe(kirmizi);
    await expect(cizgi(page).locator("[data-isaret]").nth(0)).toHaveClass(/isaretRisk/);
  });

  test("390 px: yana kayar, klavyeyle kaydırılır, sıralı liste; geçmiş düzenli ödemeler solda", async ({ page }) => {
    const a = await hazirla(page, {
      veri: (b) => {
        b.hareketler.push(
          { ...b.hareketler[0]!, id: "g1", title: "Yurt kirası", amount: 9000, occurredAt: new Date(Date.now() - 6 * 86_400_000).toISOString(), recurringItemId: "r-yurt" },
          { ...b.hareketler[0]!, id: "g2", title: "Netflix", amount: 229.99, occurredAt: new Date(Date.now() - 4 * 86_400_000).toISOString(), recurringItemId: "r-n" },
        );
      },
    });
    await page.setViewportSize({ width: 390, height: 844 });
    await page.goto("/");
    await yuklendi(page);
    const bolge = page.getByRole("region", { name: /Ödeme çizelgesi/ });
    await expect(bolge.getByRole("list")).toBeVisible();
    await expect(bolge.locator("li", { hasText: "Yurt kirası" })).toContainText("ödendi");
    const sira = await bolge.locator("li").evaluateAll((l) => l.map((e) => e.textContent ?? ""));
    expect(sira.findIndex((t) => t.includes("Yurt kirası"))).toBeLessThan(sira.findIndex((t) => t.startsWith("Bugün")));
    expect(sira.findIndex((t) => t.startsWith("Bugün"))).toBeLessThan(sira.findIndex((t) => t.includes("Kira")));
    expect(a.istekler.some((i) => /^\/transactions\?from=\d{4}-\d{2}-\d{2}&to=\d{4}-\d{2}-\d{2}&limit=200$/.test(i.yol))).toBe(true);
    // Bugün ortada açılır.
    const orta = await bolge.evaluate((e) => {
      const b = e.querySelector("[data-etiket='bugun']")!.getBoundingClientRect();
      const r = e.getBoundingClientRect();
      return Math.abs(b.left + b.width / 2 - (r.left + r.width / 2));
    });
    expect(orta).toBeLessThan(40);
    await bolge.focus();
    const once = await bolge.evaluate((e) => e.scrollLeft);
    await page.keyboard.press("ArrowRight");
    await page.keyboard.press("ArrowRight");
    await expect.poll(() => bolge.evaluate((e) => e.scrollLeft)).toBeGreaterThan(once);
    expect(await page.evaluate(() => document.documentElement.scrollWidth - innerWidth)).toBeLessThanOrEqual(0);
  });

  test("web'de geçmiş istenmez", async ({ page }) => {
    const a = await hazirla(page);
    await page.goto("/");
    await yuklendi(page);
    await cizgi(page).locator("li[data-etiket='bugun']").waitFor();
    expect(a.istekler.filter((i) => i.yol.startsWith("/transactions?from=")).length).toBe(0);
  });
});

// ---------------------------------------------------------------- özet, hareketler, uyarılar

test("özet: TL nakit, diğer para birimi ayrı ve çevrilmeden; kart borcu; KMH", async ({ page }) => {
  await hazirla(page, {
    veri: (b) => Object.assign(b.overview, { cash: [{ paraBirimi: "TRY", total: 48250 }, { paraBirimi: "USD", total: 1250 }], kmhUsed: 2600 }),
  });
  await page.goto("/");
  await yuklendi(page);
  const o = page.getByRole("region", { name: "Özet" });
  await expect(o).toContainText(tl("Nakit48.250,00 ₺"));
  await expect(o).toContainText(`1.250,00${NB}USD`);
  await expect(o).toContainText(tl("Kart borcu12.400,50 ₺"));
  await expect(o).toContainText(tl("KMH2.600,00 ₺"));
});

test("son hareketler: kategorisiz gri ve sorusuz, bekliyor, taksit, iade; satırlar tıklanmaz", async ({ page }) => {
  const a = await hazirla(page);
  await page.goto("/");
  await yuklendi(page);
  const h = page.getByRole("region", { name: "Son hareketler" });
  await expect(h.getByRole("listitem")).toHaveCount(6);
  await expect(h.getByRole("listitem").filter({ hasText: "Shell" })).toContainText("Bekliyor");
  await expect(h.getByRole("listitem").filter({ hasText: "Teknosa" })).toContainText("3/6");
  await expect(h.getByRole("listitem").filter({ hasText: "Zara" })).toContainText("İade");
  const kategorisiz = h.getByRole("listitem").filter({ hasText: "Yerel Esnaf" }).getByText("Kategorisiz");
  await expect(kategorisiz).toHaveClass(/ikincil/);
  await expect(h.getByRole("list").getByRole("button")).toHaveCount(0);
  await expect(h.getByRole("list").getByRole("link")).toHaveCount(0);
  await expect(h).not.toContainText("?");
  expect(a.istekler.some((i) => i.yol === "/transactions?limit=6")).toBe(true);
});

test.describe("uyarı bölümü", () => {
  test("en yüksek şiddet öne çıkar (eşitse en yeni), en çok iki diğeri; mobilde yalnız öne çıkan + bağlantı", async ({ page }) => {
    await hazirla(page, {
      veri: (b) => {
        b.uyarilar = [
          uyari({ title: "Eski uyarı", createdAt: "2026-12-01T00:00:00Z" }),
          uyari({ title: "Yeni uyarı", createdAt: "2026-12-28T00:00:00Z" }),
          uyari({ title: "Bilgi uyarısı", severity: "info", createdAt: "2026-12-29T00:00:00Z" }),
          uyari({ title: "Kapanmış kritik", severity: "critical", resolvedAt: "2026-12-28T00:00:00Z" }),
        ];
      },
    });
    await page.goto("/");
    await yuklendi(page);
    const u = page.getByRole("region", { name: "Şimdi ilgilen" });
    await expect(u.getByRole("alert")).toContainText("Yeni uyarı");
    await expect(u.getByRole("alert").getByRole("link", { name: "Çözümü gör" })).toHaveAttribute("href", "/plan"); // negative_forecast, hesabı yok (W6)
    await expect(u.locator("li")).toHaveCount(2);
    await expect(u.locator("li").nth(0)).toContainText("Eski uyarı");
    await expect(u.locator("li").nth(1)).toContainText("Bilgi uyarısı");
    await expect(u).not.toContainText("Kapanmış kritik");

    await page.setViewportSize({ width: 390, height: 844 });
    await expect(u.locator("li")).toHaveCount(0);
    await expect(u.getByRole("link", { name: "Diğer uyarılar (2)" })).toHaveAttribute("href", "/uyarilar");
  });

  test("uyarı yoksa sakin metin", async ({ page }) => {
    await hazirla(page);
    await page.goto("/");
    await yuklendi(page);
    await expect(page.getByRole("region", { name: "Uyarılar" })).toContainText("Şu an ilgilenmen gereken bir şey yok.");
  });

  test("bilinmeyen tip: yalnız başlık, bölüm bozulmaz", async ({ page }) => {
    await hazirla(page, { veri: (b) => void (b.uyarilar = [uyari({ type: "yeni_bir_tip", severity: "info", title: "Yeni tip", payload: { garip: [1, 2] } })]) });
    await page.goto("/");
    await yuklendi(page);
    await expect(page.getByRole("region", { name: "Uyarılar" })).toContainText("Yeni tip");
    await expect(page.getByRole("region", { name: "Uyarılar" }).getByRole("link", { name: "Ayrıntıyı gör" })).toBeVisible();
  });
});

// ---------------------------------------------------------------- bağlantı hâlleri

test.describe("bağlantı hâlleri", () => {
  test("banka yok: yalnız Banka bağla, sahte sıfır yok", async ({ page }) => {
    const a = await hazirla(page, { rizalar: [] });
    await page.goto("/");
    await expect(page.getByRole("link", { name: "Banka bağla" })).toBeVisible();
    await expect(page.locator("main")).not.toContainText("₺");
    expect(a.sayi("/safe-to-spend") + a.sayi("/overview") + a.sayi("/sync")).toBe(0);
  });

  test("ilk eşitleme sürüyor: bilgi, sayı yok; bitince sayfa dolar", async ({ page }) => {
    const a = await hazirla(page, {
      rizalar: [{ syncedUntil: null, lastSync: { kind: "backfill", status: "running", startedAt: new Date().toISOString(), finishedAt: null } }],
      esitlemeAtla: false,
    });
    await page.goto("/");
    await expect(page.getByRole("heading", { name: "Hareketlerin bankadan geliyor" })).toBeVisible();
    await expect(page.locator("main")).not.toContainText("₺");
    a.banka.ilkYuklemeBitir([...a.banka.rizalar.keys()][0]!);
    await expect(limit(page)).toBeVisible({ timeout: 10_000 });
    expect(a.sayi("/sync")).toBe(0); // eşitleme sürerken kendiliğinden istek yok
  });

  test("bütün bağlantılar kapalı", async ({ page }) => {
    await hazirla(page, { rizalar: [{ rizaDrm: "I" }, { rizaDrm: "S", hhsKod: "9002" }] });
    await page.goto("/");
    await expect(page.getByRole("heading", { name: "Banka bağlantıların kapandı" })).toBeVisible();
    await expect(page.getByRole("link", { name: "Yeniden bağla" })).toHaveAttribute("href", "/banka");
    await expect(page.locator("main")).not.toContainText("₺");
  });

  test("bir bankada ilk yükleme sürerken diğerinin verisi görünür", async ({ page }) => {
    await hazirla(page, {
      rizalar: [{}, { hhsKod: "9003", syncedUntil: null, lastSync: { kind: "backfill", status: "running", startedAt: new Date().toISOString(), finishedAt: null } }],
    });
    await page.goto("/");
    await yuklendi(page);
    await expect(page.getByText("Marmara Bank için hareketler hâlâ geliyor")).toBeVisible();
  });
});

// ---------------------------------------------------------------- hata, iskelet, taşma

test.describe("bölüm hatası yalnız o bölümde", () => {
  for (const [uc, bolum] of [
    ["/transactions", "Son hareketler"],
    ["/overview", "Özet"],
    ["/alerts", "Uyarılar"],
  ] as const) {
    test(`${uc} 500`, async ({ page }) => {
      await hazirla(page, { veri: (_b, a) => void a.zorla.set(uc, { durum: 500 }) });
      await page.goto("/");
      await page.locator("[data-bolum-hata]").first().waitFor();
      await expect(page.locator("[data-bolum-hata]")).toHaveCount(1);
      await expect(page.getByRole("region", { name: bolum }).locator("[data-bolum-hata]")).toContainText("Tekrar dene");
      await expect(limit(page)).toContainText("bugün kaldı");
      await expect(cizgi(page).locator("li[data-etiket='bugun']")).toBeVisible();
    });
  }

  test("/safe-to-spend 500: limit ve ona bağlı çizgi hata, diğerleri çalışır; tekrar dene", async ({ page }) => {
    const a = await hazirla(page, { veri: (_b, a) => void a.zorla.set("/safe-to-spend", { durum: 500, kez: 2 }) });
    await page.goto("/");
    await page.locator("[data-bolum-hata]").first().waitFor();
    await expect(page.getByRole("region", { name: "Günlük limit" }).locator("[data-bolum-hata]")).toBeVisible();
    await expect(page.getByRole("region", { name: "Özet" })).toContainText("Nakit");
    await expect(page.getByRole("region", { name: "Son hareketler" }).getByRole("listitem")).toHaveCount(6);
    expect(a.zorla.has("/safe-to-spend")).toBe(false);
    await page.getByRole("region", { name: "Günlük limit" }).getByRole("button", { name: "Tekrar dene" }).click();
    await expect(limit(page)).toContainText("bugün kaldı");
  });
});

test("yükleme iskeleti dolu bölümle aynı yükseklikte", async ({ page }) => {
  for (const g of [1440, 390]) {
    await hazirla(page, {
      veri: (_b, a) => {
        for (const y of ["/overview", "/safe-to-spend", "/obligations", "/forecast", "/transactions", "/alerts"]) a.yolGecikmesi.set(y, 1500);
      },
    });
    await page.setViewportSize({ width: g, height: 900 });
    await page.goto("/");
    const bolumler = ["Günlük limit", "Özet", "Ödemeler", "Son hareketler"];
    await page.locator("[data-iskelet]").first().waitFor();
    const olc = () => Promise.all(bolumler.map((b) => page.getByRole("region", { name: b }).evaluate((e) => e.getBoundingClientRect().height)));
    const once = await olc();
    await yuklendi(page);
    const sonra = await olc();
    for (let i = 0; i < bolumler.length; i++) expect(Math.abs(sonra[i]! - once[i]!), `${bolumler[i]} @${g}px: ${once[i]} → ${sonra[i]}`).toBeLessThanOrEqual(1);
  }
});

test("uzun tutar ve 40 karakterlik adlarla 360–1440 px yatay taşma yok", async ({ page }) => {
  const UZUN = "Çok Uzun İşyeri Adı Ticaret Limited Şirk"; // 40 karakter
  await hazirla(page, {
    veri: (b) => {
      Object.assign(b.safeToSpend, { remainingToday: 1234567.89, dailyLimit: 1234567.89, cashStartOfDay: 1234567.89, reserved: 1234567.89, spentToday: 1234567.89 });
      Object.assign(b.overview, { cash: [{ paraBirimi: "TRY", total: 1234567.89 }, { paraBirimi: "EUR", total: 1234567.89 }], cardDebt: 1234567.89, kmhUsed: 1234567.89 });
      yukumlulukler(b, 6);
      for (const y of b.yukumlulukler) Object.assign(y, { label: UZUN, known: 1234567.89 });
      for (const h of b.hareketler) Object.assign(h, { title: UZUN, amount: 1234567.89 });
      b.uyarilar = [uyari({ title: `${UZUN} ${UZUN}` }), uyari({ severity: "info", title: UZUN }), uyari({ severity: "info", title: UZUN })];
    },
  });
  for (const g of [360, 390, 768, 1440]) {
    await page.setViewportSize({ width: g, height: 900 });
    for (const yol of ["/", "/gunluk-limit", "/uyarilar"]) {
      await page.goto(yol);
      if (yol === "/uyarilar") await page.getByRole("heading", { name: "Şimdi ilgilen" }).waitFor();
      else await yuklendi(page);
      const tasma = await page.evaluate(() => document.documentElement.scrollWidth - innerWidth);
      expect(tasma, `${yol} @${g}px`).toBeLessThanOrEqual(0);
    }
    // Büyük sayı tek satırda ve kapsayıcısını aşmıyor.
    await page.goto("/");
    await yuklendi(page);
    const asim = await limit(page).evaluate((e) => {
      const s = e.querySelector("p > span")!.getBoundingClientRect();
      return s.right - e.getBoundingClientRect().right;
    });
    expect(asim, `büyük sayı @${g}px`).toBeLessThanOrEqual(0);
  }
});
