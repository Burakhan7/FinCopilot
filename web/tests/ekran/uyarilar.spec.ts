import { type Page, expect, test } from "@playwright/test";
import { hazirla, uid, uyari } from "./bugun.destek";

/** Uyarılar ekranı (W3): bölümler, payload, adımlar, neden, bilinmeyen tip, okundu işareti ve zil. */
const KART = uid(1);
const IKINCI = uid(4);
const OKUNMUS = uid(5);
const SIMDI = () =>
  uyari({
    id: KART,
    type: "card_due_insufficient",
    severity: "critical",
    subtype: "partial",
    title: "Bonus kartın son ödemesi 2 gün sonra, hesaplarında yeterli para yok",
    payload: {
      cardId: "k1", dueDate: "2027-01-02", daysLeft: 2, remainingDebt: 12400.5, status: "partial", payAmount: 8000, shortfall: 4400.5,
      steps: ["Anadolu Bank vadesizden 8.000,00 TL öde", "Kalan 4.400,50 TL için bankanla görüş"],
      explanation: "Son ödemeye kadar hesaplarındaki para borcun tamamına yetmiyor.",
    },
  });

async function ac(page: Page) {
  await page.goto("/uyarilar");
  await page.getByRole("heading", { name: "Uyarılar", level: 1 }).waitFor();
}

test("bölümler: şimdi ilgilen, bilgi, kapananlar; başlık aynen, payload, adımlar, neden", async ({ page }) => {
  await hazirla(page, {
    veri: (b) => {
      b.uyarilar = [
        uyari({ id: uid(2), type: "subscription_price_increase", severity: "info", subtype: null, title: "Spotify aboneliğin pahalandı", payload: { oldAmount: 59.99, newAmount: 99, yearlyImpact: 468.12 } }),
        SIMDI(),
        uyari({ id: uid(3), type: "salary_missing", severity: "info", title: "Kasım maaşın gecikti", resolvedAt: "2026-11-17T09:00:00Z", payload: {} }),
      ];
    },
  });
  await ac(page);
  await expect(page.getByText("Durum düzelince uyarı kendiliğinden kapanır.")).toBeVisible();
  const simdi = page.getByRole("region", { name: "Şimdi ilgilen" });
  const kart = simdi.getByRole("article", { name: /Bonus kartın son ödemesi/ });
  await expect(kart.getByRole("heading")).toContainText("Bonus kartın son ödemesi 2 gün sonra, hesaplarında yeterli para yok");
  await expect(kart).toContainText("Son ödemeye kadar hesaplarındaki para borcun tamamına yetmiyor.");
  await expect(kart.getByRole("listitem")).toHaveText(["Anadolu Bank vadesizden 8.000,00 TL öde", "Kalan 4.400,50 TL için bankanla görüş"]);
  await expect(kart).toContainText("Kalan borç12.400,50");
  await expect(kart).toContainText("Kartının son ödemesi 3 gün içindeyse");
  // Hedef ekran henüz yok: "Çözümü gör" bu ekranın kendisine gideceği için düğme gösterilmez.
  await expect(kart.getByRole("link")).toHaveCount(0);
  const bilgi = page.getByRole("region", { name: "Bilgi" });
  await expect(bilgi).toContainText("Spotify aboneliğin pahalandı");
  await expect(bilgi).toContainText("Yıllık etkisi468,12");
  await expect(bilgi).toContainText("Düzenli ödemelerinde tutar değişince haber veririz.");
  const kapanan = page.getByRole("region", { name: "Kapananlar" });
  await expect(kapanan).toContainText("Kasım maaşın gecikti");
  await expect(kapanan).toContainText("17 Kasım kapandı");
  // Sıra: şimdi ilgilen → bilgi → kapananlar.
  const sira = await page.locator("main h2").allTextContents();
  expect(sira).toEqual(["Şimdi ilgilen", "Bilgi", "Kapananlar"]);
});

test("bilinmeyen tip ve bozuk payload ekranı bozmaz", async ({ page }) => {
  await hazirla(page, {
    veri: (b) => {
      b.uyarilar = [
        uyari({ type: "gelecekte_eklenecek", severity: "warning", title: "Yeni bir uyarı türü", payload: { x: { y: 1 } } }),
        uyari({ type: "negative_forecast", title: "Bozuk payload", payload: { text: 12, transfers: "yok", lowest: "çok" } }),
        uyari({ type: "kmh_in_use", title: "KMH, kurtarma yok", payload: null }),
      ];
    },
  });
  await ac(page);
  const simdi = page.getByRole("region", { name: "Şimdi ilgilen" });
  await expect(simdi.getByRole("article")).toHaveCount(3);
  await expect(simdi).toContainText("Yeni bir uyarı türü");
  await expect(simdi).toContainText("Bozuk payload");
  await expect(simdi).toContainText("KMH, kurtarma yok");
});

