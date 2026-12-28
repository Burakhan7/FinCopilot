import { createHash, randomBytes, randomUUID } from "node:crypto";
import { type IncomingMessage, type ServerResponse, createServer } from "node:http";
import type { AddressInfo } from "node:net";
import { kolayPinMi, telefonuNormallestir } from "../../src/lib/kimlikKurallari";

/**
 * Sahte .NET API. Kurallar backend'deki gibi (api/src/FinCopilot.Application/Auth):
 * - refresh token döndürme ve yeniden kullanım tespiti SessionIssuer ile aynı (eski token ikinci kez gelirse oturum
 *   reuse_detected ile kapanır); süresi dolmuş access → 401, code yok (JwtBearer + UseStatusCodePages);
 * - OtpService: kod 3 dk, aynı numaraya 60 sn bekleme (otp_cooldown), saatte 5 (otp_rate_limited), bilet 10 dk ve tek
 *   kullanımlık; Register bileti kayıt kontrolünden önce doğrular ama hata durumunda kaydetmez (bilet yanmaz);
 * - Login: bilinen cihazda bilet gerekmez, yeni cihazda device_verification_required; PinGuard: 5 hatalı → 15 dk kilit
 *   (login ve unlock aynı sayaç), girişte kalan hak söylenmez (invalid_credentials), kilit açmada söylenir.
 */
export const TELEFON = "+905550000001";
export const PIN = "135790";
export const OTP = "123456";
export const AD = "Deneme Kişi";

interface Oturum {
  id: string;
  rt: string;
  onceki: string | null;
  kapali: string | null;
  cihaz: string;
  telefon: string;
}

interface Kullanici {
  pin: string;
  ad: string | null;
  cihazlar: Set<string>;
  hatali: number;
  kilitBitis: number;
}

interface Sinama {
  telefon: string;
  bitis: number;
  olusma: number;
  kullanildi: boolean;
  deneme: number;
}

interface Bilet {
  telefon: string;
  bitis: number;
  kullanildi: boolean;
}

const ozet = (t: string) => createHash("sha256").update(t).digest("hex");
const rastgele = (on: string) => `${on}${randomBytes(24).toString("base64url")}`;

export interface Zorla {
  durum: number;
  code?: string;
  title?: string;
  /** Kaç kez uygulansın (varsayılan: hep). */
  kez?: number;
  /** Yanıt yerine bağlantıyı kopar. */
  kopar?: boolean;
}

export interface SahteArkaUc {
  adres: string;
  istekler: { yontem: string; yol: string; govde: string }[];
  oturumlar: Map<string, Oturum>;
  kullanicilar: Map<string, Kullanici>;
  /** Verilen bütün token ve bilet değerleri (sızıntı testleri). */
  sirlar: Set<string>;
  gecikme: { yenileme: number; kilitAcma: number; veri: number; me: number; giris: number };
  ayar: { otpOmruMs: number; otpBeklemeMs: number; otpSaatlik: number; biletOmruMs: number };
  /** /me 401 + code döndürsün (ör. user_not_found). */
  meKodlu401: boolean;
  /** Bu yollara geçerli access token'la gelen istekte bağlantı yanıtsız kopar (zaman aşımı / ağ kopması). */
  kopar: Set<string>;
  /** Yol → zorla döndürülecek hata (kimlik denetiminden önce). */
  zorla: Map<string, Zorla>;
  kullaniciEkle(telefon: string, pin: string, ad?: string | null, cihaz?: string): void;
  erisimleriBitir(): void;
  oturumlariKapat(neden: string): void;
  sayi(yol: string): number;
  sifirla(): void;
  kapat(): Promise<void>;
}

const VARSAYILAN_AYAR = { otpOmruMs: 3 * 60_000, otpBeklemeMs: 60_000, otpSaatlik: 5, biletOmruMs: 10 * 60_000 };

