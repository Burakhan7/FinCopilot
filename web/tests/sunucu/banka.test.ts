import { afterAll, beforeAll, beforeEach, describe, expect, it } from "vitest";
import { Kavanoz } from "../destek/kavanoz";
import { type SahteArkaUc, sahteArkaUcBaslat } from "../destek/sahte-arka-uc";
import { type Sunucu, sunucuBaslat } from "../destek/sunucu";

/**
 * Bankadan dönüş gerçek `next start` üzerinde: proxy parametreleri kilit/oturum denetiminden önce şifreli çereze alır,
 * parametresiz adrese 303 ile yönlendirir (Referrer-Policy no-referrer, no-store); sonra kapı /kilit ya da /giris'e
 * gönderir. Kodlar adreste, sayfa HTML'inde ve sunucu çıktısında yok.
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
beforeEach(() => {
  arka.sifirla();
});

const yer = (r: Response) => {
  const l = r.headers.get("location");
  if (!l) return null;
  const u = new URL(l, s.taban);
  return u.origin === new URL(s.taban).origin ? u.pathname + u.search : u.href;
};

/** Giriş + kimlik no + Y bağlantısı; bankada karar → bankanın dönüş adresinin sorgusu. */
async function bankadanDon(k: Kavanoz, karar = "onay") {
  await s.girisYap(k);
  expect((await s.istek(k, "/api/me/tckn", { yontem: "PUT", govde: { tckn: "10000000146" } })).status).toBe(204);
  expect((await s.istek(k, "/api/banka/baslat", { yontem: "POST", govde: { hhsKod: "9002", yontem: "Y" } })).status).toBe(200);
  const git = await s.istek(k, "/api/banka/git");
  const banka = new URL(git.headers.get("location")!);
  const r = await fetch(`${banka.origin}${banka.pathname}`, {
    method: "POST",
    headers: { "content-type": "application/x-www-form-urlencoded" },
    body: new URLSearchParams({ drmKod: banka.searchParams.get("drmKod")!, karar }).toString(),
    redirect: "manual",
  });
  const d = new URL(r.headers.get("location")!);
  return { sorgu: d.search, kodlar: [...d.searchParams.values()] };
}

describe("bankadan dönüş (proxy, next start)", () => {
  it("parametreler çereze, adres parametresiz; sayfa HTML'inde, sunucu çıktısında kod yok; callback bir kez", async () => {
    const k = new Kavanoz();
    const { sorgu, kodlar } = await bankadanDon(k);
    const r = await s.istek(k, `/gkd-donus${sorgu}`);
    expect(r.status).toBe(303);
    expect(yer(r)).toBe("/gkd-donus");
    expect(r.headers.get("referrer-policy")).toBe("no-referrer");
    expect(r.headers.get("cache-control")).toMatch(/no-store/);
    expect(k.cerezler.has("fc_gkd")).toBe(true);
    for (const kod of kodlar) expect(k.cerezler.get("fc_gkd")).not.toContain(kod);

    const sayfa = await s.istek(k, "/gkd-donus");
    expect(sayfa.status).toBe(200);
    expect(sayfa.headers.get("referrer-policy")).toBe("no-referrer");
    const html = await sayfa.text();
    for (const kod of kodlar) expect(html).not.toContain(kod);

    const d = await s.istek(k, "/api/banka/donus", { yontem: "POST", govde: {} });
    expect(((await d.json()) as { rizaDrm: string }).rizaDrm).toBe("K");
    expect(arka.istekler.filter((i) => i.yol.endsWith("/callback")).length).toBe(1);
    for (const kod of kodlar) expect(s.cikti()).not.toContain(kod);
  });

  it("base64 kod, kodlanmamış + ve tanımadığımız alanlar: üretim derlemesinde de kod bozulmadan callback'e", async () => {
    arka.banka.hamBase64Donus = true;
    const k = new Kavanoz();
    const { sorgu } = await bankadanDon(k);
    expect(sorgu).toMatch(/^\?islemTarihi=.*[?&]drmKod=Dr\+%2F/);
    const r = await s.istek(k, `/gkd-donus${sorgu}`);
    expect([r.status, yer(r), k.cerezler.has("fc_gkd")]).toEqual([303, "/gkd-donus", true]);
    const d = await s.istek(k, "/api/banka/donus", { yontem: "POST", govde: {} });
    expect(((await d.json()) as { rizaDrm: string }).rizaDrm).toBe("K");
  });

  it("dönüşte kilitli: çerez yazılır, sonra kilit ekranına (dönüş yalnız yol); PIN'den sonra sürer", async () => {
    const k = new Kavanoz();
    const { sorgu } = await bankadanDon(k);
    k.cerezler.set("fc_etkin", "0.bozuk");
    const r = await s.istek(k, `/gkd-donus${sorgu}`);
    expect([r.status, yer(r)]).toEqual([303, "/gkd-donus"]);
    expect(k.cerezler.has("fc_gkd")).toBe(true);
    const kapi = await s.istek(k, "/gkd-donus");
    expect([kapi.status, yer(kapi)]).toEqual([307, "/kilit?donus=%2Fgkd-donus"]);
    const kilit = await (await s.istek(k, "/kilit?donus=%2Fgkd-donus")).text();
    expect(kilit).toContain("Banka onayını tamamlamak için PIN");
  });

  it("dönüşte oturum yok: çerez yazılır, giriş ekranına; girişte dönüş açıklaması", async () => {
    const k = new Kavanoz();
    const { sorgu } = await bankadanDon(k);
    for (const c of ["fc_at", "fc_rt", "fc_etkin"]) k.cerezler.delete(c);
    const r = await s.istek(k, `/gkd-donus${sorgu}`);
    expect(k.cerezler.has("fc_gkd")).toBe(true);
    const kapi = await s.istek(k, yer(r)!);
    expect([kapi.status, yer(kapi)]).toEqual([307, "/giris?donus=%2Fgkd-donus"]);
    expect(await (await s.istek(k, "/giris?donus=%2Fgkd-donus")).text()).toContain("Banka onayını tamamlamak için giriş yap");
  });

  it("bekleyen bağlantı yoksa ya da bekleyen dönüş varken: çerez yazılmaz/ezilmez, yine parametresiz adrese", async () => {
    const yalin = new Kavanoz();
    const r = await s.istek(yalin, "/gkd-donus?rizaNo=a&drmKod=b&yetKod=c");
    expect([r.status, yer(r)]).toEqual([303, "/gkd-donus"]);
    expect(yalin.cerezler.has("fc_gkd")).toBe(false);

    const k = new Kavanoz();
    const { sorgu } = await bankadanDon(k);
    await s.istek(k, `/gkd-donus${sorgu}`);
    const gecerli = k.cerezler.get("fc_gkd");
    const sahte = await s.istek(k, "/gkd-donus?rizaNo=sahte&drmKod=sahte&yetKod=sahte");
    expect(yer(sahte)).toBe("/gkd-donus");
    expect(k.cerezler.get("fc_gkd")).toBe(gecerli);
    // Geçerli dönüş hâlâ tamamlanır.
    const d = await s.istek(k, "/api/banka/donus", { yontem: "POST", govde: {} });
    expect(((await d.json()) as { rizaDrm: string }).rizaDrm).toBe("K");
  });
});
