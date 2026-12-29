import { afterAll, afterEach, beforeAll, beforeEach, describe, expect, it, vi } from "vitest";
import { adim, akisCoz, akisSifrele } from "@/bff/akis";
import { ayarlar } from "@/bff/ayarlar";
import { kimlikIslemi } from "@/bff/kimlik";
import { durumuSifirla } from "@/bff/oturum";
import { vekil } from "@/bff/vekil";
import { Kavanoz, istek } from "../destek/kavanoz";
import { AD, OTP, PIN, type SahteArkaUc, TELEFON, sahteArkaUcBaslat } from "../destek/sahte-arka-uc";

let arka: SahteArkaUc;
const YENI = "+905551112233";

beforeAll(async () => {
  arka = await sahteArkaUcBaslat();
  process.env.API_BASE_URL = arka.adres;
});
afterAll(() => arka.kapat());
beforeEach(() => {
  arka.sifirla();
  durumuSifirla();
});
afterEach(() => {
  vi.useRealTimers();
  vi.restoreAllMocks();
});

const kimlik = async (k: Kavanoz, islem: string, govde?: unknown) =>
  k.uygula(await kimlikIslemi(istek(`/api/auth/${islem}`, k, { yontem: "POST", govde: govde ?? {} })));
const json = async (r: Response) => (await r.clone().json()) as Record<string, unknown>;
const akisi = (k: Kavanoz) => akisCoz(k.cerezler.get("fc_akis"), ayarlar().anahtar.akis);

describe("akış çerezi", () => {
  it("şifreli: başka anahtarla, bozulmuş ya da eski biçimde okunmaz", () => {
    const a = ayarlar();
    const deger = akisSifrele({ amac: "giris", telefon: TELEFON, challengeId: "c", kodBitis: 1, gonderim: 1 }, a.anahtar.akis);
    expect(akisCoz(deger, a.anahtar.akis)?.telefon).toBe(TELEFON);
    expect(akisCoz(deger, a.anahtar.etkinlik)).toBeNull();
    expect(akisCoz(deger, Buffer.from(process.env.WEB_SESSION_SECRET!).subarray(0, 32))).toBeNull();
    const bozuk = Buffer.from(deger, "base64url");
    bozuk[bozuk.length - 1]! ^= 1;
    expect(akisCoz(bozuk.toString("base64url"), a.anahtar.akis)).toBeNull();
    expect(akisCoz("abc", a.anahtar.akis)).toBeNull();
    expect(Buffer.from(deger, "base64url").toString("latin1")).not.toContain("5550000001");
  });

  it("etkinlik ve akış anahtarları WEB_SESSION_SECRET'tan farklı ve birbirinden ayrı", () => {
    const a = ayarlar();
    const ham = Buffer.from(process.env.WEB_SESSION_SECRET!);
    expect(a.anahtar.etkinlik.equals(a.anahtar.akis)).toBe(false);
    expect(a.anahtar.etkinlik.equals(ham.subarray(0, 32))).toBe(false);
    expect(a.anahtar.akis).toHaveLength(32);
  });

  it("adım: kod süresi dolunca telefon (neden kod), bilet yoksa ya da dolduysa telefon (neden bilet)", () => {
    const t = 1_000_000;
    const a = { amac: "giris" as const, telefon: TELEFON, challengeId: "c", kodBitis: t + 1, gonderim: t };
    expect(adim(null, false, t)).toEqual({ adim: "telefon", neden: null });
    expect(adim(a, false, t)).toEqual({ adim: "kod", neden: null });
    expect(adim(a, false, t + 1)).toEqual({ adim: "telefon", neden: "kod" });
    const d = { ...a, dogrulama: { kayitli: true, biletBitis: t + 10 } };
    expect(adim(d, true, t)).toEqual({ adim: "pin", neden: null });
    expect(adim({ ...d, dogrulama: { kayitli: false, biletBitis: t + 10 } }, true, t).adim).toBe("kayit");
    expect(adim(d, false, t)).toEqual({ adim: "telefon", neden: "bilet" });
    expect(adim(d, true, t + 10)).toEqual({ adim: "telefon", neden: "bilet" });
    expect(adim({ ...d, amac: "sifirla" }, true, t).adim).toBe("yeni-pin");
    expect(adim({ ...d, amac: "sifirla", dogrulama: { kayitli: false, biletBitis: t + 10 } }, true, t).adim).toBe("kayit");
  });
});

