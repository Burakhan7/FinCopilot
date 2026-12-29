import { afterAll, afterEach, beforeAll, beforeEach, describe, expect, it, vi } from "vitest";
import { ayarlar } from "@/bff/ayarlar";
import { kimlikIslemi } from "@/bff/kimlik";
import { etkinlikDegeri } from "@/bff/kilit";
import { durumuSifirla } from "@/bff/oturum";
import { vekil } from "@/bff/vekil";
import { Kavanoz, istek } from "../destek/kavanoz";
import { OTP, PIN, type SahteArkaUc, TELEFON, sahteArkaUcBaslat } from "../destek/sahte-arka-uc";

let arka: SahteArkaUc;
/** Etkinlik imzası WEB_SESSION_SECRET'ın kendisiyle değil, HKDF ile türetilen anahtarla. */
const GIZLI = ayarlar().anahtar.etkinlik;
const bekle = (ms: number) => new Promise((r) => setTimeout(r, ms));

beforeAll(async () => {
  arka = await sahteArkaUcBaslat();
  process.env.API_BASE_URL = arka.adres;
});
afterAll(() => arka.kapat());
beforeEach(() => {
  arka.sifirla();
  // Bekleme/saatlik sınırı ayrı testte; diğerleri aynı numarayla art arda kod ister.
  arka.ayar.otpBeklemeMs = 0;
  arka.ayar.otpSaatlik = 1000;
  durumuSifirla();
});
afterEach(() => vi.restoreAllMocks());

const kimlik = async (k: Kavanoz, islem: string, govde?: unknown) =>
  k.uygula(await kimlikIslemi(istek(`/api/auth/${islem}`, k, { yontem: "POST", govde: govde ?? {} })));
const getir = async (k: Kavanoz, yol: string, s: Parameters<typeof istek>[2] = {}) => k.uygula(await vekil(istek(yol, k, s)));

/** Gerçek akış: kod iste → doğrula → PIN ile giriş (numara ve bilet akış çerezinden). */
async function smsDogrula(k: Kavanoz, telefon = TELEFON, amac?: "sifirla") {
  expect((await kimlik(k, "otp", { phone: telefon, amac })).status).toBe(200);
  const v = await kimlik(k, "otp/verify", { code: OTP });
  expect(v.status).toBe(200);
  return v;
}

async function girisYap(): Promise<Kavanoz> {
  const k = new Kavanoz();
  await smsDogrula(k);
  const r = await kimlik(k, "login", { pin: PIN });
  expect(r.status).toBe(200);
  arka.istekler.length = 0;
  return k;
}

const govde = async (r: Response) => (await r.clone().json()) as { code?: string };
const acikOturumVar = () => [...arka.oturumlar.values()].some((o) => !o.kapali);