export async function sahteArkaUcBaslat(port = 0): Promise<SahteArkaUc> {
  const oturumlar = new Map<string, Oturum>(); // id → oturum
  const erisimler = new Map<string, { oturum: string; gecerli: boolean }>();
  const kullanicilar = new Map<string, Kullanici>();
  const sinamalar = new Map<string, Sinama>();
  const biletler = new Map<string, Bilet>();
  const sirlar = new Set<string>();
  const istekler: SahteArkaUc["istekler"] = [];

  const yaz = (r: ServerResponse, durum: number, govde?: unknown, icerik = "application/json; charset=utf-8") => {
    if (govde === undefined) {
      r.writeHead(durum);
      r.end();
      return;
    }
    r.writeHead(durum, { "content-type": icerik });
    r.end(typeof govde === "string" ? govde : JSON.stringify(govde));
  };
  const problem = (r: ServerResponse, durum: number, code: string, title: string) =>
    yaz(r, durum, { status: durum, title, code }, "application/problem+json; charset=utf-8");
  const dogrulama = (r: ServerResponse, alan: string, mesaj: string) =>
    yaz(
      r,
      400,
      { type: "https://tools.ietf.org/html/rfc9110#section-15.5.1", title: "One or more validation errors occurred.", status: 400, errors: { [alan]: [mesaj] } },
      "application/problem+json; charset=utf-8",
    );
  const yetkisiz = (r: ServerResponse) => yaz(r, 401, { status: 401, title: "Unauthorized" }, "application/problem+json");

  const tokenVer = (o: Oturum) => {
    const at = rastgele("eyJsahte.");
    erisimler.set(at, { oturum: o.id, gecerli: true });
    sirlar.add(at);
    sirlar.add(o.rt);
    const simdi = Date.now();
    return {
      accessToken: at,
      accessTokenExpiresAt: new Date(simdi + 15 * 60_000).toISOString(),
      refreshToken: o.rt,
      refreshTokenExpiresAt: new Date(simdi + 30 * 24 * 3600_000).toISOString(),
    };
  };

  const yeniOturum = (cihaz: string, telefon: string) => {
    for (const o of oturumlar.values()) if (o.cihaz === cihaz && !o.kapali) o.kapali = "relogin";
    const o: Oturum = { id: rastgele("s"), rt: rastgele("rt."), onceki: null, kapali: null, cihaz, telefon };
    oturumlar.set(o.id, o);
    return o;
  };

  /** SessionIssuer.ResolveAsync */
  const coz = (rt: string): Oturum | null => {
    const h = ozet(rt);
    const o = [...oturumlar.values()].find((x) => ozet(x.rt) === h);
    if (!o) {
      const eski = [...oturumlar.values()].find((x) => x.onceki === h && !x.kapali);
      if (eski) eski.kapali = "reuse_detected";
      return null;
    }
    return o.kapali ? null : o;
  };
  const dondur = (o: Oturum) => {
    o.onceki = ozet(o.rt);
    o.rt = rastgele("rt.");
    return tokenVer(o);
  };
  const bekle = (ms: number) => (ms > 0 ? new Promise((r) => setTimeout(r, ms)) : Promise.resolve());

  const kimlik = (q: IncomingMessage): Oturum | null => {
    const a = q.headers.authorization?.replace(/^Bearer /, "");
    const e = a ? erisimler.get(a) : undefined;
    if (!e || !e.gecerli) return null;
    const o = oturumlar.get(e.oturum);
    return o && !o.kapali ? o : null;
  };

  /** PinGuard.CheckAsync */
  const pinDene = (k: Kullanici, pin: string): "tamam" | "yanlis" | "kilitli" => {
    const simdi = Date.now();
    if (k.kilitBitis > simdi) return "kilitli";
    if (k.pin !== pin) {
      k.hatali++;
      if (k.hatali >= 5) {
        k.kilitBitis = simdi + 15 * 60_000;
        k.hatali = 0;
        return "kilitli";
      }
      return "yanlis";
    }
    k.hatali = 0;
    k.kilitBitis = 0;
    return "tamam";
  };
  const KILIT = "Çok fazla hatalı PIN. 15 dakika sonra tekrar deneyin ya da PIN'inizi SMS ile sıfırlayın.";

  /** RedeemTicketAsync (kaydetmeden): geçerliyse bileti döndürür, kullanılmış saymak çağıranın işi. */
  const biletBul = (deger: string | undefined, telefon: string): Bilet | null => {
    const b = deger ? biletler.get(deger) : undefined;
    return b && b.telefon === telefon && !b.kullanildi && b.bitis > Date.now() ? b : null;
  };
  const BILET_GECERSIZ = "SMS doğrulamasının süresi dolmuş. Yeni kod isteyin.";

  const durum: SahteArkaUc = {
    adres: "",
    istekler,
    oturumlar,
    kullanicilar,
    sirlar,
    gecikme: { yenileme: 0, kilitAcma: 0, veri: 0, me: 0, giris: 0 },
    ayar: { ...VARSAYILAN_AYAR },
    meKodlu401: false,
    kopar: new Set(),
    zorla: new Map(),
    kullaniciEkle(telefon, pin, ad = AD, cihaz) {
      kullanicilar.set(telefon, { pin, ad, cihazlar: new Set(cihaz ? [cihaz] : []), hatali: 0, kilitBitis: 0 });
    },
    erisimleriBitir() {
      for (const e of erisimler.values()) e.gecerli = false;
    },
    oturumlariKapat(neden) {
      for (const o of oturumlar.values()) o.kapali ??= neden;
    },
    sayi(yol) {
      return istekler.filter((i) => i.yol.split("?")[0] === yol).length;
    },
    sifirla() {
      istekler.length = 0;
      oturumlar.clear();
      erisimler.clear();
      kullanicilar.clear();
      sinamalar.clear();
      biletler.clear();
      durum.kullaniciEkle(TELEFON, PIN);
      durum.gecikme = { yenileme: 0, kilitAcma: 0, veri: 0, me: 0, giris: 0 };
      durum.ayar = { ...VARSAYILAN_AYAR };
      durum.meKodlu401 = false;
      durum.kopar.clear();
      durum.zorla.clear();
    },
    kapat: () => new Promise((r) => sunucu.close(() => r())),
  };
  durum.kullaniciEkle(TELEFON, PIN);

  const sunucu = createServer(async (q, r) => {
    let ham = "";
    for await (const p of q) ham += p;
    const yol = q.url ?? "/";
    const salt = yol.split("?")[0]!;
    istekler.push({ yontem: q.method ?? "GET", yol, govde: ham });
    const g = (ham ? JSON.parse(ham) : {}) as Record<string, string>;
    const anahtar = `${q.method} ${salt}`;
    if (durum.kopar.has(salt) && kimlik(q)) {
      q.socket.destroy();
      return;
    }
    const z = durum.zorla.get(salt);
    if (z && (z.kez === undefined || z.kez > 0)) {
      if (z.kez !== undefined && --z.kez === 0) durum.zorla.delete(salt);
      if (z.kopar) {
        q.socket.destroy();
        return;
      }
      return z.code ? problem(r, z.durum, z.code, z.title ?? z.code) : yaz(r, z.durum, { status: z.durum, title: z.title ?? "Hata" }, "application/problem+json");
    }
    const telefon = telefonuNormallestir(g.phone);

    switch (anahtar) {
      case "GET /health":
        return yaz(r, 200, "Healthy", "text/plain");
      case "POST /auth/otp": {
        if (!telefon) return dogrulama(r, "Phone", "Geçerli bir cep telefonu numarası girin (5XX XXX XX XX).");
        const simdi = Date.now();
        const son = [...sinamalar.values()].filter((s) => s.telefon === telefon && s.olusma > simdi - 3600_000);
        if (son.some((s) => s.olusma > simdi - durum.ayar.otpBeklemeMs))
          return problem(r, 429, "otp_cooldown", "Yeni kod istemeden önce biraz bekleyin.");
        if (son.length >= durum.ayar.otpSaatlik) return problem(r, 429, "otp_rate_limited", "Çok fazla kod istendi. Daha sonra tekrar deneyin.");
        const id = randomUUID();
        sinamalar.set(id, { telefon, olusma: simdi, bitis: simdi + durum.ayar.otpOmruMs, kullanildi: false, deneme: 0 });
        return yaz(r, 200, { challengeId: id, expiresAt: new Date(simdi + durum.ayar.otpOmruMs).toISOString() });
      }
      case "POST /auth/otp/verify": {
        if (!/^\d{6}$/.test(g.code ?? "")) return dogrulama(r, "Code", "Doğrulama kodu 6 haneli olmalı.");
        const s = sinamalar.get(g.challengeId ?? "");
        const gecersiz = () => problem(r, 400, "otp_invalid", "Doğrulama kodu hatalı veya süresi dolmuş.");
        if (!s || s.telefon !== telefon || s.kullanildi || s.bitis <= Date.now() || s.deneme >= 5) return gecersiz();
        if (g.code !== OTP) {
          s.deneme++;
          return gecersiz();
        }
        s.kullanildi = true;
        const bilet = randomBytes(32).toString("base64url");
        const bitis = Date.now() + durum.ayar.biletOmruMs;
        biletler.set(bilet, { telefon: s.telefon, bitis, kullanildi: false });
        sirlar.add(bilet);
        return yaz(r, 200, { verificationToken: bilet, expiresAt: new Date(bitis).toISOString(), registered: kullanicilar.has(s.telefon) });
      }
      case "POST /auth/register": {
        if (!telefon) return dogrulama(r, "Phone", "Geçerli bir cep telefonu numarası girin (5XX XXX XX XX).");
        if (!g.verificationToken) return dogrulama(r, "VerificationToken", "SMS doğrulaması gerekli.");
        if (g.platform !== "web" || !g.deviceId) return dogrulama(r, "DeviceId", "Cihaz bilgisi eksik.");
        if (g.fullName && g.fullName.trim().length < 2) return dogrulama(r, "FullName", "'Full Name' en az 2 karakter olmalı.");
        if (!/^\d{6}$/.test(g.pin ?? "")) return dogrulama(r, "Pin", "PIN 6 haneli rakam olmalı.");
        if (kolayPinMi(g.pin!)) return dogrulama(r, "Pin", "PIN çok kolay tahmin edilebilir (aynı ya da ardışık rakamlar).");
        const b = biletBul(g.verificationToken, telefon);
        if (!b) return problem(r, 400, "verification_invalid", BILET_GECERSIZ);
        if (kullanicilar.has(telefon)) return problem(r, 409, "phone_already_registered", "Bu telefon numarası zaten kayıtlı. Giriş yapın.");
        b.kullanildi = true;
        durum.kullaniciEkle(telefon, g.pin!, g.fullName?.trim() || null, g.deviceId);
        return yaz(r, 200, tokenVer(yeniOturum(g.deviceId, telefon)));
      }
      case "POST /auth/login": {
        await bekle(durum.gecikme.giris);
        if (!telefon) return dogrulama(r, "Phone", "Geçerli bir cep telefonu numarası girin (5XX XXX XX XX).");
        if (g.platform !== "web" || !g.deviceId) return dogrulama(r, "DeviceId", "Cihaz bilgisi eksik.");
        const k = kullanicilar.get(telefon);
        const yanlis = () => problem(r, 401, "invalid_credentials", "Telefon numarası veya PIN hatalı.");
        if (!k) return yanlis();
        const p = pinDene(k, g.pin ?? "");
        if (p === "kilitli") return problem(r, 423, "account_locked", KILIT);
        if (p === "yanlis") return yanlis();
        if (!k.cihazlar.has(g.deviceId)) {
          if (!g.verificationToken) return problem(r, 403, "device_verification_required", "Yeni cihaz: SMS ile doğrulama gerekli.");
          const b = biletBul(g.verificationToken, telefon);
          if (!b) return problem(r, 400, "verification_invalid", BILET_GECERSIZ);
          b.kullanildi = true;
          k.cihazlar.add(g.deviceId);
        }
        return yaz(r, 200, tokenVer(yeniOturum(g.deviceId, telefon)));
      }
      case "POST /auth/pin/reset": {
        if (!telefon) return dogrulama(r, "Phone", "Geçerli bir cep telefonu numarası girin (5XX XXX XX XX).");
        if (!g.verificationToken) return dogrulama(r, "VerificationToken", "'Verification Token' boş olmamalı.");
        if (!/^\d{6}$/.test(g.newPin ?? "")) return dogrulama(r, "NewPin", "PIN 6 haneli rakam olmalı.");
        if (kolayPinMi(g.newPin!)) return dogrulama(r, "NewPin", "PIN çok kolay tahmin edilebilir (aynı ya da ardışık rakamlar).");
        const b = biletBul(g.verificationToken, telefon);
        if (!b) return problem(r, 400, "verification_invalid", BILET_GECERSIZ);
        const k = kullanicilar.get(telefon);
        if (!k) return problem(r, 404, "user_not_found", "Bu numarayla kayıtlı hesap yok.");
        b.kullanildi = true;
        k.pin = g.newPin!;
        k.hatali = 0;
        k.kilitBitis = 0;
        for (const o of oturumlar.values()) if (o.telefon === telefon) o.kapali ??= "pin_reset";
        k.cihazlar.add(g.deviceId ?? "");
        return yaz(r, 200, tokenVer(yeniOturum(g.deviceId ?? "", telefon)));
      }
      case "POST /auth/refresh": {
        await bekle(durum.gecikme.yenileme);
        const o = coz(g.refreshToken ?? "");
        if (!o) return problem(r, 401, "invalid_refresh_token", "Oturumun süresi doldu. Tekrar giriş yapın.");
        return yaz(r, 200, dondur(o));
      }
      case "POST /auth/unlock": {
        await bekle(durum.gecikme.kilitAcma);
        const o = coz(g.refreshToken ?? "");
        if (!o) return problem(r, 401, "invalid_refresh_token", "Oturumun süresi doldu. Tekrar giriş yapın.");
        if (o.cihaz !== g.deviceId) {
          o.kapali = "device_mismatch";
          return problem(r, 401, "invalid_refresh_token", "Oturumun süresi doldu. Tekrar giriş yapın.");
        }
        const k = kullanicilar.get(o.telefon);
        if (k) {
          const p = pinDene(k, g.pin ?? "");
          if (p === "kilitli") return problem(r, 423, "account_locked", KILIT);
          if (p === "yanlis") return problem(r, 401, "invalid_pin", `PIN hatalı. ${5 - k.hatali} deneme hakkın kaldı.`);
        }
        return yaz(r, 200, dondur(o));
      }
      case "POST /auth/logout": {
        const o = kimlik(q);
        if (!o) return yetkisiz(r);
        o.kapali = "logout";
        return yaz(r, 204);
      }
      case "GET /me": {
        // Gerçek API gibi: kimlik isteğin başında doğrulanır, iş sonra (gecikme işin süresi).
        if (durum.meKodlu401) return problem(r, 401, "user_not_found", "Kullanıcı bulunamadı.");
        const o = kimlik(q);
        if (!o) return yetkisiz(r);
        await bekle(durum.gecikme.veri + durum.gecikme.me);
        const k = kullanicilar.get(o.telefon);
        if (!k) return problem(r, 401, "user_not_found", "Kullanıcı bulunamadı.");
        return yaz(r, 200, { id: randomUUID(), phone: o.telefon, fullName: k.ad, hasTckn: false, createdAt: new Date().toISOString() });
      }
      case "PUT /me/tckn": {
        const o = kimlik(q);
        if (!o) return yetkisiz(r);
        const k = kullanicilar.get(o.telefon);
        if (g.pin !== undefined && k && g.pin !== k.pin) return problem(r, 403, "invalid_pin", "PIN hatalı. 4 deneme hakkın kaldı.");
        return yaz(r, 204);
      }
      default:
        return yaz(r, 200, { ulasilmamaliydi: anahtar });
    }
  });
  await new Promise<void>((r, h) => {
    sunucu.once("error", h);
    sunucu.listen(port, "127.0.0.1", () => r());
  });
  durum.adres = `http://127.0.0.1:${(sunucu.address() as AddressInfo).port}`;
  return durum;
}