describe("kayıt ve giriş akışı", () => {
  it("kayıtlı olmayan numara: kod → kayıt; ilk ad çereze, akış ve bilet silinir", async () => {
    const k = new Kavanoz();
    expect((await kimlik(k, "otp", { phone: "555 111 22 33" })).status).toBe(200);
    expect(akisi(k)?.telefon).toBe(YENI);
    const v = await kimlik(k, "otp/verify", { code: OTP });
    expect(await json(v)).toEqual({ registered: false, sonraki: "/giris/kayit" });
    expect(k.cerezler.has("fc_bilet")).toBe(true);
    const r = await kimlik(k, "register", { fullName: "  Test Kullanıcı Bir ", pin: "482915" });
    expect(r.status).toBe(200);
    expect(k.cerezler.get("fc_ad")).toBe("Test");
    expect(k.cerezler.has("fc_akis")).toBe(false);
    expect(k.cerezler.has("fc_bilet")).toBe(false);
    expect(arka.kullanicilar.get(YENI)?.ad).toBe("Test Kullanıcı Bir");
    expect(arka.sayi("/me")).toBe(0); // kayıtta ad gövdeden
  });

  it("giriş: ad /me'den kısa zaman aşımıyla; /me yavaşsa giriş yine başarılı, ad çerezi boş", async () => {
    const k = new Kavanoz();
    await kimlik(k, "otp", { phone: TELEFON });
    await kimlik(k, "otp/verify", { code: OTP });
    arka.gecikme.me = 3_000;
    const bas = Date.now();
    const r = await kimlik(k, "login", { pin: PIN });
    expect(r.status).toBe(200);
    expect(Date.now() - bas).toBeLessThan(2_800);
    expect(k.cerezler.has("fc_rt")).toBe(true);
    expect(k.cerezler.has("fc_ad")).toBe(false);

    const k2 = new Kavanoz();
    arka.gecikme.me = 0;
    arka.ayar.otpBeklemeMs = 0;
    await kimlik(k2, "otp", { phone: TELEFON });
    await kimlik(k2, "otp/verify", { code: OTP });
    expect((await kimlik(k2, "login", { pin: PIN })).status).toBe(200);
    expect(k2.cerezler.get("fc_ad")).toBe(AD.split(" ")[0]);
  }, 10_000);

  it("/me hata verirse de giriş başarılı", async () => {
    const k = new Kavanoz();
    await kimlik(k, "otp", { phone: TELEFON });
    await kimlik(k, "otp/verify", { code: OTP });
    arka.zorla.set("/me", { durum: 500 });
    expect((await kimlik(k, "login", { pin: PIN })).status).toBe(200);
    expect(k.cerezler.has("fc_ad")).toBe(false);
  });

  it("phone_already_registered: akış kayıtlı olur, aynı biletle girişe geçilir", async () => {
    const k = new Kavanoz();
    await kimlik(k, "otp", { phone: YENI });
    await kimlik(k, "otp/verify", { code: OTP });
    arka.kullaniciEkle(YENI, "482915", "Başka Sekme"); // bu arada başka sekmede kayıt oldu
    const r = await kimlik(k, "register", { fullName: "Test Kullanıcı", pin: "482915" });
    expect(r.status).toBe(409);
    expect((await json(r)).code).toBe("phone_already_registered");
    expect(akisi(k)?.dogrulama?.kayitli).toBe(true);
    expect((await kimlik(k, "login", { pin: "482915" })).status).toBe(200);
  });

  it("PIN sıfırlamada kayıtsız numara: user_not_found → akış kayda döner, aynı biletle kayıt olunur", async () => {
    const k = new Kavanoz();
    await kimlik(k, "otp", { phone: YENI, amac: "sifirla" });
    const v = await kimlik(k, "otp/verify", { code: OTP });
    expect(await json(v)).toEqual({ registered: false, sonraki: "/giris/kayit" });
    const r = await kimlik(k, "pin/reset", { newPin: "482915" });
    expect(r.status).toBe(404);
    expect((await json(r)).code).toBe("user_not_found");
    expect((await kimlik(k, "register", { fullName: "Test Kullanıcı", pin: "482915" })).status).toBe(200);
  });

  it("akış yoksa, bozuksa ya da bilet yoksa flow_expired; istemcinin numarası kullanılmaz", async () => {
    for (const islem of ["otp/verify", "register", "login", "pin/reset"]) {
      const r = await kimlik(new Kavanoz(), islem, { phone: TELEFON, code: OTP, pin: PIN, newPin: "482915", fullName: "Ab" });
      expect(r.status, islem).toBe(400);
      expect((await json(r)).code, islem).toBe("flow_expired");
    }
    const k = new Kavanoz();
    await kimlik(k, "otp", { phone: TELEFON });
    await kimlik(k, "otp/verify", { code: OTP });
    k.cerezler.delete("fc_bilet");
    expect((await json(await kimlik(k, "login", { pin: PIN }))).code).toBe("flow_expired");
    k.cerezler.set("fc_akis", "bozuk");
    expect((await json(await kimlik(k, "otp/verify", { code: OTP }))).code).toBe("flow_expired");
    expect(arka.sayi("/auth/login")).toBe(0);
    expect(arka.sayi("/auth/register")).toBe(0);
    expect(arka.sayi("/auth/pin/reset")).toBe(0);
  });

  it("yeniden gönderim numarasız (akıştan); 60 sn içinde otp_cooldown, saatte 5'ten fazlası otp_rate_limited", async () => {
    vi.useFakeTimers({ toFake: ["Date"] });
    const t0 = Date.now();
    const k = new Kavanoz();
    const ilk = await kimlik(k, "otp", { phone: TELEFON });
    const j = await json(ilk);
    expect(Date.parse(j.yenidenGonderim as string) - t0).toBe(60_000);
    expect(Date.parse(j.kodBitis as string) - t0).toBe(180_000);
    expect(j).toMatchObject({ kodKalanMs: 180_000, yenidenMs: 60_000 });
    const erken = await kimlik(k, "otp", {});
    expect(erken.status).toBe(429);
    expect((await json(erken)).code).toBe("otp_cooldown");
    for (let i = 1; i < 5; i++) {
      vi.setSystemTime(t0 + i * 61_000);
      expect((await kimlik(k, "otp", {})).status, String(i)).toBe(200);
    }
    vi.setSystemTime(t0 + 6 * 61_000);
    const fazla = await kimlik(k, "otp", {});
    expect((await json(fazla)).code).toBe("otp_rate_limited");
    const govdeler = arka.istekler.filter((i) => i.yol === "/auth/otp").map((i) => JSON.parse(i.govde).phone);
    expect(new Set(govdeler)).toEqual(new Set([TELEFON]));
    expect((await kimlik(new Kavanoz(), "otp", {})).status).toBe(400); // akışsız yeniden gönderim yok
  });

  it("süresi dolmuş kod: backend otp_invalid; akış adımı telefon (neden kod)", async () => {
    vi.useFakeTimers({ toFake: ["Date"] });
    const k = new Kavanoz();
    await kimlik(k, "otp", { phone: TELEFON });
    vi.setSystemTime(Date.now() + 181_000);
    const r = await kimlik(k, "otp/verify", { code: OTP });
    expect((await json(r)).code).toBe("otp_invalid");
    expect(adim(akisi(k), false, Date.now())).toEqual({ adim: "telefon", neden: "kod" });
  });

  it("yeni cihaz bilet olmadan: device_verification_required (BFF bileti akıştan ekler; çerez silinirse flow_expired)", async () => {
    // BFF bileti her zaman ekler; backend'in bu kodu ancak bilet gönderilmezse vermesi beklenir. Kod ekranı doğru
    // adıma (telefon, neden cihaz) götürür; burada yalnız kodun geçtiğini doğruluyoruz.
    const k = new Kavanoz();
    await kimlik(k, "otp", { phone: TELEFON });
    await kimlik(k, "otp/verify", { code: OTP });
    arka.zorla.set("/auth/login", { durum: 403, code: "device_verification_required", title: "Yeni cihaz: SMS ile doğrulama gerekli.", kez: 1 });
    const r = await kimlik(k, "login", { pin: PIN });
    expect(r.status).toBe(403);
    expect((await json(r)).code).toBe("device_verification_required");
  });

  it("bilinen cihazda giriş bileti yakmaz; 5 hatalı PIN → account_locked (423, backend kodu)", async () => {
    const k = new Kavanoz();
    await kimlik(k, "otp", { phone: TELEFON });
    await kimlik(k, "otp/verify", { code: OTP });
    const kodlar: unknown[] = [];
    for (let i = 0; i < 5; i++) kodlar.push((await json(await kimlik(k, "login", { pin: "000000" }))).code);
    expect(kodlar).toEqual(["invalid_credentials", "invalid_credentials", "invalid_credentials", "invalid_credentials", "account_locked"]);
    const r = await kimlik(k, "login", { pin: PIN });
    expect(r.status).toBe(423);
    expect((await json(r)).code).toBe("account_locked");
    expect(k.cerezler.has("fc_akis")).toBe(true); // akış sürer: PIN sıfırlamaya geçilebilir
  });
});