describe("tek uçuşlu yenileme", () => {
  it("süresi dolmuş access ile 10 eşzamanlı istek → 1 yenileme, 10 başarılı yanıt", async () => {
    const k = await girisYap();
    arka.erisimleriBitir();
    arka.gecikme.yenileme = 50;
    const yanitlar = await Promise.all(Array.from({ length: 10 }, () => vekil(istek("/api/me", k))));
    expect(yanitlar.map((r) => r.status)).toEqual(Array(10).fill(200));
    expect(arka.sayi("/auth/refresh")).toBe(1);
    expect(arka.sayi("/me")).toBe(20); // 10 ret + 10 tekrar
    expect(acikOturumVar()).toBe(true);
    // Hepsi aynı (en yeni) token'ı yazar.
    const rt = new Set(yanitlar.flatMap((r) => r.headers.getSetCookie().filter((s) => s.startsWith("fc_rt="))));
    expect(rt.size).toBe(1);
  });

  it("access çerezi hiç yoksa da tek yenileme (önceden)", async () => {
    const k = await girisYap();
    k.cerezler.delete("fc_at");
    const yanitlar = await Promise.all(Array.from({ length: 10 }, () => vekil(istek("/api/me", k))));
    expect(yanitlar.every((r) => r.status === 200)).toBe(true);
    expect(arka.sayi("/auth/refresh")).toBe(1);
    expect(arka.sayi("/me")).toBe(10);
  });

  it("eski çerezle 30 sn içinde gelen istek backend'e eski token'ı göndermez", async () => {
    const k = await girisYap();
    const eski = k.kopya();
    eski.cerezler.delete("fc_at");
    k.cerezler.delete("fc_at");
    expect((await getir(k, "/api/me")).status).toBe(200);
    const r = await vekil(istek("/api/me", eski));
    expect(r.status).toBe(200);
    expect(arka.sayi("/auth/refresh")).toBe(1);
    expect(r.headers.getSetCookie().find((s) => s.startsWith("fc_rt="))).toContain(encodeURIComponent(k.cerezler.get("fc_rt")!));
    expect(acikOturumVar()).toBe(true);
  });

  it("yenileme başarısızsa hepsi session_expired alır, çerezler silinir", async () => {
    const k = await girisYap();
    arka.erisimleriBitir();
    arka.oturumlariKapat("revoked");
    const yanitlar = await Promise.all(Array.from({ length: 10 }, () => vekil(istek("/api/me", k))));
    expect(yanitlar.map((r) => r.status)).toEqual(Array(10).fill(401));
    expect(new Set(await Promise.all(yanitlar.map(async (r) => (await govde(r)).code)))).toEqual(new Set(["session_expired"]));
    expect(arka.sayi("/auth/refresh")).toBe(1);
    k.uygula(yanitlar[0]!);
    expect(k.cerezler.has("fc_rt")).toBe(false);
  });
});

describe("yenilemeden sonra veri isteği düşerse yeni token'lar kaybolmaz", () => {
  // Eski token tarayıcıda kalırsa 30 sn kaydı bitince backend'e gider: reuse_detected, kullanıcı atılır.
  const otuzSaniyeSonra = () => durumuSifirla();

  it("access çerezi yok → yenileme → veri isteği kopuyor: yeni token'lar yazılır", async () => {
    const k = await girisYap();
    const eskiRt = k.cerezler.get("fc_rt");
    k.cerezler.delete("fc_at");
    arka.kopar.add("/me");
    const r = await getir(k, "/api/me");
    expect(r.status).toBe(502);
    expect((await govde(r)).code).toBe("backend_unavailable");
    expect(k.cerezler.get("fc_rt")).not.toBe(eskiRt);
    arka.kopar.clear();
    otuzSaniyeSonra();
    k.cerezler.delete("fc_at");
    expect((await getir(k, "/api/me")).status).toBe(200);
    expect(acikOturumVar()).toBe(true);
  });

  it("access reddedildi → yenileme → ikinci deneme kopuyor: yeni token'lar yazılır", async () => {
    const k = await girisYap();
    const eskiRt = k.cerezler.get("fc_rt");
    arka.erisimleriBitir();
    arka.kopar.add("/me");
    const r = await getir(k, "/api/me");
    expect(r.status).toBe(502);
    expect(arka.sayi("/auth/refresh")).toBe(1);
    expect(k.cerezler.get("fc_rt")).not.toBe(eskiRt);
    arka.kopar.clear();
    otuzSaniyeSonra();
    arka.erisimleriBitir();
    expect((await getir(k, "/api/me")).status).toBe(200);
    expect(acikOturumVar()).toBe(true);
  });

  it("çıkış sırasında kopan istek iptal edilmiş zincirin token'larını yazmaz", async () => {
    const k = await girisYap();
    k.cerezler.delete("fc_at");
    arka.gecikme.yenileme = 150;
    arka.kopar.add("/me");
    const veri = vekil(istek("/api/me", k));
    await bekle(30);
    const cikis = await kimlikIslemi(istek("/api/auth/logout", k, { yontem: "POST" }));
    const v = await veri;
    k.uygula(cikis);
    k.uygula(v);
    expect(v.headers.getSetCookie().some((s) => /^fc_(rt|at)=[^;]+;/.test(s) && !s.includes("Max-Age=0"))).toBe(false);
    expect(k.cerezler.has("fc_rt")).toBe(false);
  });
});

