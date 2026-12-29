import { test } from "@playwright/test";
import { gunSonra } from "../destek/sahte-arka-uc";
import { GORUNTU, KOKEN } from "./destek";
import { hazirla, uyari, yuklendi } from "./bugun.destek";

/**
 * W3 ekran görüntüleri (tests/ekran/cikti): Bugün'ün her hâli ve Uyarılar, 1440 ve 390 px, açık/koyu. Test turundan
 * ayrı: `npm run ekran:goruntu` (yalnız @goruntu); `npm run ekran` bunları atlar.
 */
type Hal = { ad: string; yol?: string; hazirla: NonNullable<Parameters<typeof hazirla>[1]> };

const UYARILAR = () => [
  uyari({ severity: "critical", title: "Bonus kartın son ödemesi 2 gün sonra, hesaplarında yeterli para yok", type: "card_due_insufficient",
    payload: { dueDate: "2027-01-02", remainingDebt: 12400.5, payAmount: 8000, shortfall: 4400.5, steps: ["Anadolu Bank vadesizden 8.000,00 TL öde", "Kalan 4.400,50 TL için bankanla görüş"], explanation: "Son ödemeye kadar hesaplarındaki para borcun tamamına yetmiyor." } }),
  uyari(),
  uyari({ type: "subscription_price_increase", severity: "info", subtype: null, title: "Spotify aboneliğin pahalandı", payload: { oldAmount: 59.99, newAmount: 99, yearlyImpact: 468.12, changedAt: "2026-12-20" }, readAt: new Date().toISOString() }),
  uyari({ type: "consent_expiring", severity: "warning", subtype: null, title: "Marmara Bank bağlantınızın süresi 10.01.2027 tarihinde doluyor", payload: { consentId: "c", hhsKod: "9003", erisimIzniSonTrh: "2027-01-10T00:00:00+03:00" } }),
  uyari({ type: "salary_missing", severity: "info", subtype: null, title: "Kasım maaşın gecikti", resolvedAt: "2026-11-17T09:00:00Z", payload: {} }),
];

const HALLER: Hal[] = [
  { ad: "normal", hazirla: { veri: (b) => void (b.uyarilar = UYARILAR()) } },
  { ad: "harcama-yok", hazirla: { veri: (b) => Object.assign(b.safeToSpend, { spentToday: 0, remainingToday: 1725 }) } },
  { ad: "limit-asildi", hazirla: { veri: (b) => Object.assign(b.safeToSpend, { spentToday: 2000, remainingToday: 0 }) } },
  { ad: "butce-acigi", hazirla: { veri: (b) => {
    Object.assign(b.safeToSpend, { cashStartOfDay: 20000, deficit: 11000, dailyLimit: 0, spentToday: 0, remainingToday: 0 });
    b.yukumlulukler[0]!.coverage = "kmh"; b.yukumlulukler[0]!.kmhInterest = 67.4; b.yukumlulukler[0]!.shortAmount = 2600;
    b.uyarilar = UYARILAR();
  } } },
  { ad: "guvenlik-payi-eksik", hazirla: { veri: (b) => Object.assign(b.safeToSpend, { cashStartOfDay: 30500, deficit: 500, dailyLimit: 0, spentToday: 0, remainingToday: 0 }) } },
  { ad: "maas-bulunamadi", hazirla: { veri: (b) => Object.assign(b.safeToSpend, { paydaySource: "rolling_30", until: gunSonra(b.bugun, 30), days: 30 }) } },
  { ad: "banka-yok", hazirla: { rizalar: [] } },
  { ad: "ilk-esitleme", hazirla: { rizalar: [{ syncedUntil: null, lastSync: { kind: "backfill", status: "running", startedAt: new Date().toISOString(), finishedAt: null } }] } },
  { ad: "baglantilar-kapali", hazirla: { rizalar: [{ rizaDrm: "I" }] } },
  { ad: "bolum-hatasi", hazirla: { veri: (_b, a) => void a.zorla.set("/transactions", { durum: 500 }) } },
  { ad: "limit-penceresi", yol: "/gunluk-limit", hazirla: {} },
  { ad: "uyarilar", yol: "/uyarilar", hazirla: { veri: (b) => void (b.uyarilar = UYARILAR()) } },
];

for (const h of HALLER) {
  for (const tema of ["acik", "koyu"] as const) {
    for (const g of [1440, 390]) {
      test(`@goruntu ${h.ad} ${tema} ${g}px`, async ({ page, context }) => {
        await hazirla(page, h.hazirla);
        await context.addCookies([{ name: "fc_tema", value: tema, url: KOKEN }]);
        await page.setViewportSize({ width: g, height: g === 390 ? 844 : 900 });
        await page.goto(h.yol ?? "/");
        if (h.yol === "/uyarilar") await page.getByRole("heading", { name: "Şimdi ilgilen" }).waitFor();
        else if (h.hazirla.rizalar?.length === 0 || h.ad === "ilk-esitleme" || h.ad === "baglantilar-kapali")
          await page.locator("main h2").first().waitFor();
        else await yuklendi(page);
        if (h.yol === "/gunluk-limit") await page.getByRole("dialog").getByText("Gün başı nakit", { exact: true }).waitFor();
        await page.waitForTimeout(150);
        await page.screenshot({ ...GORUNTU, path: `tests/ekran/cikti/bugun-${h.ad}-${tema}-${g}.png`, fullPage: true });
      });
    }
  }
}