describe("dönüş adresi ve aynı numaraya tekrar", () => {
  it("dönüş akışta saklanır; girişte hedef, kayıtta banka bağlama; dış adres kabul edilmez", async () => {
    const k = new Kavanoz();
    await kimlik(k, "otp", { phone: TELEFON, donus: "/kartlar" });
    await kimlik(k, "otp/verify", { code: OTP });
    expect(await json(await kimlik(k, "login", { pin: PIN }))).toEqual({ ok: true, hedef: "/kartlar" });

    const k2 = new Kavanoz();
    await kimlik(k2, "otp", { phone: YENI, donus: "//kotu.example" });
    expect(akisi(k2)?.donus).toBeUndefined();
    await kimlik(k2, "otp/verify", { code: OTP });
    expect(await json(await kimlik(k2, "register", { fullName: "Test Kullanıcı", pin: "482915" }))).toEqual({ ok: true, hedef: "/banka?ilk=1" });
  });

  it("kilit açmada hedef istemcinin dönüşü, yalnız kendi yolumuzsa", async () => {
    const k = new Kavanoz();
    await kimlik(k, "otp", { phone: TELEFON });
    await kimlik(k, "otp/verify", { code: OTP });
    await kimlik(k, "login", { pin: PIN });
    expect((await json(await kimlik(k, "unlock", { pin: PIN, donus: "/plan" }))).hedef).toBe("/plan");
    expect((await json(await kimlik(k, "unlock", { pin: PIN, donus: "/\\kotu.example" }))).hedef).toBe("/");
  });

  it("60 sn içinde aynı numara: yeni SMS yok, gönderilmiş kod geçerli; başka numara bekleme hatası alır", async () => {
    const k = new Kavanoz();
    await kimlik(k, "otp", { phone: TELEFON });
    const ikinci = await kimlik(k, "otp", { phone: "0555 000 00 01" });
    expect(ikinci.status).toBe(200);
    expect(arka.sayi("/auth/otp")).toBe(1);
    expect((await kimlik(k, "otp/verify", { code: OTP })).status).toBe(200);
    // Doğrulanmış akışta aynı numara: yeni kod istenir (backend bekleme süresi uygular).
    const ucuncu = await kimlik(k, "otp", { phone: TELEFON });
    expect((await json(ucuncu)).code).toBe("otp_cooldown");
  });
});