describe("401'de code varsa yenileme yok", () => {
  it("yanlış PIN ile unlock → backend'e 1 istek, hata aynen", async () => {
    const k = await girisYap();
    const r = await kimlik(k, "unlock", { pin: "000000" });
    expect(r.status).toBe(401);
    expect((await govde(r)).code).toBe("invalid_pin");
    expect(arka.istekler.map((i) => i.yol)).toEqual(["/auth/unlock"]);
    expect(k.cerezler.has("fc_rt")).toBe(true); // oturum sürüyor
  });

  it("yanlış PIN ile PUT /me/tckn → backend'e 1 istek", async () => {
    const k = await girisYap();
    // Kural ayrıntısı (kayıtlı numara + bilet + PIN) banka.test.ts'te; burada yalnız 403 + code'da yenileme olmadığı.
    arka.zorla.set("/me/tckn", { durum: 403, code: "invalid_pin", title: "PIN hatalı. 4 deneme hakkın kaldı." });
    const r = await getir(k, "/api/me/tckn", { yontem: "PUT", govde: { tckn: "10000000146", pin: "000000" } });
    expect(r.status).toBe(403);
    expect((await govde(r)).code).toBe("invalid_pin");
    expect(arka.istekler.map((i) => i.yol)).toEqual(["/me/tckn"]);
  });

  it("vekilde 401 + code (user_not_found) → 1 istek, yenileme yok, backend'in yanıtı gider, oturum çerezleri silinir", async () => {
    const k = await girisYap();
    arka.meKodlu401 = true;
    const r = await getir(k, "/api/me");
    expect(r.status).toBe(401);
    expect((await govde(r)).code).toBe("user_not_found");
    expect(arka.istekler.map((i) => i.yol)).toEqual(["/me"]);
    expect(k.cerezler.has("fc_rt")).toBe(false);
    expect(k.cerezler.has("fc_ad")).toBe(false);
  });
});

describe("kilit açma ile yenileme aynı sırada", () => {
  it("aynı anda 2 unlock → oturum kapanmaz, ikisi farklı token'la", async () => {
    const k = await girisYap();
    arka.gecikme.kilitAcma = 40;
    const [a, b] = await Promise.all([
      kimlikIslemi(istek("/api/auth/unlock", k, { yontem: "POST", govde: { pin: PIN } })),
      kimlikIslemi(istek("/api/auth/unlock", k, { yontem: "POST", govde: { pin: PIN } })),
    ]);
    expect([a!.status, b!.status]).toEqual([200, 200]);
    const gonderilen = arka.istekler.filter((i) => i.yol === "/auth/unlock").map((i) => JSON.parse(i.govde).refreshToken);
    expect(gonderilen).toHaveLength(2);
    expect(new Set(gonderilen).size).toBe(2);
    expect(acikOturumVar()).toBe(true);
  });

  it("unlock + yenileme aynı anda → oturum kapanmaz", async () => {
    const k = await girisYap();
    k.cerezler.delete("fc_at");
    arka.gecikme.yenileme = 40;
    const [veri, ac] = await Promise.all([
      vekil(istek("/api/me", k)),
      kimlikIslemi(istek("/api/auth/unlock", k, { yontem: "POST", govde: { pin: PIN } })),
    ]);
    expect([veri.status, ac.status]).toEqual([200, 200]);
    expect(arka.sayi("/auth/refresh") + arka.sayi("/auth/unlock")).toBe(2);
    expect(acikOturumVar()).toBe(true);
    expect([...arka.oturumlar.values()].some((o) => o.kapali === "reuse_detected")).toBe(false);
  });

  it("unlock kayıttan PIN'siz yanıt vermez: yanlış PIN, kayıt varken de reddedilir", async () => {
    const k = await girisYap();
    const eski = k.kopya();
    k.cerezler.delete("fc_at");
    await getir(k, "/api/me"); // eski → yeni kaydı oluşur
    const r = await kimlikIslemi(istek("/api/auth/unlock", eski, { yontem: "POST", govde: { pin: "000000" } }));
    expect(r.status).toBe(401);
    expect((await govde(r)).code).toBe("invalid_pin");
    // Backend'e kayıttaki yeni token'la gitti, eskiyle değil.
    const son = arka.istekler.filter((i) => i.yol === "/auth/unlock").map((i) => JSON.parse(i.govde).refreshToken);
    expect(son).toEqual([k.cerezler.get("fc_rt")]);
    expect(acikOturumVar()).toBe(true);
  });
});

