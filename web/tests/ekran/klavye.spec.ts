import { expect, type Locator, type Page, test } from "@playwright/test";
import { listeAc, satir, satirId } from "./hareketler.destek";
import { hesapAc } from "./hesap.destek";
import { takvimAc } from "./takvim.destek";

/**
 * W9 klavye turu: pencereyi açan öğeye Tab ile ulaşılır, Enter açar; odak pencerenin içinde (Tab dışarı çıkmaz),
 * Esc kapatır, kapanınca odak açan öğeye döner. Hareket ayrıntısı, banka ayrıntısı ve düzenli kalem (üçü de adrese bağlı).
 */
async function tablaUlas(page: Page, hedef: Locator, en = 80) {
  await page.locator("body").focus();
  for (let i = 0; i < en; i++) {
    await page.keyboard.press("Tab");
    if (await hedef.evaluate((e) => e === document.activeElement)) return;
  }
  throw new Error("Tab ile ulaşılamadı");
}

async function pencereDongusu(page: Page, acan: Locator) {
  await tablaUlas(page, acan);
  // Odak çerçevesi öğede ya da satırında (ör. tablo satırı :has(:focus-visible)).
  const odakGorunur = await acan.evaluate((e) => {
    for (let x: Element | null = e, i = 0; x && i < 6; x = x.parentElement, i++) {
      const s = getComputedStyle(x);
      if ((s.outlineStyle !== "none" && s.outlineWidth !== "0px") || s.boxShadow !== "none") return true;
    }
    return false;
  });
  expect(odakGorunur, "odak görünür").toBe(true);
  await page.keyboard.press("Enter");
  const pencere = page.getByRole("dialog");
  await expect(pencere).toBeVisible();
  // Yerel modal <dialog>: arkadaki sayfa inert; son öğeden sonra odak tarayıcının kendi alanına (body) çıkar, sonra
  // pencerenin ilk öğesine döner. Arkadaki bir öğeye hiç düşmemeli.
  let icerideSayisi = 0;
  for (let i = 0; i < 25; i++) {
    await page.keyboard.press("Tab");
    const yer = await pencere.evaluate((d) => (d.contains(document.activeElement) ? "icinde" : document.activeElement === document.body || !document.activeElement ? "tarayici" : "arkada"));
    expect(yer, `Tab ${i + 1}`).not.toBe("arkada");
    if (yer === "icinde") icerideSayisi++;
  }
  expect(icerideSayisi).toBeGreaterThan(12);
  await page.keyboard.press("Escape");
  await expect(pencere).toBeHidden();
  await expect.poll(() => acan.evaluate((e) => e === document.activeElement), { message: "odak açan öğeye döndü" }).toBe(true);
}

test("klavye: pencereler Tab ile açılır, odak içeride kalır, Esc kapatır, odak açan öğeye döner", async ({ page }) => {
  await listeAc(page, [satir({ id: satirId(1), title: "Migros" }), satir({ id: satirId(2), title: "Zara" })]);
  await pencereDongusu(page, page.getByRole("link", { name: "Zara", exact: true }));

  await hesapAc(page);
  await pencereDongusu(page, page.locator("[data-bankalar] [data-banka='9003']").getByRole("button", { name: /ayrıntısı/ }));

  await takvimAc(page);
  await pencereDongusu(page, page.locator("[data-duzenli-bolumu]").getByRole("button").first());
});
