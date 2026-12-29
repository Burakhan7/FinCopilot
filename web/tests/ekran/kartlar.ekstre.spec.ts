import { type Page, expect, test } from "@playwright/test";
import type { SahteArkaUc, SahteBugun } from "../destek/sahte-arka-uc";
import { uyari } from "./bugun.destek";
import { K1, gun, kartId, kartlarAc, plan } from "./kartlar.destek";

/** Ekstre ve ödeme seçenekleri (W5, /kartlar/{id}): plan hâl tablosu, adımlar, seçenekler, taksitler, 404, uyarı hedefi. */

const NB = "\u00a0";
const tl = (s: string) => s.replace(/ ₺/g, `${NB}₺`);
const hal = (p: Page) => p.locator("[data-hal]");
const adim = (text: string, transfer = false) => ({ accountId: "a1", accountName: "Vadesiz", bankName: transfer ? "Ege Bank" : "Marmara Bank", amount: 1, transfer, text });

async function ekstreAc(page: Page, p: Record<string, unknown>, veri?: (b: SahteBugun, a: SahteArkaUc) => void) {
  const a = await kartlarAc(page, {
    adres: `/kartlar/${K1}`,
    veri: (b, a) => {
      b.odemePlani.set(K1, plan(p));
      veri?.(b, a);
    },
  });
  await expect(page.getByRole("heading", { name: "Bonus Kart ekstresi", level: 1 })).toBeVisible();
  return a;
}

test("tam ödeme: kalan borç, adımlar sırayla, bankadan ödenir (düğme yok), seçenekler, notlar, kart hareketleri", async ({ page }) => {
  await ekstreAc(page, { steps: [adim("Marmara Bank Vadesiz hesabından 8.240,00 TL öde.")] });
  await expect(page.locator("[data-kalan-borc]")).toHaveText(tl("8.240,00 ₺"));
  await expect(page.getByText(/son ödeme .*, 6 gün kaldı/)).toBeVisible();
  await expect(hal(page)).toHaveAttribute("data-renk", "mavi");
  await expect(hal(page).getByRole("heading")).toHaveText("Tamamını ödeyebilirsin");
  await expect(hal(page)).toContainText("8.240,00 TL borç 1 hesaptan son ödeme günü kadar ödenebilir");
  await expect(page.getByRole("list", { name: "Ödeme adımları" }).getByRole("listitem")).toHaveText(["Marmara Bank Vadesiz hesabından 8.240,00 TL öde."]);
  await expect(page.getByText("Ödemeyi bankanın uygulamasından yaparsın; FinCopilot para göndermez.")).toBeVisible();
  await expect(page.getByRole("button", { name: /öde/i })).toHaveCount(0);

  const sec = page.locator("[data-secenekler]");
  await expect(sec.locator('[data-secenek="tamami"]')).toContainText(tl("Tamamını öde 8.240,00 ₺"));
  await expect(sec.locator('[data-secenek="tamami"]')).toContainText("Faiz yok");
  await expect(sec.locator('[data-secenek="asgari"]')).toContainText(tl("Yalnız asgari 1.648,00 ₺"));
  await expect(sec.locator('[data-secenek="asgari"]')).toContainText(tl("yaklaşık 278,51 ₺ faiz"));
  await expect(sec).toContainText("Sadece asgari ödenirse kalan 6.592,00 TL'ye aylık %3,25 akdi faiz.");
  // "Hiç ödeme"de tutar yok (lateInterest yalnız asgari ödenemediğinde gelir).
  await expect(sec.locator('[data-secenek="hic"]')).toHaveText("Hiç ödemeGecikme faizi işler, kredi notunu etkileyebilir.");
  // KMH ve nakit avans seçenek değil (yalnız backend notunda "önerilmez").
  await expect(sec).not.toContainText(/KMH|nakit avans/i);
  await expect(page.locator("[data-notlar]")).toContainText("KMH ve nakit avans önerilmez");

  await expect(page.locator("[data-yeni-donem]")).toHaveText(tl("4.160,00 ₺"));
  await expect(page.getByText("Yeni dönem harcaması (bekleyenler dahil)")).toBeVisible();
  await expect(page.getByRole("link", { name: "Kart hareketleri" })).toHaveAttribute("href", `/hareketler?kart=${K1}`);
  await expect(page.getByRole("link", { name: "← Kartlar" })).toHaveAttribute("href", "/kartlar");
});

test("tam ödeme başka bankadan aktarımla: başlık söyler, adım Aktarım etiketli", async ({ page }) => {
  await ekstreAc(page, {
    steps: [adim("Ege Bank Vadesiz hesabından 29.999,39 TL'yi FAST ile Marmara Bank hesabına aktar (ya da başka banka kartı ödemesiyle öde).", true)],
  });
  await expect(hal(page).getByRole("heading")).toHaveText("Aktarımla tamamını ödeyebilirsin");
  await expect(page.locator("[data-aktarim]")).toContainText("Aktarım");
});

