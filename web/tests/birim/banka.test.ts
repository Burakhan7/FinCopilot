import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";
import { afterAll, beforeAll, beforeEach, describe, expect, it } from "vitest";
import { ayarlar } from "@/bff/ayarlar";
import { bankaIslemi, donusCoz, donusuYakala, rizaCoz, sorguCiftleri } from "@/bff/banka";
import { kimlikIslemi } from "@/bff/kimlik";
import { durumuSifirla } from "@/bff/oturum";
import { sifrele } from "@/bff/sifreli";
import { vekil } from "@/bff/vekil";
import { gunEki, maasGunu } from "@/components/Banka/Esitleme";
import { type ConsentDto, IZIN_GUN, type RecurringItemDto, bankaBaglantilari, bankaDurumu, bankaHataEylemi, iptalMetni } from "@/lib/banka";
import { apiHatasi } from "@/lib/hata";
import { tcknGecerli, tcknHatasi } from "@/lib/kimlikKurallari";
import { KOKEN, Kavanoz, istek } from "../destek/kavanoz";
import { OTP, PIN, type SahteArkaUc, TELEFON, sahteArkaUcBaslat } from "../destek/sahte-arka-uc";

/**
 * W2 banka bağlama: BFF uçları (/api/banka/*), dönüş yakalama kuralları, kimlik numarası ve hata kodları. Sahte
 * backend gerçek backend kurallarıyla (tests/destek/sahte-arka-uc.ts). Proxy ve log: tests/sunucu/banka.test.ts.
 */
const TCKN = "10000000146";
const API = fileURLToPath(new URL("../../../api/", import.meta.url));
let arka: SahteArkaUc;

beforeAll(async () => {
  arka = await sahteArkaUcBaslat();
  process.env.API_BASE_URL = arka.adres;
});
afterAll(() => arka.kapat());
beforeEach(() => {
  arka.sifirla();
  arka.ayar.otpBeklemeMs = 0;
  arka.ayar.otpSaatlik = 1000;
  durumuSifirla();
});

const kimlik = async (k: Kavanoz, islem: string, govde?: unknown) =>
  k.uygula(await kimlikIslemi(istek(`/api/auth/${islem}`, k, { yontem: "POST", govde: govde ?? {} })));
const banka = async (k: Kavanoz, islem: string, govde?: unknown, s: { baslik?: Record<string, string>; koken?: string | null } = {}) =>
  k.uygula(
    await bankaIslemi(
      istek(`/api/banka/${islem}`, k, { yontem: islem === "durum" || islem === "git" ? "GET" : "POST", govde, ...s }),
    ),
  );
const veri = async (k: Kavanoz, yontem: string, yol: string, govde?: unknown) =>
  k.uygula(await vekil(istek(`/api/${yol}`, k, { yontem, govde })));
const json = async (r: Response) => (await r.clone().json()) as Record<string, unknown>;

async function giris(k = new Kavanoz(), telefon = TELEFON) {
  for (const [islem, g] of [
    ["otp", { phone: telefon }],
    ["otp/verify", { code: OTP }],
    ["login", { pin: PIN }],
  ] as const) {
    const r = await kimlik(k, islem, g);
    if (r.status !== 200) throw new Error(`${islem}: ${r.status} ${await r.text()}`);
  }
  return k;
}

async function tcknli(telefon = TELEFON) {
  const k = await giris(new Kavanoz(), telefon);
  expect((await veri(k, "PUT", "me/tckn", { tckn: telefon === TELEFON ? TCKN : "10000000214" })).status).toBe(204);
  return k;
}

/** Bankadan dönüş: proxy'nin yaptığını yapar (sahte bankanın yönlendirdiği adresten çereze). */
function donusYaz(k: Kavanoz, adres: string) {
  const y = donusuYakala(new URL(adres), { get: (ad) => (k.cerezler.has(ad) ? { value: k.cerezler.get(ad)! } : undefined) }, ayarlar());
  if (y.cerez) k.cerezler.set("fc_gkd", y.cerez);
  return y.sonuc;
}

/** Sahte banka sayfasında karar → bankanın dönüş adresi. */
async function bankadaKarar(gkdUrl: string, karar: "onay" | "ret" | "tckn") {
  const u = new URL(gkdUrl);
  const r = await fetch(`${u.origin}${u.pathname}`, {
    method: "POST",
    headers: { "content-type": "application/x-www-form-urlencoded" },
    body: new URLSearchParams({ drmKod: u.searchParams.get("drmKod")!, karar }).toString(),
    redirect: "manual",
  });
  expect(r.status).toBe(303);
  return r.headers.get("location")!;
}