describe("kilit", () => {
  it("kilitliyken veri isteği reddedilir, yenileme yapılmaz, access çerezi silinir", async () => {
    const k = await girisYap();
    k.cerezler.set("fc_etkin", etkinlikDegeri(Date.now() - 6 * 60_000, GIZLI));
    k.cerezler.delete("fc_at");
    const r = await getir(k, "/api/me");
    expect(r.status).toBe(423);
    expect((await govde(r)).code).toBe("locked");
    expect(arka.istekler).toHaveLength(0);
  });

  it("kilitliyken 30 sn kaydı kullanılmaz", async () => {
    const k = await girisYap();
    const eski = k.kopya();
    k.cerezler.delete("fc_at");
    await getir(k, "/api/me"); // kayıt oluştu
    arka.istekler.length = 0;
    eski.cerezler.delete("fc_at");
    eski.cerezler.set("fc_etkin", etkinlikDegeri(Date.now() - 6 * 60_000, GIZLI));
    const r = await vekil(istek("/api/me", eski));
    expect(r.status).toBe(423);
    expect(r.headers.getSetCookie().some((s) => s.startsWith("fc_rt=") || (s.startsWith("fc_at=") && !s.includes("Max-Age=0")))).toBe(false);
    expect(arka.istekler).toHaveLength(0);
  });

  it("imzası bozuk ya da hiç olmayan etkinlik çerezi kilitli sayılır", async () => {
    const k = await girisYap();
    k.cerezler.set("fc_etkin", `${Date.now()}.sahte`);
    expect((await getir(k, "/api/me")).status).toBe(423);
    k.cerezler.delete("fc_etkin");
    expect((await getir(k, "/api/me")).status).toBe(423);
  });

  it("kilit süresi yalnız bildirilen kullanıcı etkileşimiyle uzar; başlıksız istek uzatmaz", async () => {
    const k = await girisYap();
    const once = Date.now() - 60_000;
    k.cerezler.set("fc_etkin", etkinlikDegeri(once, GIZLI));
    const r = await vekil(istek("/api/me", k));
    expect(r.headers.getSetCookie().some((s) => s.startsWith("fc_etkin="))).toBe(false);
    await getir(k, "/api/me", { baslik: { "x-fc-etkinlik-once": "2000" } });
    const yeni = Number(k.cerezler.get("fc_etkin")!.split(".")[0]);
    expect(Math.abs(yeni - (Date.now() - 2000))).toBeLessThan(200);
  });

  it("başlık geçen süre: bilgisayar saati 6 dakika geri olan kullanıcı da uzatır (sunucu kendi saatinden çıkarır)", async () => {
    const k = await girisYap();
    k.cerezler.set("fc_etkin", etkinlikDegeri(Date.now() - 4 * 60_000, GIZLI));
    // İstemcinin mutlak saati (6 dk geri) hiç gitmez; yalnız "10 sn önce" bilgisi.
    const r = await kimlikIslemi(istek("/api/auth/etkin", k, { yontem: "POST", baslik: { "x-fc-etkinlik-once": "10000" } }));
    expect(r.status).toBe(200);
    k.uygula(r);
    const yeni = Number(k.cerezler.get("fc_etkin")!.split(".")[0]);
    expect(Math.abs(yeni - (Date.now() - 10_000))).toBeLessThan(200);
  });

  it("eksi, geçersiz ya da kilit süresinden uzun geçen süre yok sayılır", async () => {
    const k = await girisYap();
    const once = Date.now() - 60_000;
    for (const deger of ["-5000", "abc", "", "1e400", "NaN", String(6 * 60_000), "12.5.3"]) {
      k.cerezler.set("fc_etkin", etkinlikDegeri(once, GIZLI));
      const r = await getir(k, "/api/me", { baslik: { "x-fc-etkinlik-once": deger } });
      expect(r.status, deger).toBe(200);
      expect(r.headers.getSetCookie().some((s) => s.startsWith("fc_etkin=")), deger).toBe(false);
    }
  });
});

