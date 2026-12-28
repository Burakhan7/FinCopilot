import { createHash, randomBytes } from "node:crypto";
import { type IncomingMessage, type ServerResponse, createServer } from "node:http";
import type { AddressInfo } from "node:net";

/**
 * Sahte .NET API: refresh token döndürme ve yeniden kullanım tespiti SessionIssuer ile aynı (eski token
 * ikinci kez gelirse oturum reuse_detected ile kapanır). Süresi dolmuş access token → 401, code yok
 * (JwtBearer + UseStatusCodePages gibi).
 */
export const TELEFON = "+905550000001";
export const PIN = "135790";
export const OTP = "123456";

interface Oturum {
  id: string;
  rt: string;
  onceki: string | null;
  kapali: string | null;
  cihaz: string;
}

const ozet = (t: string) => createHash("sha256").update(t).digest("hex");
const rastgele = (on: string) => `${on}${randomBytes(24).toString("base64url")}`;

export interface SahteArkaUc {
  adres: string;
  istekler: { yontem: string; yol: string; govde: string }[];
  oturumlar: Map<string, Oturum>;
  /** Verilen bütün token ve bilet değerleri (sızıntı testleri). */
  sirlar: Set<string>;
  gecikme: { yenileme: number; kilitAcma: number; veri: number };
  /** /me 401 + code döndürsün (ör. user_not_found). */
  meKodlu401: boolean;
  /** Bu yollara geçerli access token'la gelen istekte bağlantı yanıtsız kopar (zaman aşımı / ağ kopması). */
  kopar: Set<string>;
  erisimleriBitir(): void;
  oturumlariKapat(neden: string): void;
  sayi(yol: string): number;
  sifirla(): void;
  kapat(): Promise<void>;
}

export async function sahteArkaUcBaslat(): Promise<SahteArkaUc> {
  const oturumlar = new Map<string, Oturum>(); // id → oturum
  const erisimler = new Map<string, { oturum: string; gecerli: boolean }>();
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

  const yeniOturum = (cihaz: string) => {
    for (const o of oturumlar.values()) if (o.cihaz === cihaz && !o.kapali) o.kapali = "relogin";
    const o: Oturum = { id: rastgele("s"), rt: rastgele("rt."), onceki: null, kapali: null, cihaz };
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

  const durum: SahteArkaUc = {
    adres: "",
    istekler,
    oturumlar,
    sirlar,
    gecikme: { yenileme: 0, kilitAcma: 0, veri: 0 },
    meKodlu401: false,
    kopar: new Set(),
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
      durum.gecikme = { yenileme: 0, kilitAcma: 0, veri: 0 };
      durum.meKodlu401 = false;
      durum.kopar.clear();
    },
    kapat: () => new Promise((r) => sunucu.close(() => r())),
  };

  const sunucu = createServer(async (q, r) => {
    let ham = "";
    for await (const p of q) ham += p;
    const yol = q.url ?? "/";
    istekler.push({ yontem: q.method ?? "GET", yol, govde: ham });
    const g = (ham ? JSON.parse(ham) : {}) as Record<string, string>;
    const anahtar = `${q.method} ${yol.split("?")[0]}`;
    if (durum.kopar.has(yol.split("?")[0]!) && kimlik(q)) {
      q.socket.destroy();
      return;
    }

    switch (anahtar) {
      case "GET /health":
        return yaz(r, 200, "Healthy", "text/plain");
      case "POST /auth/otp/verify": {
        if (g.code !== OTP) return problem(r, 400, "invalid_code", "Kod hatalı.");
        const bilet = rastgele("bilet.");
        sirlar.add(bilet);
        return yaz(r, 200, { verificationToken: bilet, expiresAt: new Date(Date.now() + 600_000).toISOString(), registered: true });
      }
      case "POST /auth/login":
      case "POST /auth/register":
        if (g.platform !== "web" || !g.deviceId) return problem(r, 400, "validation", "Cihaz bilgisi eksik.");
        if (g.pin !== PIN) return problem(r, 401, "invalid_credentials", "Telefon ya da PIN hatalı.");
        return yaz(r, 200, tokenVer(yeniOturum(g.deviceId)));
      case "POST /auth/pin/reset": {
        if (!g.verificationToken) return problem(r, 400, "validation", "Bilet yok.");
        for (const o of oturumlar.values()) o.kapali ??= "pin_reset";
        return yaz(r, 200, tokenVer(yeniOturum(g.deviceId ?? "")));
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
        if (g.pin !== PIN) return problem(r, 401, "invalid_pin", "PIN hatalı. 4 deneme hakkın kaldı.");
        return yaz(r, 200, dondur(o));
      }
      case "POST /auth/logout": {
        const o = kimlik(q);
        if (!o) return yaz(r, 401, { status: 401, title: "Unauthorized" }, "application/problem+json");
        o.kapali = "logout";
        return yaz(r, 204);
      }
      case "GET /me": {
        // Gerçek API gibi: kimlik isteğin başında doğrulanır, iş sonra (gecikme işin süresi).
        if (durum.meKodlu401) return problem(r, 401, "user_not_found", "Kullanıcı bulunamadı.");
        const o = kimlik(q);
        if (!o) return yaz(r, 401, { status: 401, title: "Unauthorized" }, "application/problem+json");
        await bekle(durum.gecikme.veri);
        return yaz(r, 200, { phone: TELEFON, fullName: "Deneme Kişi" });
      }
      case "PUT /me/tckn": {
        if (!kimlik(q)) return yaz(r, 401, { status: 401, title: "Unauthorized" }, "application/problem+json");
        if (g.pin !== undefined && g.pin !== PIN) return problem(r, 403, "invalid_pin", "PIN hatalı. 4 deneme hakkın kaldı.");
        return yaz(r, 204);
      }
      default:
        return yaz(r, 200, { ulasilmamaliydi: anahtar });
    }
  });
  await new Promise<void>((r) => sunucu.listen(0, "127.0.0.1", () => r()));
  durum.adres = `http://127.0.0.1:${(sunucu.address() as AddressInfo).port}`;
  return durum;
}