test("gelir gelince: sakin, ödeme tarihiyle", async ({ page }) => {
  await ekstreAc(page, {
    status: "full_after_income", payFrom: gun(3),
    explanation: "Bugünkü bakiye yetmiyor. Maaş gelince yeterli; arasında öde.",
  });
  await expect(hal(page)).toHaveAttribute("data-renk", "mavi");
  await expect(hal(page).getByRole("heading")).toHaveText("Gelir gelince tamamını ödeyebilirsin");
  await expect(hal(page)).toContainText("tarihinden sonra öde.");
  await expect(hal(page)).toContainText("Bugünkü bakiye yetmiyor. Maaş gelince yeterli; arasında öde.");
});

test("kısmi ve asgari eksik: kırmızı, tutarlar DTO'dan; gecikme faizi yalnız asgari eksikte", async ({ page }) => {
  const a = await ekstreAc(page, {
    status: "partial", severity: "warning", payAmount: 5000, remainingAfter: 3240, shortfall: 3240,
    interest: { carriedAmount: 3240, monthlyRate: 0.0325, days: 30, interest: 105.3, taxes: 31.59, total: 136.89, explanation: "…" },
    explanation: "Tamamı yetmiyor: en çok 5.000,00 TL ödenebilir (asgari 1.648,00 TL).",
  });
  await expect(hal(page)).toHaveAttribute("data-renk", "kirmizi");
  await expect(hal(page).getByRole("heading")).toHaveText("Tamamı yetmiyor");
  await expect(hal(page)).toContainText(tl("En çok ödenebilir5.000,00 ₺"));
  await expect(hal(page)).toContainText(tl("Kalan3.240,00 ₺"));
  await expect(hal(page)).toContainText(tl("Tahmini faiz136,89 ₺"));

  a.bugun.odemePlani.set(K1, plan({ status: "shortfall", severity: "critical", payAmount: 1000, shortfall: 648, remainingAfter: 7240, lateInterest: 12.5, steps: [adim("Marmara Bank Vadesiz hesabından 1.000,00 TL öde.")], explanation: "Asgari ödeme (1.648,00 TL) bile karşılanamıyor: 648,00 TL eksik." }));
  await page.reload();
  await expect(hal(page)).toHaveAttribute("data-renk", "kirmizi");
  await expect(hal(page).getByRole("heading")).toHaveText("Asgari ödeme karşılanamıyor");
  await expect(hal(page)).toContainText(tl("Asgariden eksik648,00 ₺"));
  await expect(hal(page)).toContainText(tl("Tahmini gecikme faizi12,50 ₺"));
  await expect(page.locator('[data-secenek="hic"]')).not.toContainText("₺");
});

test("gecikme (overdue) kırmızı şerit; son ödeme geçti ama asgari ödendi: nötr, kalan borca faiz işliyor", async ({ page }) => {
  const a = await ekstreAc(page, { overdue: true, dueDate: gun(-2), status: "partial", notes: ["Son ödeme günü geçti; borç hemen ödenmeli."] });
  await expect(page.locator('[data-serit="gecikme"]')).toHaveText("Son ödeme günü geçti; asgari ödeme yapılmadı.");
  await expect(page.locator('[data-serit="gecikme"]')).toHaveAttribute("role", "alert");

  a.bugun.odemePlani.set(K1, plan({ overdue: false, dueDate: gun(-2), remainingDebt: 5000, remainingMinPayment: 0, status: "full" }));
  await page.reload();
  await expect(page.locator('[data-serit="faiz"]')).toHaveText("Son ödeme günü geçti; asgari ödendi, kalan borca faiz işliyor.");
  await expect(page.locator('[data-serit="faiz"]')).not.toHaveAttribute("role", "alert");
  await expect(page.locator('[data-serit="gecikme"]')).toHaveCount(0);
  await expect(page.getByText(/kalan asgari/)).toContainText(tl("kalan asgari 0,00 ₺"));
  // Asgari ödenmiş: "Yalnız asgari 0 ₺" ve "Hiç ödeme" yok; kalanın bedeli faiz.
  await expect(page.locator('[data-secenek="asgari"]')).toContainText(tl("Asgari ödendi, kalanı sonrayaklaşık 278,51 ₺ faiz"));
  await expect(page.locator('[data-secenek="hic"]')).toHaveCount(0);
  // Kısmen ödenmiş: kalan ve ekstre borcu ikisi de.
  await expect(page.getByText(/ekstre borcu/)).toContainText(tl("ekstre borcu 8.240,00 ₺"));
});