describe("hafif etkinlik bildirimi (POST /api/auth/etkin)", () => {
  /** `once`: son etkileşimden bu yana geçen ms. */
  const bildir = async (k: Kavanoz, once: number, koken?: string | null) =>
    k.uygula(await kimlikIslemi(istek("/api/auth/etkin", k, { yontem: "POST", baslik: { "x-fc-etkinlik-once": String(once) }, koken })));
  afterEach(() => vi.useRealTimers());

  it("5 dakikadan uzun okuyan (istek atmayan) kullanıcı bildirimle kilitlenmez; backend'e gidilmez", async () => {
    vi.useFakeTimers({ toFake: ["Date"] });
    const t0 = Date.now();
    const k = await girisYap();
    vi.setSystemTime(t0 + 4 * 60_000);
    const r = await bildir(k, 10_000);
    expect(r.status).toBe(200);
    expect(await r.json()).toEqual({ oturum: true, kilitli: false, kalanMs: 290_000 });
    expect(arka.istekler).toHaveLength(0);
    vi.setSystemTime(t0 + 6 * 60_000);
    const v = await getir(k, "/api/me", { baslik: { "x-fc-etkinlik-once": "10000" } });
    expect(v.status).toBe(200);
  });

  it("süresi geçmiş kilit bildirimle açılmaz", async () => {
    const k = await girisYap();
    k.cerezler.set("fc_etkin", etkinlikDegeri(Date.now() - 6 * 60_000, GIZLI));
    const r = await bildir(k, 0);
    expect(r.status).toBe(423);
    expect((await govde(r)).code).toBe("locked");
    expect(r.headers.getSetCookie().some((s) => s.startsWith("fc_etkin="))).toBe(false);
    expect(arka.istekler).toHaveLength(0);
  });

  it("oturum yoksa 401, Origin yoksa 403", async () => {
    expect((await bildir(new Kavanoz(), 0)).status).toBe(401);
    const k = await girisYap();
    expect((await bildir(k, 0, null)).status).toBe(403);
  });
});

describe("çıkış ve yeni giriş", () => {
  it("çıkış sırasında süren istek (yenileme sürerken) → çerez geri gelmez", async () => {
    const k = await girisYap();
    k.cerezler.delete("fc_at");
    arka.gecikme.yenileme = 150;
    const veri = vekil(istek("/api/me", k));
    await bekle(30);
    const cikis = await kimlikIslemi(istek("/api/auth/logout", k, { yontem: "POST" }));
    const v = await veri;
    expect(cikis.status).toBe(204);
    // Önce çıkış yanıtı, sonra geç gelen veri yanıtı uygulanır.
    k.uygula(cikis);
    k.uygula(v);
    expect(k.cerezler.has("fc_rt")).toBe(false);
    expect(k.cerezler.has("fc_at")).toBe(false);
    expect(v.headers.getSetCookie().some((s) => /^fc_(rt|at)=[^;]+;/.test(s) && !s.includes("Max-Age=0"))).toBe(false);
    expect(acikOturumVar()).toBe(false);
    expect(k.cerezler.has("fc_cihaz")).toBe(true); // cihaz kimliği kalır
  });

  it("çıkış sırasında süren istek (veri isteği sürerken) → çerez geri gelmez", async () => {
    const k = await girisYap();
    k.cerezler.delete("fc_at");
    arka.gecikme.veri = 150;
    const veri = vekil(istek("/api/me", k));
    await bekle(60); // yenileme bitti, /me sürüyor
    const cikis = await kimlikIslemi(istek("/api/auth/logout", k, { yontem: "POST" }));
    const v = await veri;
    k.uygula(cikis);
    k.uygula(v);
    expect(k.cerezler.has("fc_rt")).toBe(false);
    expect(acikOturumVar()).toBe(false);
  });

  it("çıkış 30 sn kaydını hemen siler: eski çerezle gelen istek oturum açamaz", async () => {
    const k = await girisYap();
    const eski = k.kopya();
    k.cerezler.delete("fc_at");
    await getir(k, "/api/me");
    await kimlik(k, "logout");
    eski.cerezler.delete("fc_at");
    const r = await vekil(istek("/api/me", eski));
    expect(r.status).toBe(401);
    expect(r.headers.getSetCookie().some((s) => s.startsWith("fc_rt=") && !s.includes("Max-Age=0"))).toBe(false);
  });

  it("PIN sıfırlama eski zinciri iptal eder; süren eski istek yeni çerezleri ezmez", async () => {
    const k = await girisYap();
    arka.ayar.otpBeklemeMs = 0;
    await smsDogrula(k, TELEFON, "sifirla");
    k.cerezler.delete("fc_at");
    arka.gecikme.yenileme = 150;
    const eskiIstek = vekil(istek("/api/me", k.kopya()));
    await bekle(30);
    const sifirla = await kimlik(k, "pin/reset", { newPin: "246813" });
    expect(sifirla.status).toBe(200);
    const yeniRt = k.cerezler.get("fc_rt");
    k.uygula(await eskiIstek);
    expect(k.cerezler.get("fc_rt")).toBe(yeniRt);
  });
});

