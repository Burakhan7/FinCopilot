import AxeBuilder from "@axe-core/playwright";
import { expect, type Page, test } from "@playwright/test";
import { hazirla, uyari, yuklendi } from "./bugun.destek";
import { KOKEN } from "./destek";
import { listeAc, satir, satirId } from "./hareketler.destek";
import { hesapAc } from "./hesap.destek";
import { K1, kartlarAc } from "./kartlar.destek";
import { planAc } from "./plan.destek";
import { K, takvimAc } from "./takvim.destek";

/**
 * W9 erişilebilirlik turu: ana ekranlar açık ve koyu temada, 1440 ve 390 px. axe (WCAG 2.1 A/AA) ciddi ve kritik bulgu
 * sıfır (metin kontrastı 4,5:1 dahil); sayfa başına tek h1. Pencereler açıkken de taranır.
 */
type Ekran = { ad: string; ac: (page: Page) => Promise<void> };

const EKRANLAR: Ekran[] = [
  { ad: "karşılama", ac: async (p) => void (await p.goto("/giris"), await p.getByRole("heading", { level: 1 }).waitFor()) },
  { ad: "telefon", ac: async (p) => void (await p.goto("/giris/telefon"), await p.getByRole("heading", { level: 1 }).waitFor()) },
  {
    ad: "banka seç",
    ac: async (p) => {
      await hazirla(p, { rizalar: [] });
      await p.goto("/banka");
      await p.getByRole("heading", { level: 1 }).waitFor();
    },
  },
  {
    ad: "bugün",
    ac: async (p) => {
      await hazirla(p, { veri: (b) => void (b.uyarilar = [uyari(), uyari({ severity: "info", type: "salary_missing", title: "Maaş gecikti" })]) });
      await p.goto("/");
      await yuklendi(p);
    },
  },
  {
    ad: "uyarılar",
    ac: async (p) => {
      await hazirla(p, { veri: (b) => void (b.uyarilar = [uyari(), uyari({ severity: "info", type: "salary_missing", title: "Maaş gecikti" })]) });
      await p.goto("/uyarilar");
      await p.locator("[data-uyari]").first().waitFor();
    },
  },
  { ad: "hareketler", ac: async (p) => void (await listeAc(p, [satir({ id: satirId(1) }), satir({ id: satirId(2), direction: "A", amount: 42_000, title: "Maaş" })])) },
  {
    ad: "hareket ayrıntısı",
    ac: async (p) => {
      await listeAc(p, [satir({ id: satirId(1) })], { adres: `/hareketler/card/${satirId(1)}` });
      await p.getByRole("dialog").waitFor();
    },
  },
  { ad: "dağılım", ac: async (p) => void (await listeAc(p, [satir()], { adres: "/hareketler/dagilim" })) },
  { ad: "kartlar", ac: async (p) => void (await kartlarAc(p), await p.locator("[data-kart]").first().waitFor()) },
  { ad: "kart ayrıntısı", ac: async (p) => void (await kartlarAc(p, { adres: `/kartlar/${K1}` }), await p.locator("[data-hal]").first().waitFor()) },
  { ad: "plan", ac: async (p) => void (await planAc(p)) },
  { ad: "kmh", ac: async (p) => void (await planAc(p, { adres: "/plan/kmh", bekle: false }), await p.locator("[data-kmh-hal]").waitFor()) },
  { ad: "takvim", ac: async (p) => void (await takvimAc(p)) },
  { ad: "düzenli kalem", ac: async (p) => void (await takvimAc(p, { adres: `/takvim?kalem=${K.kira}` }), await p.getByRole("dialog").waitFor()) },
  { ad: "hesap", ac: async (p) => void (await hesapAc(p)) },
  { ad: "banka ayrıntısı", ac: async (p) => void (await hesapAc(p, { adres: "/hesap?banka=9003" }), await p.getByRole("dialog").waitFor()) },
];

for (const tema of ["acik", "koyu"] as const) {
  test(`erişilebilirlik: ana ekranlar ${tema} tema, 1440 ve 390 px (axe ciddi/kritik 0, tek h1)`, async ({ page, context }) => {
    test.setTimeout(240_000);
    await context.addCookies([{ name: "fc_tema", value: tema, url: KOKEN }]);
    const bulgular: string[] = [];
    for (const e of EKRANLAR) {
      for (const gen of [1440, 390]) {
        await page.setViewportSize({ width: gen, height: gen === 390 ? 844 : 900 });
        await e.ac(page);
        await page.evaluate(() => document.fonts.ready);
        const h1 = await page.locator("h1:visible").count();
        if (h1 !== 1) bulgular.push(`${e.ad} ${gen}: ${h1} h1`);
        const r = await new AxeBuilder({ page }).withTags(["wcag2a", "wcag2aa", "wcag21a", "wcag21aa"]).analyze();
        for (const v of r.violations.filter((x) => x.impact === "serious" || x.impact === "critical"))
          bulgular.push(`${e.ad} ${gen}: ${v.id} (${v.impact}) ${v.nodes.slice(0, 3).map((n) => `${n.target.join(" ")} ${n.failureSummary?.split("\n").slice(1, 2).join("")}`).join(" | ")}`);
      }
    }
    expect(bulgular, bulgular.join("\n")).toEqual([]);
  });
}
