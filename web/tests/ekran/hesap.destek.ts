import type { Page } from "@playwright/test";
import { type SahteArkaUc, type SahteRiza, TELEFON } from "../destek/sahte-arka-uc";
import { hazirla } from "./bugun.destek";

/** Hesap testleri (W8): üç banka (biri 5 gün kala), iki kapanmış bağlantı, iki kategori kuralı; sayılar test verisi. */
export const K1 = "e1000000-0000-4000-8000-000000000001";
export const K2 = "e1000000-0000-4000-8000-000000000002";
export const gunSonra = (n: number) => new Date(Date.now() + n * 86_400_000).toISOString();
export const bankalar = (p: Page) => p.locator("[data-bankalar]");

const RIZALAR: Partial<SahteRiza>[] = [
  { hhsKod: "9001", erisimIzniSonTrh: gunSonra(150), createdAt: gunSonra(-30) },
  { hhsKod: "9001", rizaDrm: "I", rizaIptDtyKod: "01", createdAt: gunSonra(-200) },
  { hhsKod: "9003", erisimIzniSonTrh: gunSonra(5), createdAt: gunSonra(-175) },
  { hhsKod: "9002", rizaDrm: "I", rizaIptDtyKod: "03", createdAt: gunSonra(-60) },
];

export async function hesapAc(page: Page, o: { adres?: string; veri?: (a: SahteArkaUc) => void; bekle?: boolean } = {}) {
  const a = await hazirla(page, {
    rizalar: RIZALAR,
    veri: (b, a) => {
      a.kullanicilar.get(TELEFON)!.tckn = "10000000146";
      a.banka.veri.accounts = [
        { id: crypto.randomUUID(), hhsKod: "9003", bankName: "Marmara Bank", name: "Esnek Hesap", hspNoMasked: "TR12 **** 0044" },
        { id: crypto.randomUUID(), hhsKod: "9001", bankName: "Anadolu Bank", name: "Vadesiz TL", hspNoMasked: "TR25 **** 0556" },
      ];
      a.banka.veri.cards = [{ id: crypto.randomUUID(), hhsKod: "9003", bankName: "Marmara Bank", kartTipi: "K", name: "Marmara Kart", sonNo: "3307" }];
      b.kurallar = [
        { id: K1, keyType: "merchantName", label: "KÖŞEBAŞI KAHVE", direction: "B", rows: 23, category: { id: 5, slug: "yeme-icme", name: "Yeme-içme" }, reset: 23 },
        { id: K2, keyType: "iban", label: "Ayşe Y.", direction: "B", rows: 6, category: { id: 30, slug: "kira", name: "Kira" }, reset: 6 },
      ];
      o.veri?.(a);
    },
  });
  await page.goto(o.adres ?? "/hesap");
  if (o.bekle !== false) await bankalar(page).locator("[data-banka]").first().waitFor();
  return a;
}
