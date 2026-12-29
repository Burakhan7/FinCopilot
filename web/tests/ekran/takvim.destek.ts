import type { Page } from "@playwright/test";
import { type SahteArkaUc, type SahteBugun, duzenliKalem, gunSonra, istGunu } from "../destek/sahte-arka-uc";
import { hazirla } from "./bugun.destek";

/** Takvim testleri (W7): yükümlülükler, taksit takvimi ve düzenli kalemler backend biçiminde; sayılar test verisi. */
export const KART = "ca000000-0000-4000-8000-000000000001";
export const HESAP = "ac000000-0000-4000-8000-000000000001";
export const K = {
  maas: "d0000000-0000-4000-8000-000000000001",
  kira: "d0000000-0000-4000-8000-000000000002",
  netflix: "d0000000-0000-4000-8000-000000000003",
  spor: "d0000000-0000-4000-8000-000000000004",
  kendi: "d0000000-0000-4000-8000-000000000005",
  eski: "d0000000-0000-4000-8000-000000000006",
};
export const gun = (n: number) => gunSonra(istGunu(), n);

export function kalemler(): Record<string, unknown>[] {
  return [
    duzenliKalem({ id: K.maas, type: "salary", name: "Maaş", direction: "A", expectedAmount: 42_000, forecastAmount: 42_000, nextExpectedDate: gun(10) }),
    duzenliKalem({ id: K.kira, type: "rent", name: "Kira", expectedAmount: 14_500, forecastAmount: 14_500, nextExpectedDate: gun(3), status: "confirmed" }),
    duzenliKalem({ id: K.netflix, name: "Netflix", expectedAmount: 229.99, forecastAmount: 229.99, previousAmount: 199.99, priceIncrease: true, nextExpectedDate: gun(12) }),
    duzenliKalem({
      id: K.spor, name: "Spor salonu", expectedAmount: 900, forecastAmount: 900, status: "manual", autoDetected: false, nextExpectedDate: gun(20),
      amountUserSet: true, nameUserSet: true, typeUserSet: true,
    }),
    duzenliKalem({ id: K.kendi, type: "own_transfer", name: "Kendi hesabına aktarım", expectedAmount: 5_000, forecastAmount: 5_000, inForecast: false, nextExpectedDate: gun(15) }),
    duzenliKalem({ id: K.eski, name: "Spotify", expectedAmount: 59.99, forecastAmount: 59.99, status: "rejected", inForecast: false }),
  ];
}

const yuk = (b: SahteBugun, n: number, label: string, known: number, e: Record<string, unknown> = {}) => ({
  date: gunSonra(b.bugun, n), kind: "expense", type: "rent", label, known, estimated: 0, accountId: HESAP, accountName: "Vadesiz",
  cardId: null, recurringItemId: null, coverage: "covered", balance: 10_000, shortAmount: 0, kmhInterest: null, note: null, ...e,
});

function taksitTakvimi(b: SahteBugun) {
  const [y, a] = b.bugun.split("-").map(Number) as [number, number];
  const ay = (i: number) => ({ year: y + Math.floor((a - 1 + i) / 12), month: ((a - 1 + i) % 12) + 1 });
  const satir = (purchaseId: string, merchant: string, no: number, count: number, amount: number) => ({
    purchaseId, merchant, no, count, amount, remaining: count - no, remainingAmount: (count - no) * amount, lastDueDate: gunSonra(b.bugun, 150),
  });
  const donem = (lines: ReturnType<typeof satir>[], total: number, e: Record<string, unknown> = {}) => ({
    cardId: KART, cardName: "Bonus Kart", bankName: "Anadolu Bank", period: 1, statementDate: gunSonra(b.bugun, 2), dueDate: gunSonra(b.bugun, 12),
    total, source: "bank", derivedTotal: total, unexplained: null, unexplainedNote: null, lines, ...e,
  });
  return {
    from: b.bugun, to: gunSonra(b.bugun, 180), total: 5_250, unexplainedCount: 1,
    months: [
      { ...ay(0), total: 2_750, cards: [donem([satir("p1", "Teknosa", 3, 6, 1_250), satir("p2", "Zara", 1, 3, 500)], 2_750, { derivedTotal: 1_750, unexplained: 1_000, unexplainedNote: "İade edilmiş olabilir." })] },
      { ...ay(1), total: 1_750, cards: [donem([satir("p1", "Teknosa", 4, 6, 1_250), satir("p2", "Zara", 2, 3, 500)], 1_750)] },
      { ...ay(2), total: 750, cards: [donem([satir("p2", "Zara", 3, 3, 500)], 750)] },
    ],
    notes: ["Bir taksit tutarı bankanın planından hesaplandı."],
  };
}

/** Takvim'i açar: 30 günde 3 ödeme (kira yetmiyor, kart son ödemesi, fatura), maaş geliri, taksitler, 6 düzenli kalem. */
export async function takvimAc(page: Page, o: { adres?: string; veri?: (b: SahteBugun, a: SahteArkaUc) => void; bekle?: boolean } = {}) {
  const a = await hazirla(page, {
    veri: (b, a) => {
      b.yukumlulukler = [
        yuk(b, 3, "Kira", 14_500, { coverage: "short", shortAmount: 3_250, balance: -3_250 }),
        yuk(b, 7, "Bonus Kart son ödeme", 12_400.5, { kind: "card", type: null, cardId: KART, coverage: "covered" }),
        yuk(b, 7, "Elektrik", 850, { type: "bill" }),
        yuk(b, 45, "Kasko", 6_000, { type: "other" }),
      ];
      b.olaylar = [{ date: gunSonra(b.bugun, 10), accountId: HESAP, amount: 42_000, kind: "income", label: "Maaş", estimated: 0 }];
      b.taksitTakvimi = taksitTakvimi(b);
      a.banka.veri.recurring = kalemler();
      o.veri?.(b, a);
    },
  });
  await page.goto(o.adres ?? "/takvim");
  if (o.bekle !== false) await page.locator("[data-duzenli-bolumu]").waitFor();
  return a;
}