test("borç yok (fazla ödeme dahil) ve ekstre yok: nötr, seçenek yok", async ({ page }) => {
  const a = await ekstreAc(page, {
    status: "paid", periodDebt: -500, remainingDebt: 0, remainingMinPayment: 0, minPayment: 0, steps: [], interestIfMinPaid: null,
    explanation: "Bu ekstrenin ödenecek borcu yok.",
  });
  await expect(hal(page)).toHaveAttribute("data-renk", "notr");
  await expect(hal(page).getByRole("heading")).toHaveText("Bu ekstrenin borcu yok");
  await expect(page.getByText("(fazla ödeme)")).toBeVisible();
  await expect(page.locator("[data-secenekler]")).toHaveCount(0);
  await expect(page.getByText("Ödemeyi bankanın uygulamasından yaparsın")).toHaveCount(0);

  a.bugun.odemePlani.set(K1, plan({ status: "paid", statementDate: null, dueDate: null, periodDebt: 0, remainingDebt: 0, minPayment: 0, remainingMinPayment: 0, steps: [], notes: [], interestIfMinPaid: null, explanation: "Bu kartın henüz kesilmiş ekstresi yok." }));
  await page.reload();
  await expect(hal(page).getByRole("heading")).toHaveText("Henüz ekstre yok");
  await expect(hal(page)).toContainText("Bu kartın henüz kesilmiş ekstresi yok.");
  await expect(page.locator("[data-kalan-borc]")).toHaveCount(0);
});

test("sıradaki ekstreye girecek taksitler takvimin 0. döneminden; yoksa yazar; hatası yalnız o bölümde", async ({ page }) => {
  const donem = (cardId: string, period: number, lines: unknown[]) => ({
    cardId, cardName: "Bonus Kart", bankName: "Marmara Bank", period, statementDate: gun(21), dueDate: gun(37), total: 2070, source: "bank",
    derivedTotal: 2070, unexplained: null, unexplainedNote: null, lines,
  });
  const satir = (merchant: string, no: number, count: number, amount: number) => ({ purchaseId: crypto.randomUUID(), merchant, no, count, amount, remaining: count - no, remainingAmount: 0, lastDueDate: gun(200) });
  const a = await ekstreAc(page, {}, (b: SahteBugun) => {
    b.taksitTakvimi = {
      from: b.bugun, to: gun(90), total: 2070, unexplainedCount: 0, notes: [],
      months: [{ year: 2027, month: 2, total: 2070, cards: [donem(K1, 0, [satir("Teknosa", 3, 6, 1250), satir("IKEA", 9, 12, 820)]), donem(K1, 1, [satir("Başka", 4, 6, 99)]), donem(kartId(2), 0, [satir("Diğer kart", 1, 3, 50)])] }],
    };
  });
  const t = page.locator("[data-taksitler]");
  await expect(t.getByRole("heading")).toContainText("Sıradaki ekstreye girecek taksitler (kesim");
  await expect(t.getByRole("listitem")).toHaveText([tl("Teknosa, 3/61.250,00 ₺"), tl("IKEA, 9/12820,00 ₺")]);
  await expect(t).toContainText(tl("Toplam 2.070,00 ₺"));

  a.bugun.taksitTakvimi = { from: a.bugun.bugun, to: gun(90), total: 0, unexplainedCount: 0, notes: [], months: [] };
  await page.reload();
  await expect(t).toContainText("Sıradaki ekstreye girecek taksit yok.");

  a.zorla.set("/installments/schedule", { durum: 500 });
  await page.reload();
  await expect(page.getByText("Taksitler alınamadı.")).toBeVisible();
  await expect(hal(page).getByRole("heading")).toHaveText("Tamamını ödeyebilirsin");
});

test("başkasının ya da olmayan kart: 404 ekranı bozulmaz; bozuk kimlik sayfa bulunamadı", async ({ page }) => {
  await kartlarAc(page, { adres: `/kartlar/${kartId(77)}` });
  await expect(page.getByText("Bu kart bulunamadı", { exact: true })).toBeVisible();
  await expect(page.getByRole("link", { name: "Kartlara dön" })).toHaveAttribute("href", "/kartlar");
  const r = await page.goto("/kartlar/not-a-guid");
  expect(r?.status()).toBe(404);
});

test("uyarı hedefi: kart son ödemesi uyarısı ödeme planına gider; cardId yoksa Uyarılar", async ({ page }) => {
  await kartlarAc(page, {
    adres: "/",
    veri: (b) => {
      b.uyarilar = [uyari({ type: "card_due_insufficient", severity: "critical", title: "Bonus kartın son ödemesi 2 gün sonra", payload: { cardId: K1, dueDate: gun(2), remainingDebt: 8240 } })];
    },
  });
  await expect(page.getByRole("link", { name: "Çözümü gör" }).first()).toHaveAttribute("href", `/kartlar/${K1}`);
});
