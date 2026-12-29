import { randomUUID } from "node:crypto";
import type { Page } from "@playwright/test";
import { type SahteArkaUc, type SahteBugun, type SahteRiza, gunSonra } from "../destek/sahte-arka-uc";
import { apiIleGiris, arkaUc } from "./destek";

/**
 * Bugün testleri için hazırlık: sahte backend sıfırlanır, (istenirse) onaylı bir bağlantı eklenir, veri ayarlanır,
 * giriş yapılır. Kendiliğinden eşitleme varsayılan "atlandı" (5 dk sınırı): eşitleme testleri kendisi açar.
 */
export async function hazirla(
  page: Page,
  o: { rizalar?: Partial<SahteRiza>[]; veri?: (b: SahteBugun, a: SahteArkaUc) => void; esitlemeAtla?: boolean } = {},
) {
  const a = await arkaUc();
  a.sifirla();
  for (const r of o.rizalar ?? [{}]) a.banka.rizaEkle(r);
  a.bugun.esitleme.atla = o.esitlemeAtla ?? true;
  o.veri?.(a.bugun, a);
  await apiIleGiris(page.request);
  return a;
}

/** n tane yükümlülük, bugünden itibaren (gunler verilirse o günlerde). */
export function yukumlulukler(b: SahteBugun, n: number, gunler?: number[]) {
  b.yukumlulukler = Array.from({ length: n }, (_, i) => ({
    date: gunSonra(b.bugun, gunler?.[i] ?? i % 10),
    kind: "expense",
    type: "bill",
    label: `Fatura ${i + 1}`,
    known: 100 + i,
    estimated: 0,
    accountId: "a1",
    accountName: "Vadesiz",
    cardId: null,
    recurringItemId: `r${i}`,
    coverage: "covered",
    balance: 1000,
    shortAmount: 0,
    kmhInterest: null,
    note: null,
  }));
}

/** Okunur sabit uyarı kimliği (BFF {id} için GUID). */
export const uid = (n: number) => `00000000-0000-4000-8000-${String(n).padStart(12, "0")}`;

export function uyari(o: Record<string, unknown> = {}): Record<string, unknown> {
  return {
    id: randomUUID(),
    type: "negative_forecast",
    subtype: "total",
    severity: "warning",
    title: "Anadolu Bank hesabın 1 Ocak'ta eksiye düşecek",
    payload: { text: "Kira 14.500 TL, bakiye 11.900 TL.", lowest: -2600, lowestDate: "2027-01-01", firstNegative: "2027-01-01", transfers: [] },
    createdAt: new Date(Date.now() - 3600_000).toISOString(),
    updatedAt: null,
    escalatedAt: null,
    resolvedAt: null,
    readAt: null,
    ...o,
  };
}

/** Sayfa ve bölümler yüklendi (iskelet kalmadı). */
export async function yuklendi(page: Page) {
  await page.locator("[data-hal], [data-bolum-hata]").first().waitFor();
  await page.locator("[data-iskelet]").first().waitFor({ state: "detached" }).catch(() => {});
  await page.waitForFunction(() => document.querySelectorAll("[data-iskelet]").length === 0);
  await page.evaluate(() => document.fonts.ready);
}