describe("açık liste ve köken", () => {
  it.each([
    ["POST", "/api/olay-dinleme"],
    ["POST", "/api/sistem-olay-dinleme"],
    ["GET", "/api/hangfire"],
    ["GET", "/api/openapi/v1.json"],
    ["POST", "/api/auth/refresh"],
    ["GET", "/api/me%2f..%2f..%2folay-dinleme"],
    ["GET", "/api/%2e%2e/olay-dinleme"],
    ["GET", "/api//me"],
    ["GET", "/api/me/"],
    ["GET", "/api/me%2Ftckn"],
    ["PATCH", "/api/me"],
    ["DELETE", "/api/me"],
    ["GET", "/api/consents/not-a-guid"],
    ["PUT", "/api/transactions/other/00000000-0000-0000-0000-000000000000/category"],
    ["GET", "/api/transactions/other/00000000-0000-0000-0000-000000000000"],
    ["GET", "/api/transactions/card/not-a-guid"],
    ["DELETE", "/api/transactions/card/00000000-0000-0000-0000-000000000000"],
    ["POST", "/api/auth/otp%2fverify"],
  ])("%s %s → 404, backend'e gitmez", async (yontem, yol) => {
    const k = await girisYap();
    const islev = yol.startsWith("/api/auth/") ? kimlikIslemi : vekil;
    const r = await islev(istek(yol, k, { yontem, govde: yontem === "GET" ? undefined : {} }));
    expect(r.status).toBe(404);
    expect(arka.istekler).toHaveLength(0);
  });

  it("tek hareket ucu backend'e geçer (tür + GUID)", async () => {
    const k = await girisYap();
    const id = "6f1c2a8e-3b4d-4e5f-8a9b-0c1d2e3f4a5b";
    await vekil(istek(`/api/transactions/card/${id}`, k));
    expect(arka.istekler.map((i) => `${i.yontem} ${i.yol}`)).toContain(`GET /transactions/card/${id}`);
  });

  it("listedeki açık uç geçer (/health)", async () => {
    const r = await vekil(istek("/api/health", new Kavanoz()));
    expect(r.status).toBe(200);
    expect(await r.text()).toBe("Healthy");
  });

  it("Origin yoksa ya da yanlışsa durum değiştiren istek 403", async () => {
    const k = await girisYap();
    for (const koken of [null, "https://kotu.example"]) {
      const r = await vekil(istek("/api/sync", k, { yontem: "POST", govde: {}, koken }));
      expect(r.status).toBe(403);
      const g = await kimlikIslemi(istek("/api/auth/otp", new Kavanoz(), { yontem: "POST", govde: { phone: TELEFON }, koken }));
      expect(g.status).toBe(403);
    }
    expect(arka.istekler).toHaveLength(0);
  });
});

