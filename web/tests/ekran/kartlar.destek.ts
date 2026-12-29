import type { Page } from "@playwright/test";
import { type SahteArkaUc, type SahteBugun, gunSonra, istGunu } from "../destek/sahte-arka-uc";
import { hazirla } from "./bugun.destek";

/** Kartlar testleri (W5): DTO üreticileri (backend biçiminde) ve sayfa açma. */
export const kartId = (n: number) => `ca7d0000-0000-4000-8000-${String(n).padStart(12, "0")}`;
export const K1 = kartId(1);
export const K2 = kartId(2);
const bugun = () => istGunu();
export const gun = (n: number) => gunSonra(bugun(), n);

export function dongu(o: Record<string, unknown> = {}): Record<string, unknown> {
  return {
    cardId: K1, bankName: "Marmara Bank", cardName: "Bonus Kart", sonNo: "4821", isVirtual: false, hasStatement: true,
    statementDate: gun(-9), dueDate: gun(6), periodDebt: 8240, minPayment: 1648, minPaymentSource: "statement",
    creditLimit: 40000, usedLimit: 12400, availableLimit: 27600, limitSource: "bank", nextStatementDate: gun(21),
    nextDueDate: gun(37), upcomingDueDate: gun(6), daysUntilDue: 6, overdue: false,
    interestIfMinPaid: { carriedAmount: 6592, monthlyRate: 0.0325, days: 30, interest: 214.24, taxes: 64.27, total: 278.51, explanation: "Sadece asgari ödenirse kalan 6.592,00 TL'ye aylık %3,25 akdi faiz." },
    parametersApproximate: false, nextDatesSource: "bank", remainingDebt: 8240, remainingDebtSource: "bank", remainingMinPayment: 1648,
    remainingMinPaymentSource: "bank", openPeriodKnown: 4160, explanation: "Sonraki kesim ve son ödeme tarihi bankadan.", ...o,
  };
}

export function plan(o: Record<string, unknown> = {}): Record<string, unknown> {
  return {
    cardId: K1, bankName: "Marmara Bank", cardName: "Bonus Kart", sonNo: "4821", statementDate: gun(-9), dueDate: gun(6), periodDebt: 8240,
    remainingDebt: 8240, minPayment: 1648, remainingMinPayment: 1648, overdue: false, status: "full", severity: "info", payAmount: 8240,
    shortfall: 0, remainingAfter: 0, payFrom: bugun(),
    steps: [{ accountId: "a1", accountName: "Vadesiz", bankName: "Marmara Bank", amount: 8240, transfer: false, text: "Marmara Bank Vadesiz hesabından 8.240,00 TL öde." }],
    interestIfMinPaid: dongu().interestIfMinPaid, interest: null, lateInterest: null, safetyBuffer: 1000,
    notes: ["Değişken harcamalar (market, yemek vb.) henüz düşülmedi; tahmin hazır olunca eklenecek.", "KMH ve nakit avans önerilmez: KMH faizi aylık %4,25 (vergiler hariç), kart akdi faizi %3,25–4,25."],
    explanation: "8.240,00 TL borç 1 hesaptan son ödeme günü kadar ödenebilir; güvenli tampon (1.000,00 TL) korunur.",
    nextStatementDate: gun(21), openPeriodKnown: 4160, ...o,
  };
}

export function secim(o: Record<string, unknown> = {}): Record<string, unknown> {
  return {
    cardId: K1, bankName: "Marmara Bank", cardName: "Bonus Kart", sonNo: "4821", statementDate: gun(21), dueDate: gun(37), interestFreeDays: 37,
    availableLimit: 27600, limitSource: "bank", limitAfter: 21600, utilizationAfter: 0.46, highUtilization: false,
    reason: "37 gün faizsiz, harcamadan sonra kalan limit 21.600,00 TL (bankadan).", notes: [], ...o,
  };
}

export function oneriYaniti(g: { amount: number; date: string | null; installments: number | null }, o: Record<string, unknown> = {}) {
  return {
    amount: g.amount, date: g.date ?? bugun(), installments: g.installments, recommended: secim(), alternatives: [], excluded: [],
    explanation: "Bonus Kart (Marmara Bank) öneriliyor.", ...o,
  };
}

/** Hazırla + kart verisi; /kartlar açılır. */
export async function kartlarAc(page: Page, o: { adres?: string; veri?: (b: SahteBugun, a: SahteArkaUc) => void; bekle?: boolean } = {}) {
  const a = await hazirla(page, {
    veri: (b, a) => {
      b.kartDongu = [dongu()];
      b.odemePlani.set(K1, plan());
      a.banka.veri.cards = [{ id: K1, hhsKod: "9003", bankName: "Marmara Bank", sonNo: "4821", kartTipi: "K", name: "Bonus Kart", lastStatement: null }];
      b.oneri = (g) => oneriYaniti(g);
      o.veri?.(b, a);
    },
  });
  await page.goto(o.adres ?? "/kartlar");
  await page.getByRole("heading", { level: 1 }).first().waitFor();
  return a;
}

export const yuz = (page: Page, id = K1) => page.locator(`[data-kart="${id}"]`);
export const oneriBolumu = (page: Page) => page.locator("[data-oneri]");
export const tutarKutusu = (page: Page) => oneriBolumu(page).getByLabel("Tutar");
