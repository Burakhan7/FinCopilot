import { randomUUID } from "node:crypto";
import type { Page } from "@playwright/test";
import type { SahteArkaUc, SahteBugun } from "../destek/sahte-arka-uc";
import { hazirla } from "./bugun.destek";

/** Hareketler testleri (W4): hesap, kart, satır üreticisi ve sayfa açma. */
export const HESAP = "a1a1a1a1-0000-4000-8000-000000000001";
export const KART = "c1c1c1c1-0000-4000-8000-000000000001";
export const satirId = (n: number) => `5a7e0000-0000-4000-8000-${String(n).padStart(12, "0")}`;

export const KAT = {
  market: { id: 1, slug: "market", name: "Market", icon: null, parentId: null },
  giyim: { id: 5, slug: "giyim", name: "Giyim", icon: null, parentId: null },
  elektronik: { id: 6, slug: "elektronik", name: "Elektronik", icon: null, parentId: null },
  elektrik: { id: 22, slug: "elektrik", name: "Elektrik", icon: null, parentId: 12 },
  maas: { id: 26, slug: "maas", name: "Maaş", icon: null, parentId: null },
  transferGiden: { id: 20, slug: "transfer-giden", name: "Giden Transfer", icon: null, parentId: null },
};

/** n gün önce (İstanbul öğle saati: gün sınırına takılmaz). */
export function gunOnce(n: number, saat = "09:00:00"): string {
  const d = new Date(Date.now() - n * 86_400_000);
  const gun = new Intl.DateTimeFormat("en-CA", { timeZone: "Europe/Istanbul" }).format(d);
  return new Date(`${gun}T${saat}+03:00`).toISOString();
}

export function satir(o: Record<string, unknown> = {}): Record<string, unknown> {
  return {
    kind: "card", id: randomUUID(), accountId: null, cardId: KART, bankCode: "9003", occurredAt: gunOnce(0), amount: 100,
    currency: "TRY", direction: "B", description: "MIGROS KADIKOY", merchantName: "Migros", title: "Migros", category: KAT.market,
    categorySource: "fusion", categoryConfidence: 0.92, categoryReason: "liste: MIGROS + MCC 5411", categoryEvidence: ["merchant_list", "mcc"],
    lowConfidence: false, mcc: "5411", isTransfer: false, spendingAmount: 100, spendingAt: gunOnce(0), isProvisional: false,
    installment: null, isRefund: false, refundOf: null, recurringItemId: null, ...o,
  };
}

export function hesaplarKartlar(a: SahteArkaUc) {
  a.banka.veri.accounts = [
    { id: HESAP, hhsKod: "9002", bankName: "Ege Bank", hspNoMasked: "TR** **** 1234", name: "Vadesiz", paraBirimi: "TRY", hspTip: null, balance: null },
  ];
  a.banka.veri.cards = [{ id: KART, hhsKod: "9003", bankName: "Marmara Bank", sonNo: "4821", kartTipi: "K", name: "Bonus", lastStatement: null }];
}

/** Hazırla + hesap/kart + satırlar; liste açılır ve ilk sayfa yüklenir. */
export async function listeAc(
  page: Page,
  satirlar: Record<string, unknown>[],
  o: { adres?: string; veri?: (b: SahteBugun, a: SahteArkaUc) => void } = {},
) {
  const a = await hazirla(page, {
    veri: (b, a) => {
      hesaplarKartlar(a);
      b.hareketler = satirlar;
      o.veri?.(b, a);
    },
  });
  await page.goto(o.adres ?? "/hareketler");
  await page.getByRole("heading", { name: "Hareketler", level: 1 }).waitFor();
  return a;
}

export const tablo = (page: Page) => page.getByRole("table", { name: "Hareketler" });
export const satirBul = (page: Page, ad: string) => tablo(page).getByRole("row").filter({ has: page.getByRole("link", { name: ad, exact: true }) });

/** Son /transactions isteğinin sorgusu. */
export function sonListeSorgusu(a: SahteArkaUc): URLSearchParams {
  const i = a.istekler.filter((x) => x.yol.split("?")[0] === "/transactions").at(-1);
  return new URL(i?.yol ?? "/", "http://x").searchParams;
}