describe("token ve bilet tarayıcıya ve loglara çıkmaz", () => {
  it("yanıt gövdelerinde sır yok, çerezler httpOnly, loglarda sır yok", async () => {
    const loglar: string[] = [];
    for (const y of ["log", "info", "warn", "error", "debug"] as const)
      vi.spyOn(console, y).mockImplementation((...a: unknown[]) => void loglar.push(a.map(String).join(" ")));

    const k = new Kavanoz();
    const govdeler: string[] = [];
    const topla = async (r: Response) => {
      govdeler.push(await r.clone().text());
      return r;
    };
    await topla(await kimlik(k, "otp", { phone: "0555 000 00 01" }));
    expect(JSON.parse(govdeler[0]!)).toEqual({
      kodBitis: expect.any(String),
      yenidenGonderim: expect.any(String),
      kodKalanMs: expect.any(Number),
      yenidenMs: expect.any(Number),
      telefon: "+90 555 ••• 00 01",
      sonraki: "/giris/kod",
    });
    const sinama = JSON.parse(arka.istekler.find((i) => i.yol === "/auth/otp")!.govde) as { phone: string };
    expect(sinama.phone).toBe(TELEFON); // BFF normalleştirdi
    await topla(await kimlik(k, "otp/verify", { code: OTP, phone: "+905559999999", challengeId: "istemciden" }));
    expect(JSON.parse(govdeler[1]!)).toEqual({ registered: true, sonraki: "/giris/pin" });
    const dogrula = JSON.parse(arka.istekler.find((i) => i.yol === "/auth/otp/verify")!.govde) as Record<string, string>;
    expect(dogrula.phone).toBe(TELEFON); // istemcinin numarası ve challengeId'si yok sayıldı
    expect(dogrula.challengeId).not.toBe("istemciden");
    const challengeId = dogrula.challengeId!;
    await topla(await kimlik(k, "login", { phone: "+905559999999", pin: PIN, verificationToken: "istemciden-gelen" }));
    const giris = arka.istekler.find((i) => i.yol === "/auth/login")!;
    const gg = JSON.parse(giris.govde);
    expect(gg.phone).toBe(TELEFON);
    expect(gg.verificationToken).toMatch(/^[A-Za-z0-9_-]{43}$/); // BFF çerezden ekledi, istemcininki yok sayıldı
    expect(arka.sirlar.has(gg.verificationToken)).toBe(true);
    expect(gg.platform).toBe("web");
    expect(gg.deviceId).toBe(k.cerezler.get("fc_cihaz"));
    expect(k.cerezler.has("fc_bilet")).toBe(false); // kullanıldı, silindi
    const akisYanitlari = govdeler.length; // /me kullanıcıya kendi numarasını döndürür; numara denetimi akış yanıtlarında

    arka.erisimleriBitir();
    await topla(await getir(k, "/api/me"));
    await topla(await kimlik(k, "unlock", { pin: PIN }));
    await topla(await kimlik(k, "unlock", { pin: "000000" }));
    arka.oturumlariKapat("revoked");
    arka.erisimleriBitir();
    await topla(await getir(k, "/api/me"));

    expect(arka.sirlar.size).toBeGreaterThan(4);
    // Numara ve challengeId de sır: yanıtlarda, loglarda ve çerez değerlerinde (akış çerezi şifreli) açık hâlde yok.
    const hepsi = [...arka.sirlar, TELEFON, TELEFON.slice(3), challengeId];
    const cerezDegerleri = k.satirlar.map((s) => decodeURIComponent(s.split(";")[0]!));
    for (const sir of hepsi) {
      const bakilan = arka.sirlar.has(sir) ? govdeler : govdeler.slice(0, akisYanitlari);
      for (const g of bakilan) expect(g).not.toContain(sir);
      for (const l of loglar) expect(l).not.toContain(sir);
      if (!arka.sirlar.has(sir)) for (const c of cerezDegerleri) expect(c).not.toContain(sir);
    }
    expect(k.satirlar.some((s) => s.startsWith("fc_akis="))).toBe(true);
    const fc = k.satirlar.filter((s) => s.startsWith("fc_"));
    expect(fc.length).toBeGreaterThan(5);
    for (const s of fc) {
      expect(s).toContain("HttpOnly");
      expect(s).toContain("SameSite=Lax");
    }
  });
});
