import { afterAll, beforeAll, beforeEach, describe, expect, it } from "vitest";
import { Kavanoz } from "../destek/kavanoz";
import { type SahteArkaUc, sahteArkaUcBaslat } from "../destek/sahte-arka-uc";
import { type Sunucu, sunucuBaslat } from "../destek/sunucu";

/**
 * Sayfa kapısı gerçek `next start` üzerinde: proxy yönlendirmeleri, no-store başlığı (Next statik sayfada başlığı
 * ezebilir), dış dönüş adresi, yönlendirme döngüsü, proxy'nin dışında kalanlar.
 */
let arka: SahteArkaUc;
let s: Sunucu;

beforeAll(async () => {
  arka = await sahteArkaUcBaslat();
  s = await sunucuBaslat(arka);
});
afterAll(async () => {
  s?.kapat();
  await arka?.kapat();
});
beforeEach(() => arka.sifirla());

const yer = (r: Response) => {
  const l = r.headers.get("location");
  if (!l) return null;
  const u = new URL(l, s.taban);
  return u.origin === new URL(s.taban).origin ? u.pathname + u.search : u.href;
};
const onbelleksiz = (r: Response) => expect(r.headers.get("cache-control") ?? "", r.url).toMatch(/no-store/);

async function kilitle(k: Kavanoz) {
  // İmzalı etkinlik çerezi yok/bozuk: kilitli sayılır (5 dk beklemek yerine).
  k.cerezler.set("fc_etkin", "0.bozuk");
}