/** Y bağlantısı başlatır; banka sayfasının adresi (BFF yönlendirmesinden). */
async function yBaslat(k: Kavanoz, hhsKod = "9002") {
  const r = await banka(k, "baslat", { hhsKod, yontem: "Y" });
  expect(r.status).toBe(200);
  const git = await banka(k, "git");
  expect(git.status).toBe(303);
  return git.headers.get("location")!;
}

describe("kimlik numarası (backend ile aynı kural)", () => {
  it("Tckn.IsValid örnekleri (ConsentDomainTests dosyasından okunur)", () => {
    const kaynak = readFileSync(`${API}tests/FinCopilot.UnitTests/Consents/ConsentDomainTests.cs`, "utf8");
    const blok = kaynak.slice(kaynak.lastIndexOf("[Theory]", kaynak.indexOf("public void Tckn_checksum")));
    const ornekler = [...blok.matchAll(/\[InlineData\("([^"]*)", (true|false)\)\]/g)];
    expect(ornekler.length).toBeGreaterThanOrEqual(8);
    for (const [, t, g] of ornekler) expect(tcknGecerli(t!), t).toBe(g === "true");
    expect(tcknHatasi("")).toMatch(/yaz/);
    expect(tcknHatasi("1234")).toMatch(/11 haneli/);
    expect(tcknHatasi("10000000147")).toMatch(/geçerli değil/);
    expect(tcknHatasi(TCKN)).toBeNull();
  });

  it("izin süresi backend'in ConsentDurationDays değeriyle aynı (appsettings ezmiyor)", () => {
    const secenek = readFileSync(`${API}src/FinCopilot.Application/Consents/HhsOptions.cs`, "utf8");
    expect(/ConsentDurationDays \{ get; set; \} = (\d+);/.exec(secenek)?.[1]).toBe(String(IZIN_GUN));
    for (const f of ["appsettings.json", "appsettings.Development.json"])
      expect(readFileSync(`${API}src/FinCopilot.Api/${f}`, "utf8")).not.toContain("ConsentDurationDays");
  });
});

describe("dönüş yakalama (proxy kuralları)", () => {
  const a = () => ayarlar();
  const riza = (bitis = Date.now() + 60_000) =>
    sifrele({ consentId: "6f1c2a9e-1111-4222-8333-944455556666", hhsKod: "9002", yontem: "Y", gkdUrl: "http://banka/x", bitis }, 1, a().anahtar.riza);
  const okuyucu = (c: Record<string, string>) => ({ get: (ad: string) => (ad in c ? { value: c[ad]! } : undefined) });
  const url = (q: string) => new URL(`http://localhost:3000/gkd-donus?${q}`);
  const GECERLI = "rizaNo=8f0e7c1a-0000-4000-8000-000000000001&drmKod=abc_DEF-123&yetKod=yk-xyz";

  it("bekleyen bağlantı yoksa yazılmaz; varsa yalnız beklenen adlar, şifreli ve süreli", () => {
    expect(donusuYakala(url(GECERLI), okuyucu({}), a()).sonuc).toBe("riza-yok");
    expect(donusuYakala(url(GECERLI), okuyucu({ fc_riza: riza(Date.now() - 1) }), a()).sonuc).toBe("riza-yok");
    const y = donusuYakala(url(GECERLI), okuyucu({ fc_riza: riza() }), a());
    expect(y.sonuc).toBe("yazildi");
    expect(y.cerez).not.toContain("abc_DEF");
    expect(donusCoz(y.cerez, a())).toMatchObject({ drmKod: "abc_DEF-123", yetKod: "yk-xyz" });
    // Bankada vazgeçildi: rizaDrm/iptal kodu kabul edilir ama saklanmaz (durum backend'den).
    expect(donusuYakala(url(`${GECERLI}&rizaDrm=I&rizaIptDtyKod=13`), okuyucu({ fc_riza: riza() }), a()).sonuc).toBe("yazildi");
    // Başka amacın anahtarıyla çözülmez; süresi geçen okunmaz.
    expect(rizaCoz(y.cerez, a())).toBeNull();
    expect(donusCoz(y.cerez, a(), Date.now() + 11 * 60_000)).toBeNull();
  });

  it("tanınmayan adlar yok sayılır, tanınanlar alınır (banka fazladan alan eklese de kod kaybolmaz)", () => {
    const r = okuyucu({ fc_riza: riza() });
    for (const q of [`${GECERLI}&x=1`, `islemTarihi=2026-12-29&${GECERLI}&utm_source=banka&bos&=deger&%ZZ=1`]) {
      const y = donusuYakala(url(q), r, a());
      expect(y.sonuc, q).toBe("yazildi");
      expect(donusCoz(y.cerez, a())).toMatchObject({ rizaNo: "8f0e7c1a-0000-4000-8000-000000000001", drmKod: "abc_DEF-123", yetKod: "yk-xyz" });
    }
  });

  it("base64 kodlar: + / = kabul; kodlanmamış + boşluğa çevrilmez, %2B ve %2F çözülür", () => {
    const r = okuyucu({ fc_riza: riza() });
    const kod = (q: string) => donusCoz(donusuYakala(url(q), r, a()).cerez, a());
    expect(kod("rizaNo=r1&drmKod=ab+cd/ef==&yetKod=Yk+/9=")).toMatchObject({ drmKod: "ab+cd/ef==", yetKod: "Yk+/9=" });
    expect(kod("rizaNo=r1&drmKod=ab%2Bcd%2Fef%3D%3D")).toMatchObject({ drmKod: "ab+cd/ef==" });
    // URLSearchParams bunu "ab cd" okurdu: fark bu.
    expect(new URL("http://x/?d=ab+cd").searchParams.get("d")).toBe("ab cd");
    expect(sorguCiftleri("?d=ab+cd&e=%2B&f")).toEqual([
      ["d", "ab+cd"],
      ["e", "+"],
      ["f", ""],
    ]);
    // Boşluk (kodlanmış) hâlâ biçimsiz: kod içinde boşluk olmaz.
    expect(donusuYakala(url("rizaNo=r1&drmKod=ab%20cd"), r, a()).sonuc).toBe("gecersiz");
  });

  it("tanınan ad tekrarlanırsa, uzun, biçimsiz ya da çözülemezse: hiç yazılmaz", () => {
    const r = okuyucu({ fc_riza: riza() });
    for (const q of [
      `${GECERLI}&drmKod=ikinci`,
      `${GECERLI}&drmKod=abc_DEF-123`,
      "rizaNo=a&drmKod=%E0%A4%A",
      `rizaNo=a&drmKod=b&yetKod=${"y".repeat(257)}`,
      `rizaNo=${"a".repeat(65)}&drmKod=x`,
      `rizaNo=a&drmKod=${"b".repeat(129)}`,
      "rizaNo=a&drmKod=<script>",
      "rizaNo=a",
      `rizaNo=a&drmKod=b&rizaDrm=X`,
      `rizaNo=a&drmKod=b&pad=${"c".repeat(1100)}`,
    ])
      expect(donusuYakala(url(q), r, a()).sonuc, q).toBe("gecersiz");
  });

  it("bekleyen geçerli dönüşün üstüne rastgele bir bağlantı yazamaz", () => {
    const ilk = donusuYakala(url(GECERLI), okuyucu({ fc_riza: riza() }), a()).cerez!;
    const ikinci = donusuYakala(url("rizaNo=sahte&drmKod=sahte"), okuyucu({ fc_riza: riza(), fc_gkd: ilk }), a());
    expect(ikinci).toEqual({ sonuc: "bekleyen-var" });
  });
});

describe("başlatma (POST /api/banka/baslat)", () => {
  it("A: rıza şifreli çerezde, tarayıcıya consentId ve dönüş adresi inmez; dönüş adresi isteğin kökeni + /gkd-donus", async () => {
    const k = await tcknli();
    const r = await banka(k, "baslat", { hhsKod: "9001" });
    expect(r.status).toBe(200);
    const g = await json(r);
    expect(g).toEqual({ yontem: "A", yontemDegisti: false, sonraki: "/banka/onay" });
    const c = arka.banka.sonRiza()!;
    expect(JSON.stringify(g)).not.toContain(c.id);
    expect(k.cerezler.get("fc_riza")).not.toContain(c.id);
    expect(rizaCoz(k.cerezler.get("fc_riza"), ayarlar())).toMatchObject({ consentId: c.id, hhsKod: "9001", yontem: "A" });
    expect(c.redirectUri).toBe(`${KOKEN}/gkd-donus`);
    expect(k.satirlar.find((s) => s.startsWith("fc_riza="))).toMatch(/HttpOnly; SameSite=Lax/);
    expect(k.satirlar.find((s) => s.startsWith("fc_riza="))).toMatch(/Max-Age=1800/);
  });

  it("banka uygulamadan onayı desteklemiyorsa (decoupled_not_supported) bağlantıyla (Y) yeniden ister", async () => {
    const k = await tcknli();
    const r = await banka(k, "baslat", { hhsKod: "9003" });
    expect(await json(r)).toEqual({ yontem: "Y", yontemDegisti: true, sonraki: "/api/banka/git" });
    expect(arka.istekler.filter((i) => i.yol === "/consents" && i.yontem === "POST").map((i) => JSON.parse(i.govde).gkdYontem)).toEqual(["A", "Y"]);
    const git = await banka(k, "git");
    expect(git.headers.get("location")).toMatch(/\/sahte-banka\/gkd\/.+\?drmKod=/);
    expect(git.headers.get("referrer-policy")).toBe("no-referrer");
  });

  it("Origin olmadan ya da başka kökenden reddedilir; vekil POST /consents ve callback'i geçirmez", async () => {
    const k = await tcknli();
    expect((await banka(k, "baslat", { hhsKod: "9001" }, { koken: null })).status).toBe(403);
    expect((await banka(k, "baslat", { hhsKod: "9001" }, { koken: "https://kotu.example" })).status).toBe(403);
    expect((await veri(k, "POST", "consents", { hhsKod: "9001", redirectUri: "https://kotu.example/gkd-donus" })).status).toBe(404);
    expect((await veri(k, "POST", `consents/${crypto.randomUUID()}/callback`, { rizaNo: "x", drmKod: "y" })).status).toBe(404);
    expect(arka.sayi("/consents")).toBe(0);
  });

  it("izinli olmayan dönüş adresi: backend redirect_uri_not_allowed", async () => {
    const k = await tcknli();
    arka.banka.izinliDonusler = [];
    const r = await banka(k, "baslat", { hhsKod: "9001" });
    expect(r.status).toBe(400);
    expect((await json(r)).code).toBe("redirect_uri_not_allowed");
    expect(k.cerezler.has("fc_riza")).toBe(false);
  });
});

describe("bankadan dönüş (POST /api/banka/donus)", () => {
  it("onay: callback bir kez, iki çerez de biter, sonuç K; aynı dönüş yeniden gelirse callback gitmez", async () => {
    const k = await tcknli();
    const donusAdresi = await bankadaKarar(await yBaslat(k), "onay");
    expect(donusYaz(k, donusAdresi)).toBe("yazildi");
    const eski = k.kopya();
    const r = await banka(k, "donus", {});
    expect(r.status).toBe(200);
    expect((await json(r)).rizaDrm).toBe("K");
    expect(k.cerezler.has("fc_gkd")).toBe(false);
    expect(k.cerezler.has("fc_riza")).toBe(false);
    // Silme yanıtı kaybolmuş gibi eski çerezlerle tekrar: callback yok, durum okunur.
    const tekrar = await banka(eski, "donus", {});
    expect((await json(tekrar)).rizaDrm).toBe("K");
    expect(arka.istekler.filter((i) => i.yol.endsWith("/callback")).length).toBe(1);
  });

  it("iki sekme aynı anda: callback bir kez, ikisi de K görür", async () => {
    const k = await tcknli();
    donusYaz(k, await bankadaKarar(await yBaslat(k), "onay"));
    arka.gecikme.veri = 300;
    const [a, b] = await Promise.all([banka(k.kopya(), "donus", {}), banka(k.kopya(), "donus", {})]);
    arka.gecikme.veri = 0;
    expect([(await json(a)).rizaDrm, (await json(b)).rizaDrm]).toEqual(["K", "K"]);
    expect(arka.istekler.filter((i) => i.yol.endsWith("/callback")).length).toBe(1);
  });

  it("409 consent_not_pending: önce durum okunur (başka yerden tamamlanmış)", async () => {
    const k = await tcknli();
    donusYaz(k, await bankadaKarar(await yBaslat(k), "onay"));
    // Başka bir istemci (ör. mobil) aynı dönüşü işledi.
    arka.banka.sonRiza()!.drmKod = null;
    arka.banka.sonRiza()!.rizaDrm = "K";
    const r = await banka(k, "donus", {});
    expect(r.status).toBe(200);
    expect((await json(r)).rizaDrm).toBe("K");
    expect(arka.istekler.map((i) => `${i.yontem} ${i.yol}`).slice(-2)).toEqual([
      `POST /consents/${arka.banka.sonRiza()!.id}/callback`,
      `GET /consents/${arka.banka.sonRiza()!.id}`,
    ]);
  });

  it.each([
    ["ret", "13"],
    ["tckn", "08"],
  ] as const)("bankada %s: durum backend'den (I, %s)", async (karar, kod) => {
    const k = await tcknli();
    donusYaz(k, await bankadaKarar(await yBaslat(k), karar));
    const g = await json(await banka(k, "donus", {}));
    expect([g.rizaDrm, g.rizaIptDtyKod]).toEqual(["I", kod]);
    expect(k.cerezler.has("fc_riza")).toBe(false);
  });

  it("yanlış drmKod: drm_kod_invalid, dönüş çerezi silinir (bir daha denenmez)", async () => {
    const k = await tcknli();
    const d = new URL(await bankadaKarar(await yBaslat(k), "onay"));
    d.searchParams.set("drmKod", "baskasinin-kodu");
    donusYaz(k, d.href);
    const r = await banka(k, "donus", {});
    expect(r.status).toBe(400);
    expect((await json(r)).code).toBe("drm_kod_invalid");
    expect(k.cerezler.has("fc_gkd")).toBe(false);
    expect(k.cerezler.has("fc_riza")).toBe(true);
  });

  it("bank_error, bağlantı hâlâ B: durum okunur, dönüş çerezi kalır (drmKod harcanmadı); banka düzelince tekrar dene → K", async () => {
    const k = await tcknli();
    arka.banka.yetKodOmruMs = -1;
    donusYaz(k, await bankadaKarar(await yBaslat(k), "onay"));
    const c = arka.banka.sonRiza()!;
    const r = await banka(k, "donus", {});
    expect(r.status).toBe(502);
    expect(await json(r)).toMatchObject({ code: "bank_error", bankErrorCode: "TR.OHVPS.Resource.InvalidFormat" });
    expect(arka.sayi(`/consents/${c.id}`)).toBe(1);
    expect([k.cerezler.has("fc_gkd"), k.cerezler.has("fc_riza")]).toEqual([true, true]);
    expect(c.drmKod).not.toBeNull();
    // Bankanın geçici hatası geçti (sahte bankada: yetKod yeniden geçerli).
    (c.banka as { bitis: number }).bitis = Date.now() + 60_000;
    expect((await json(await banka(k, "donus", {}))).rizaDrm).toBe("K");
    expect([k.cerezler.has("fc_gkd"), k.cerezler.has("fc_riza")]).toEqual([false, false]);
  });

  it.each([
    ["I", "kapanmış: nedeni döner, iki çerez silinir", [false, false]],
    ["K", "bağlanmış: eşitlemeye geçilir, iki çerez silinir", [false, false]],
  ] as const)("bank_error, bağlantı %s (%s)", async (drm, _ad, cerezler) => {
    const k = await tcknli();
    donusYaz(k, await bankadaKarar(await yBaslat(k), "onay"));
    const c = arka.banka.sonRiza()!;
    arka.zorla.set(`/consents/${c.id}/callback`, { durum: 502, code: "bank_error", kez: 1 });
    c.rizaDrm = drm;
    if (drm === "I") c.rizaIptDtyKod = "13";
    const r = await banka(k, "donus", {});
    expect(r.status).toBe(200);
    expect(await json(r)).toMatchObject({ rizaDrm: drm });
    expect([k.cerezler.has("fc_gkd"), k.cerezler.has("fc_riza")]).toEqual(cerezler);
  });

  it("bank_error ve durum da okunamıyor: çerezler kalır, bank_error döner (Tekrar dene)", async () => {
    const k = await tcknli();
    donusYaz(k, await bankadaKarar(await yBaslat(k), "onay"));
    const c = arka.banka.sonRiza()!;
    arka.zorla.set(`/consents/${c.id}/callback`, { durum: 502, code: "bank_error", kez: 1 });
    arka.zorla.set(`/consents/${c.id}`, { durum: 0, kopar: true, kez: 1 });
    const r = await banka(k, "donus", {});
    expect((await json(r)).code).toBe("bank_error");
    expect([k.cerezler.has("fc_gkd"), k.cerezler.has("fc_riza")]).toEqual([true, true]);
    expect((await json(await banka(k, "donus", {}))).rizaDrm).toBe("K");
  });

  it("sunucuya ulaşılamazsa dönüş durur (Tekrar dene ile aynı kodlar)", async () => {
    const k = await tcknli();
    donusYaz(k, await bankadaKarar(await yBaslat(k), "onay"));
    arka.zorla.set(`/consents/${arka.banka.sonRiza()!.id}/callback`, { durum: 0, kopar: true, kez: 1 });
    const r = await banka(k, "donus", {});
    expect((await json(r)).code).toBe("backend_unavailable");
    expect(k.cerezler.has("fc_gkd")).toBe(true);
    expect((await json(await banka(k, "donus", {}))).rizaDrm).toBe("K");
  });

  it("dönüşte kilitli ya da oturum bitmiş: dönüş çerezleri durur, PIN/girişten sonra tamamlanır", async () => {
    const k = await tcknli();
    donusYaz(k, await bankadaKarar(await yBaslat(k), "onay"));
    const etkin = k.cerezler.get("fc_etkin")!;
    k.cerezler.set("fc_etkin", "0.bozuk");
    expect((await banka(k, "donus", {})).status).toBe(423);
    expect([k.cerezler.has("fc_gkd"), k.cerezler.has("fc_riza")]).toEqual([true, true]);
    // Oturum backend'de bitti: oturum çerezleri silinir ama banka çerezleri kalır.
    k.cerezler.set("fc_etkin", etkin);
    arka.oturumlariKapat("test");
    k.cerezler.delete("fc_at");
    const bitti = await banka(k, "donus", {});
    expect((await json(bitti)).code).toBe("session_expired");
    expect([k.cerezler.has("fc_rt"), k.cerezler.has("fc_gkd"), k.cerezler.has("fc_riza")]).toEqual([false, true, true]);
    await giris(k);
    expect((await json(await banka(k, "donus", {}))).rizaDrm).toBe("K");
  });

  it("başka kullanıcı girdi: consent_not_found, iki çerez de biter", async () => {
    const k = await tcknli();
    donusYaz(k, await bankadaKarar(await yBaslat(k), "onay"));
    arka.kullaniciEkle("+905550000002", PIN);
    await giris(k, "+905550000002");
    const r = await banka(k, "donus", {});
    expect(r.status).toBe(404);
    expect((await json(r)).code).toBe("consent_not_found");
    expect([k.cerezler.has("fc_gkd"), k.cerezler.has("fc_riza")]).toEqual([false, false]);
  });

  it("bekleyen bağlantı yoksa bank_flow_missing", async () => {
    const k = await tcknli();
    const r = await banka(k, "donus", {});
    expect(r.status).toBe(404);
    expect((await json(r)).code).toBe("bank_flow_missing");
  });

  it("çıkış ve 'Başka hesapla gir' banka çerezlerini siler", async () => {
    const k = await tcknli();
    donusYaz(k, await bankadaKarar(await yBaslat(k), "onay"));
    await kimlik(k, "logout");
    expect([k.cerezler.has("fc_gkd"), k.cerezler.has("fc_riza")]).toEqual([false, false]);
  });
});

describe("ayrık onay bekleme (GET /api/banka/durum)", () => {
  it("bankada onaylanınca K; sorgu kilidi uzatmaz (etkileşim başlığı yoksa etkinlik çerezi yazılmaz)", async () => {
    const k = await tcknli();
    await banka(k, "baslat", { hhsKod: "9001" });
    const once = k.cerezler.get("fc_etkin");
    let g = await json(await banka(k, "durum"));
    expect(g.rizaDrm).toBe("B");
    arka.banka.bankadaOnayla(arka.banka.sonRiza()!.id);
    g = await json(await banka(k, "durum"));
    expect(g.rizaDrm).toBe("K");
    expect(k.cerezler.get("fc_etkin")).toBe(once);
    expect(k.cerezler.has("fc_riza")).toBe(false);
  });

  it("D23 yenileme: bağlı bankada yenile → backend'e renew, çerezde bayrak; onaylanınca yeni izin K, eski kapanır", async () => {
    const k = await tcknli();
    await banka(k, "baslat", { hhsKod: "9001" });
    const eski = arka.banka.sonRiza()!;
    arka.banka.bankadaOnayla(eski.id);
    expect((await json(await banka(k, "durum"))).rizaDrm).toBe("K");
    // Yenilemesiz istek bugünkü gibi consent_already_active.
    expect((await json(await banka(k, "baslat", { hhsKod: "9001" }))).code).toBe("consent_already_active");
    expect((await banka(k, "baslat", { hhsKod: "9001", yenile: true })).status).toBe(200);
    const govdeler = arka.istekler.filter((i) => i.yol === "/consents" && i.yontem === "POST").map((i) => JSON.parse(i.govde));
    expect(govdeler.at(-2)?.renew).toBeUndefined();
    expect(govdeler.at(-1)?.renew).toBe(true);
    expect(rizaCoz(k.cerezler.get("fc_riza"), ayarlar())).toMatchObject({ hhsKod: "9001", yenile: true });
    const yeni = arka.banka.sonRiza()!;
    arka.banka.bankadaOnayla(yeni.id);
    expect(await json(await banka(k, "durum"))).toMatchObject({ id: yeni.id, rizaDrm: "K" });
    expect(eski).toMatchObject({ rizaDrm: "I", rizaIptDtyKod: "01" });
  });

  it("bankada reddedildi: I ve iptal kodu; bağlantı yoksa bank_flow_missing", async () => {
    const k = await tcknli();
    await banka(k, "baslat", { hhsKod: "9001" });
    arka.banka.bankadaReddet(arka.banka.sonRiza()!.id, "08");
    expect(await json(await banka(k, "durum"))).toMatchObject({ rizaDrm: "I", rizaIptDtyKod: "08" });
    expect((await json(await banka(k, "durum"))).code).toBe("bank_flow_missing");
  });
});

describe("kimlik numarası kaydı ve düzeltme", () => {
  it("ilk kayıt yalnız numarayla; tckn_in_use; ikinci kez PIN ve SMS olmadan tckn_already_set", async () => {
    const k = await giris();
    expect((await veri(k, "PUT", "me/tckn", { tckn: TCKN })).status).toBe(204);
    expect((await json(await veri(k, "PUT", "me/tckn", { tckn: "10000000214" }))).code).toBe("tckn_already_set");
    arka.kullaniciEkle("+905550000002", PIN);
    const b = await giris(new Kavanoz(), "+905550000002");
    expect((await json(await veri(b, "PUT", "me/tckn", { tckn: TCKN }))).code).toBe("tckn_in_use");
  });

  it("düzeltme: SMS oturumdaki numaraya (istemcinin numarası yok sayılır), yanlış PIN 403, bilet BFF'den", async () => {
    const k = await tcknli();
    const otp = await kimlik(k, "otp", { amac: "tckn", phone: "05559998877" });
    expect(otp.status).toBe(200);
    expect((await json(otp)).sonraki).toBe("/banka/kimlik-duzelt?adim=kod");
    expect(JSON.parse(arka.istekler.filter((i) => i.yol === "/auth/otp").at(-1)!.govde).phone).toBe(TELEFON);
    expect((await json(await kimlik(k, "otp/verify", { code: OTP }))).sonraki).toBe("/banka/kimlik-duzelt?adim=numara");
    // Bu akışın biletiyle giriş yapılamaz.
    expect((await json(await kimlik(k, "login", { pin: PIN }))).code).toBe("flow_expired");
    const yanlis = await veri(k, "PUT", "me/tckn", { tckn: "10000000382", pin: "000001" });
    expect([yanlis.status, (await json(yanlis)).code]).toEqual([403, "invalid_pin"]);
    expect((await veri(k, "PUT", "me/tckn", { tckn: "10000000382", pin: PIN, verificationToken: "istemcinin" })).status).toBe(204);
    expect(k.cerezler.has("fc_bilet")).toBe(false);
    expect(k.cerezler.has("fc_akis")).toBe(false);
  });

  it("bağlı banka varken tckn_change_blocked; 5 yanlış PIN account_locked (423)", async () => {
    const k = await tcknli();
    await banka(k, "baslat", { hhsKod: "9001" });
    arka.banka.bankadaOnayla(arka.banka.sonRiza()!.id);
    await banka(k, "durum");
    await kimlik(k, "otp", { amac: "tckn" });
    await kimlik(k, "otp/verify", { code: OTP });
    expect((await json(await veri(k, "PUT", "me/tckn", { tckn: "10000000382", pin: PIN }))).code).toBe("tckn_change_blocked");
    await veri(k, "DELETE", `consents/${arka.banka.sonRiza()!.id}`);
    let son: Response | null = null;
    for (let i = 0; i < 5; i++) son = await veri(k, "PUT", "me/tckn", { tckn: "10000000382", pin: "000001" });
    expect([son!.status, (await json(son!)).code]).toEqual([423, "account_locked"]);
  });
});

describe("hata kodları → ekranın eylemi", () => {
  const h = (durum: number, code: string, ek: Record<string, unknown> = {}) => apiHatasi(durum, { status: durum, title: "t", code, ...ek });
  it.each([
    ["tckn_required", 409, "kimlik"],
    ["tckn_in_use", 409, "mesaj"],
    ["tckn_already_set", 409, "mesaj"],
    ["tckn_change_blocked", 409, "mesaj"],
    ["bank_not_found", 404, "yeniden"],
    ["redirect_uri_not_allowed", 400, "mesaj"],
    ["decoupled_not_supported", 400, "mesaj"],
    ["consent_already_active", 409, "mesaj"],
    ["consent_not_pending", 409, "yeniden"],
    ["consent_not_found", 404, "yeniden"],
    ["drm_kod_invalid", 400, "yeniden"],
    ["bank_error", 502, "yeniden"],
    ["backend_unavailable", 502, "tekrar"],
    ["bank_flow_missing", 404, "yeniden"],
    ["session_expired", 401, "oturum"],
    ["locked", 423, "oturum"],
  ])("%s → %s", (kod, durum, tur) => {
    const e = bankaHataEylemi(h(durum, kod));
    expect(e.tur).toBe(tur);
    if ("metin" in e && e.metin) expect(e.metin).not.toBe("t");
  });

  it("bank_error bankanın kodunu söyler; tckn_change_blocked mesaj (bağlantı ekranda, Hesap'ın bağlı bankalarına; S23)", () => {
    expect(bankaHataEylemi(h(502, "bank_error", { bankErrorCode: "TR.X" }))).toMatchObject({ metin: expect.stringContaining("TR.X") });
    const e = bankaHataEylemi(h(409, "tckn_change_blocked"));
    expect(e.tur).toBe("mesaj");
  });
});

describe("liste ve eşitleme yardımcıları", () => {
  const r = (hhsKod: string, rizaDrm: ConsentDto["rizaDrm"], createdAt: string, kod: string | null = null) =>
    ({ id: crypto.randomUUID(), hhsKod, rizaDrm, createdAt, rizaIptDtyKod: kod, iptalNedeni: null }) as ConsentDto;

  it("bağlı (K) izin varsa o, yoksa bankanın en yeni bağlantısı karar verir (D23: yenileme beklerken ya da reddedilince banka bağlı)", () => {
    const m = bankaBaglantilari([
      r("9001", "I", "2026-11-01T00:00:00Z", "03"),
      r("9001", "I", "2026-12-20T00:00:00Z", "13"),
      r("9002", "B", "2026-12-21T00:00:00Z"),
      r("9003", "K", "2026-12-01T00:00:00Z"),
      r("9003", "B", "2026-12-28T00:00:00Z"),
      r("9004", "I", "2026-12-28T00:00:00Z", "13"),
      r("9004", "K", "2026-12-01T00:00:00Z"),
    ]);
    expect(bankaDurumu(m.get("9001"))).toBe("bagla");
    expect(iptalMetni(m.get("9001")!)).toMatch(/vazgeçtin/);
    expect(bankaDurumu(m.get("9002"))).toBe("bekliyor");
    expect(bankaDurumu(m.get("9003"))).toBe("bagli");
    expect(bankaDurumu(m.get("9004"))).toBe("bagli");
    expect(bankaDurumu(m.get("9005"))).toBe("bagla");
    expect(iptalMetni(r("9001", "I", "x", "08"))).toMatch(/kimlik/);
  });

  it("maaş günü düzenli kalemdeki maaştan; Türkçe ek", () => {
    const k = (o: Partial<RecurringItemDto>) => ({ type: "salary", status: "suggested", activity: "active", dayOfMonth: null, nextExpectedDate: null, ...o }) as RecurringItemDto;
    expect(maasGunu([k({ dayOfMonth: 15 })])).toBe(15);
    expect(maasGunu([k({ nextExpectedDate: "2027-01-03" })])).toBe(3);
    expect(maasGunu([k({ dayOfMonth: 15, status: "rejected" })])).toBeNull();
    expect(maasGunu([k({ type: "rent", dayOfMonth: 1 })])).toBeNull();
    expect([1, 2, 3, 6, 9, 10, 15, 20, 30].map((n) => `${n}'${gunEki(n)}`)).toEqual([
      "1'i",
      "2'si",
      "3'ü",
      "6'sı",
      "9'u",
      "10'u",
      "15'i",
      "20'si",
      "30'u",
    ]);
  });
});