describe("durum, temizle, çıkış", () => {
  async function girisYap() {
    const k = new Kavanoz();
    arka.ayar.otpBeklemeMs = 0;
    await kimlik(k, "otp", { phone: TELEFON });
    await kimlik(k, "otp/verify", { code: OTP });
    expect((await kimlik(k, "login", { pin: PIN })).status).toBe(200);
    return k;
  }
  const durum = async (k: Kavanoz) => json(await kimlikIslemi(istek("/api/auth/durum", k)));

  it("durum kilide kalan süreyi verir", async () => {
    vi.useFakeTimers({ toFake: ["Date"] });
    const k = await girisYap();
    expect(await durum(k)).toEqual({ oturum: true, kilitli: false, kalanMs: 300_000 });
    vi.setSystemTime(Date.now() + 120_000);
    expect(await durum(k)).toEqual({ oturum: true, kilitli: false, kalanMs: 180_000 });
    vi.setSystemTime(Date.now() + 181_000);
    expect(await durum(k)).toEqual({ oturum: true, kilitli: true, kalanMs: 0 });
    expect(await durum(new Kavanoz())).toEqual({ oturum: false, kilitli: false, kalanMs: 0 });
  });

  it("temizle: BFF'de iptal edilmiş zincirin çerezlerini siler, geçerli oturuma dokunmaz", async () => {
    const k = await girisYap();
    const eski = k.kopya();
    await kimlik(k, "temizle");
    expect(k.cerezler.has("fc_rt")).toBe(true);
    // Çıkışın yanıtı kayboldu (çerezler silinemedi): eski kopya döngüye girmesin.
    await kimlik(k.kopya(), "logout");
    expect(eski.cerezler.has("fc_rt")).toBe(true);
    await kimlik(eski, "temizle");
    expect(eski.cerezler.has("fc_rt")).toBe(false);
    expect(eski.cerezler.has("fc_ad")).toBe(false);
  });

  it("çıkış ad ve akış çerezlerini de siler; sonra aynı yoldan giriş", async () => {
    const k = await girisYap();
    expect(k.cerezler.has("fc_ad")).toBe(true);
    await kimlik(k, "otp", { phone: TELEFON }); // yarım kalmış sıfırlama gibi
    await kimlik(k, "logout");
    expect([...k.cerezler.keys()].filter((c) => c !== "fc_cihaz")).toEqual([]);
    await kimlik(k, "otp", { phone: TELEFON });
    await kimlik(k, "otp/verify", { code: OTP });
    expect((await kimlik(k, "login", { pin: PIN })).status).toBe(200);
    expect((await vekil(istek("/api/me", k))).status).toBe(200);
  });

  it("vekilden gelen user_not_found (silinmiş kullanıcı) oturumu temizler", async () => {
    const k = await girisYap();
    arka.kullanicilar.delete(TELEFON);
    const r = k.uygula(await vekil(istek("/api/me", k)));
    expect(r.status).toBe(401);
    expect((await json(r)).code).toBe("user_not_found");
    expect(k.cerezler.has("fc_rt")).toBe(false);
  });
});