describe("sayfa kapısı (proxy, next start)", () => {
  it("oturum yok: uygulama sayfaları girişe, dönüş yalnız yol; giriş sayfaları açılır", async () => {
    const k = new Kavanoz();
    const kok = await s.istek(k, "/");
    expect(kok.status).toBe(307);
    expect(yer(kok)).toBe("/giris");
    onbelleksiz(kok);
    expect(yer(await s.istek(k, "/kartlar"))).toBe("/giris?donus=%2Fkartlar");
    expect(yer(await s.istek(k, "/kilit"))).toBe("/giris");
    for (const y of ["/giris", "/giris/telefon", "/pin-sifirla"]) {
      const r = await s.istek(k, y);
      expect(r.status, y).toBe(200);
      onbelleksiz(r);
    }
    // Akış yokken adım sayfaları telefon adımına.
    expect(yer(await s.istek(k, "/giris/kod"))).toBe("/giris/telefon");
    expect(yer(await s.istek(k, "/pin-sifirla/yeni"))).toBe("/pin-sifirla");
  });

  it("istemci yönlendirmesi (RSC isteği) de kapıdan geçer", async () => {
    const r = await s.istek(new Kavanoz(), "/kartlar", { baslik: { rsc: "1", "next-router-state-tree": "%5B%22%22%5D" } });
    expect(r.status).toBe(307);
    expect(yer(r)).toBe("/giris?donus=%2Fkartlar");
  });

  it("oturum açık: uygulama sayfası no-store ile gelir; giriş ve kilit ekranları gösterilmez", async () => {
    const k = new Kavanoz();
    await s.girisYap(k);
    const r = await s.istek(k, "/kartlar");
    expect(r.status).toBe(200);
    onbelleksiz(r);
    expect(r.headers.get("cache-control")).not.toMatch(/public|s-maxage/);
    expect(yer(await s.istek(k, "/giris"))).toBe("/");
    expect(yer(await s.istek(k, "/giris/pin"))).toBe("/");
    expect(yer(await s.istek(k, "/kilit?donus=%2Fplan"))).toBe("/plan");
    expect((await s.istek(k, "/pin-sifirla")).status).toBe(200);
  });

  it.each([
    ["//kotu.example", "/"],
    ["/\\kotu.example", "/"],
    ["%2F%2Fkotu.example", "/"],
    ["%252F%252Fkotu.example", "/"],
    ["https://kotu.example/", "/"],
    ["/plan", "/plan"],
  ])("dönüş %s → %s (dış site yok)", async (donus, hedef) => {
    const k = new Kavanoz();
    await s.girisYap(k);
    const r = await s.istek(k, `/giris?donus=${encodeURIComponent(donus)}`);
    expect(yer(r)).toBe(hedef);
  });

  it("kilitli: uygulama sayfaları kilide (dönüşle), giriş kilide, PIN sıfırlama açık", async () => {
    const k = new Kavanoz();
    await s.girisYap(k);
    await kilitle(k);
    expect(yer(await s.istek(k, "/kartlar"))).toBe("/kilit?donus=%2Fkartlar");
    expect(yer(await s.istek(k, "/giris"))).toBe("/kilit");
    expect((await s.istek(k, "/kilit")).status).toBe(200);
    expect((await s.istek(k, "/pin-sifirla")).status).toBe(200);
    // Kilit ekranında ad çerezden (yalnız ilk ad).
    expect(await (await s.istek(k, "/kilit")).text()).toContain("Tekrar hoş geldin, Deneme");
  });

  it("döngü yok: backend'de iptal edilmiş refresh token, çerez duruyor → / → 401 → /giris ve orada kalır", async () => {
    const k = new Kavanoz();
    await s.girisYap(k);
    const kayip = k.kopya(); // silme yanıtı tarayıcıya ulaşmamış gibi
    arka.oturumlariKapat("revoked");
    arka.erisimleriBitir();
    expect((await s.istek(k, "/")).status).toBe(200); // proxy yalnız çereze bakar
    const v = await s.istek(k, "/api/me");
    expect(v.status).toBe(401);
    expect(((await v.json()) as { code: string }).code).toBe("session_expired");
    expect(yer(await s.istek(k, "/"))).toBe("/giris");
    expect((await s.istek(k, "/giris")).status).toBe(200);

    // Silinemeyen çerez: proxy ölü zinciri oturum saymaz, siler; giriş ekranı açık kalır.
    const r = await s.istek(kayip, "/");
    expect(yer(r)).toBe("/giris");
    expect(kayip.cerezler.has("fc_rt")).toBe(false);
    for (let i = 0; i < 3; i++) expect((await s.istek(kayip, "/giris")).status).toBe(200);

    // BFF'nin hiç tanımadığı (ör. sunucu yeniden başladı) geçersiz çerez: ilk veri isteği siler, döngü yok.
    const yabanci = new Kavanoz();
    await s.girisYap(yabanci);
    yabanci.cerezler.set("fc_rt", "rt.yabanci");
    yabanci.cerezler.delete("fc_at");
    expect((await s.istek(yabanci, "/")).status).toBe(200);
    expect((await s.istek(yabanci, "/api/me")).status).toBe(401);
    expect(yabanci.cerezler.has("fc_rt")).toBe(false);
    expect((await s.istek(yabanci, "/giris")).status).toBe(200);
  });

  it("döngü yok: çıkış yanıtı kayboldu (zincir BFF'de iptal) → eski çerezle giriş ekranı açılır, temizle çerezleri siler", async () => {
    const k = new Kavanoz();
    await s.girisYap(k);
    const eski = k.kopya();
    await s.istek(k, "/api/auth/logout", { yontem: "POST" });
    expect(yer(await s.istek(eski.kopya(), "/"))).toBe("/giris");
    expect((await s.istek(eski.kopya(), "/giris")).status).toBe(200);
    await s.istek(eski, "/api/auth/temizle", { yontem: "POST" });
    expect(eski.cerezler.has("fc_rt")).toBe(false);
  });

  it("proxy /api, _next ve statik dosyalara dokunmaz", async () => {
    const k = new Kavanoz();
    const html = await (await s.istek(k, "/giris")).text();
    const varlik = html.match(/\/_next\/static\/[^"']+\.(?:js|css)/)?.[0];
    expect(varlik).toBeTruthy();
    const r = await s.istek(k, varlik!);
    expect(r.status).toBe(200);
    expect((await s.istek(k, "/api/health")).status).toBe(200);
    expect((await s.istek(k, "/api/auth/durum")).status).toBe(200);
    expect((await s.istek(k, "/favicon.ico")).status).not.toBe(307);
  });
});
