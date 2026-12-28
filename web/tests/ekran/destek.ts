import type { APIRequestContext, BrowserContext, Page } from "@playwright/test";
import { OTP, PIN, type SahteArkaUc, TELEFON, sahteArkaUcBaslat } from "../destek/sahte-arka-uc";

/** Sahte backend: çalışan (worker) başına bir kez, ekran sunucusunun beklediği portta. */
const SAHTE_ARKA_PORT = 18181;
let arka: Promise<SahteArkaUc> | null = null;
export function arkaUc(): Promise<SahteArkaUc> {
  arka ??= sahteArkaUcBaslat(SAHTE_ARKA_PORT);
  return arka;
}

export const KOKEN = "http://localhost:3100";

/** Hızlı giriş: BFF uçlarıyla (çerezler sayfanın bağlamına yazılır). Ekranın kendisi akis.spec.ts'te. */
export async function apiIleGiris(istek: APIRequestContext, telefon = TELEFON, pin = PIN) {
  const a = await arkaUc();
  a.ayar.otpBeklemeMs = 0;
  a.ayar.otpSaatlik = 1000;
  for (const [islem, govde] of [
    ["otp", { phone: telefon }],
    ["otp/verify", { code: OTP }],
    ["login", { pin }],
  ] as const) {
    const r = await istek.post(`/api/auth/${islem}`, { data: govde, headers: { origin: KOKEN } });
    if (r.status() !== 200) throw new Error(`${islem}: ${r.status()} ${await r.text()}`);
  }
}

/** Kilitli duruma getir: imzalı etkinlik çerezini boz (5 dk beklemek yerine). */
export async function kilitliYap(context: BrowserContext) {
  await context.addCookies([{ name: "fc_etkin", value: "0.bozuk", url: KOKEN, httpOnly: true, sameSite: "Lax" }]);
}

/** Ekran tuş takımıyla PIN (klavyeyle de yazılabilir; burada tıklama). */
export async function tuslaGir(page: Page, pin: string) {
  await tuslarHazir(page);
  for (const r of pin) await page.getByRole("group", { name: "PIN tuş takımı" }).getByRole("button", { name: r, exact: true }).click();
}

/** Tuş takımının klavye dinleyicisi kuruldu. */
export async function tuslarHazir(page: Page) {
  await page.locator('[aria-label="PIN tuş takımı"][data-hazir]').waitFor();
}

/**
 * Ekran görüntüsü ayarı. `caret: "initial"`: Playwright'ın varsayılanı ("hide") her input'a satır içi `caret-color`
 * yazıp boşaltıyor; sayfa henüz hidrate olmadıysa React sunucu HTML'inde olmayan `style` özniteliğini görüp hidrasyon
 * uyarısı veriyor (geliştirme rozetindeki "1 Issue"). Uygulamada uyumsuzluk yok; imleç görüntüde görünebilir.
 */
export const GORUNTU = { caret: "initial" } as const;

/** Sayfanın konsolundaki hidrasyon uyarıları (testin sonunda boş olmalı). */
export function hidrasyonIzle(page: Page) {
  const uyarilar: string[] = [];
  page.on("console", (m) => {
    if (m.type() === "error" && /hydrat/i.test(m.text())) uyarilar.push(`${page.url()}: ${m.text().slice(0, 300)}`);
  });
  return uyarilar;
}

export async function yaziTipiHazir(page: Page) {
  await page.evaluate(() => document.fonts.ready);
}