test("görünen okunmamışlar tek tek okundu işaretlenir; zil sayısı izler", async ({ page }) => {
  const a = await hazirla(page, {
    veri: (b) => {
      b.uyarilar = [SIMDI(), uyari({ id: IKINCI }), uyari({ id: OKUNMUS, severity: "info", readAt: new Date().toISOString() })];
    },
  });
  await page.goto("/");
  const zil = page.getByRole("link", { name: /^Uyarılar/ });
  await expect(zil).toHaveAccessibleName("Uyarılar, 2 yeni");
  await zil.click();
  await expect(page).toHaveURL(/\/uyarilar$/);
  await expect.poll(() => a.istekler.filter((i) => i.yontem === "PUT").map((i) => i.yol).sort()).toEqual([`/alerts/${IKINCI}/read`, `/alerts/${KART}/read`].sort());
  await expect(zil).toHaveAccessibleName("Uyarılar");
  // Okunmuş ve kapanmış uyarı için istek yok.
  expect(a.istekler.some((i) => i.yol === `/alerts/${OKUNMUS}/read`)).toBe(false);
});

test("ekranda görünmeyen uyarı işaretlenmez; kaydırınca işaretlenir", async ({ page }) => {
  const a = await hazirla(page, {
    veri: (b) => {
      b.uyarilar = Array.from({ length: 8 }, (_, i) => uyari({ id: uid(100 + i), createdAt: new Date(Date.now() - i * 60_000).toISOString() }));
    },
  });
  await page.setViewportSize({ width: 1440, height: 700 });
  await ac(page);
  await page.getByRole("article").first().waitFor();
  await page.waitForTimeout(500);
  const isaretli = () => a.istekler.filter((i) => i.yontem === "PUT").length;
  const ilk = isaretli();
  expect(ilk).toBeGreaterThan(0);
  expect(ilk).toBeLessThan(8);
  for (const m of await page.getByRole("article").all()) await m.scrollIntoViewIfNeeded();
  await expect.poll(isaretli).toBe(8);
});

test("okundu işareti hata verirse ekran bozulmaz", async ({ page }) => {
  await hazirla(page, {
    veri: (b, a) => {
      b.uyarilar = [SIMDI()];
      a.zorla.set(`/alerts/${KART}/read`, { durum: 500 });
    },
  });
  await ac(page);
  await page.waitForTimeout(800);
  await expect(page.getByRole("article")).toContainText("Bonus kartın son ödemesi");
  await expect(page.getByRole("link", { name: /^Uyarılar/ })).toHaveAccessibleName("Uyarılar, 1 yeni");
});

test("Bugün'deki Çözümü gör uyarının kendisine gider", async ({ page }) => {
  await hazirla(page, { veri: (b) => void (b.uyarilar = [uyari({ id: uid(6), severity: "info", title: "Bilgi" }), SIMDI()]) });
  await page.goto("/");
  await page.getByRole("link", { name: "Çözümü gör", exact: true }).click();
  await expect(page).toHaveURL(new RegExp(`/uyarilar#uyari-${KART}$`));
  const kart = page.locator(`[id="uyari-${KART}"]`);
  await expect(kart).toBeFocused();
  await expect(kart).toBeInViewport();
  await expect(kart.getByRole("listitem").first()).toBeVisible();
});

test("uyarı yoksa boş hâl", async ({ page }) => {
  await hazirla(page);
  await ac(page);
  await expect(page.getByText("Şu an uyarın yok")).toBeVisible();
});

test("liste hata verirse tekrar dene", async ({ page }) => {
  const a = await hazirla(page, {
    veri: (b, a) => {
      b.uyarilar = [SIMDI()];
      a.zorla.set("/alerts", { durum: 500 });
    },
  });
  await ac(page);
  await page.getByRole("button", { name: "Tekrar dene" }).waitFor();
  a.zorla.delete("/alerts");
  await page.getByRole("button", { name: "Tekrar dene" }).click();
  await expect(page.getByRole("article")).toHaveCount(1);
});
