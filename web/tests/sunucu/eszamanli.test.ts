import { type ChildProcess, spawn } from "node:child_process";
import { createServer } from "node:net";
import { fileURLToPath } from "node:url";
import { afterAll, beforeAll, beforeEach, describe, expect, it } from "vitest";
import { Kavanoz, KOKEN } from "../destek/kavanoz";
import { OTP, PIN, type SahteArkaUc, TELEFON, sahteArkaUcBaslat } from "../destek/sahte-arka-uc";

/**
 * next build + next start: /api/auth/[...islem] ve /api/[...yol] ayrÄ± derlenir. Tek uÃ§uÅŸ durumu globalThis'te
 * paylaÅŸÄ±lmasaydÄ±, kilit aÃ§ma ile yenileme aynÄ± eski token'Ä± gÃ¶nderir ve backend oturumu kapatÄ±rdÄ±.
 */
const KOK = fileURLToPath(new URL("../..", import.meta.url));
/** "start" (varsayÄ±lan, Ã¶nce npm run build) ya da "dev" (route'lar ayrÄ± derlenir). */
const KIP = process.env.SUNUCU_KIP === "dev" ? "dev" : "start";
let arka: SahteArkaUc;
let next: ChildProcess;
let taban = "";
const bekle = (ms: number) => new Promise((r) => setTimeout(r, ms));

async function bosPort(): Promise<number> {
  return new Promise((coz) => {
    const s = createServer();
    s.listen(0, "127.0.0.1", () => {
      const p = (s.address() as { port: number }).port;
      s.close(() => coz(p));
    });
  });
}

async function istek(k: Kavanoz, yol: string, s: { yontem?: string; govde?: unknown } = {}) {
  const yontem = s.yontem ?? "GET";
  const basliklar: Record<string, string> = {};
  const c = k.baslik();
  if (c) basliklar.cookie = c;
  if (yontem !== "GET") basliklar.origin = KOKEN;
  if (s.govde !== undefined) basliklar["content-type"] = "application/json";
  return fetch(taban + yol, { method: yontem, headers: basliklar, body: s.govde === undefined ? undefined : JSON.stringify(s.govde), redirect: "manual" });
}

async function girisYap() {
  const k = new Kavanoz();
  arka.ayar.otpBeklemeMs = 0;
  arka.ayar.otpSaatlik = 1000;
  expect(k.uygula(await istek(k, "/api/auth/otp", { yontem: "POST", govde: { phone: TELEFON } })).status).toBe(200);
  expect(k.uygula(await istek(k, "/api/auth/otp/verify", { yontem: "POST", govde: { code: OTP } })).status).toBe(200);
  const r = k.uygula(await istek(k, "/api/auth/login", { yontem: "POST", govde: { pin: PIN } }));
  expect(r.status).toBe(200);
  arka.istekler.length = 0;
  return k;
}

const reuse = () => [...arka.oturumlar.values()].filter((o) => o.kapali === "reuse_detected").length;
const acik = () => [...arka.oturumlar.values()].filter((o) => !o.kapali).length;

beforeAll(async () => {
  arka = await sahteArkaUcBaslat();
  const port = await bosPort();
  taban = `http://127.0.0.1:${port}`;
  next = spawn(process.execPath, ["node_modules/next/dist/bin/next", KIP, "-p", String(port), "-H", "127.0.0.1"], {
    cwd: KOK,
    env: {
      ...process.env,
      NODE_ENV: KIP === "dev" ? "development" : "production",
      API_BASE_URL: arka.adres,
      WEB_ORIGIN: KOKEN,
      WEB_SESSION_SECRET: "sunucu-testi-gizli-anahtar-otuz-iki-karakterden-uzun",
    },
    stdio: ["ignore", "pipe", "pipe"],
  });
  let cikti = "";
  next.stdout?.on("data", (d) => (cikti += d));
  next.stderr?.on("data", (d) => (cikti += d));
  for (let i = 0; i < 120; i++) {
    try {
      const r = await fetch(`${taban}/api/auth/durum`);
      if (r.ok) return;
    } catch {
      // henÃ¼z aÃ§Ä±lmadÄ±
    }
    await bekle(500);
  }
  throw new Error(`next start aÃ§Ä±lmadÄ± (Ã¶nce npm run build):\n${cikti}`);
});

afterAll(async () => {
  next?.kill();
  await arka?.kapat();
});

beforeEach(() => arka.sifirla());

describe("next start Ã¼zerinde eÅŸzamanlÄ±lÄ±k", () => {
  it("sÃ¼resi dolmuÅŸ access ile 10 eÅŸzamanlÄ± istek â†’ 1 yenileme, 10 baÅŸarÄ±lÄ±", async () => {
    const k = await girisYap();
    arka.erisimleriBitir();
    arka.gecikme.yenileme = 150;
    const y = await Promise.all(Array.from({ length: 10 }, () => istek(k, "/api/me")));
    expect(y.map((r) => r.status)).toEqual(Array(10).fill(200));
    expect(arka.sayi("/auth/refresh")).toBe(1);
    expect(reuse()).toBe(0);
  });

  it("yenileme (vekil dosyasÄ±) + kilit aÃ§ma (auth dosyasÄ±) aynÄ± anda â†’ oturum kapanmaz", async () => {
    const k = await girisYap();
    k.cerezler.delete("fc_at");
    arka.gecikme.yenileme = 300;
    const veriler = Array.from({ length: 9 }, () => istek(k, "/api/me"));
    await bekle(40);
    const ac = istek(k, "/api/auth/unlock", { yontem: "POST", govde: { pin: PIN } });
    const y = await Promise.all([...veriler, ac]);
    expect(y.map((r) => r.status)).toEqual(Array(10).fill(200));
    expect(arka.sayi("/auth/refresh")).toBe(1);
    expect(arka.sayi("/auth/unlock")).toBe(1);
    const gonderilen = arka.istekler.filter((i) => i.yol.startsWith("/auth/")).map((i) => JSON.parse(i.govde).refreshToken);
    expect(new Set(gonderilen).size).toBe(2); // unlock yenilemenin verdiÄŸi yeni token'la
    expect(reuse()).toBe(0);
    expect(acik()).toBe(1);
  });

  it("aynÄ± anda 2 kilit aÃ§ma â†’ oturum kapanmaz", async () => {
    const k = await girisYap();
    arka.gecikme.kilitAcma = 150;
    const y = await Promise.all([1, 2].map(() => istek(k, "/api/auth/unlock", { yontem: "POST", govde: { pin: PIN } })));
    expect(y.map((r) => r.status)).toEqual([200, 200]);
    expect(reuse()).toBe(0);
    expect(acik()).toBe(1);
  });

  it("Ã§Ä±kÄ±ÅŸ (auth dosyasÄ±) sÄ±rasÄ±nda sÃ¼ren istek (vekil dosyasÄ±) â†’ Ã§erez geri gelmez", async () => {
    const k = await girisYap();
    k.cerezler.delete("fc_at");
    arka.gecikme.yenileme = 300;
    const veri = istek(k, "/api/me");
    await bekle(60);
    const cikis = await istek(k, "/api/auth/logout", { yontem: "POST" });
    const v = await veri;
    expect(cikis.status).toBe(204);
    k.uygula(cikis);
    k.uygula(v);
    expect(k.cerezler.has("fc_rt")).toBe(false);
    expect(k.cerezler.has("fc_at")).toBe(false);
    expect(acik()).toBe(0);
  });

  it("listede olmayan ve kodlanmÄ±ÅŸ yollar 404, /stil Ã¼retimde 404", async () => {
    const k = await girisYap();
    for (const [yontem, yol] of [
      ["POST", "/api/olay-dinleme"],
      ["POST", "/api/sistem-olay-dinleme"],
      ["POST", "/api/auth/refresh"],
      ["GET", "/api/me%2f..%2f..%2folay-dinleme"],
      ["GET", "/api/..%2folay-dinleme"],
      ["GET", "/api/hangfire"],
      ["PATCH", "/api/me"],
    ] as const) {
      const r = await istek(k, yol, { yontem, govde: yontem === "GET" ? undefined : {} });
      expect(r.status, `${yontem} ${yol}`).toBe(404);
    }
    // Ã‡ift eÄŸik Ã§izgi: Next vekile ulaÅŸtÄ±rmadan 308 ile tek Ã§izgiye yÃ¶nlendirir; hedef yine aÃ§Ä±k listeden geÃ§er.
    for (const [yol, hedef] of [
      ["/api//olay-dinleme", "/api/olay-dinleme"],
      ["/api//me", "/api/me"],
    ] as const) {
      const r = await istek(k, yol, { yontem: "POST", govde: {} });
      expect(r.status, yol).toBe(308);
      expect(new URL(r.headers.get("location")!, taban).pathname).toBe(hedef);
    }
    expect((await istek(k, "/api/olay-dinleme", { yontem: "POST", govde: {} })).status).toBe(404);
    expect(arka.istekler).toHaveLength(0);
    if (KIP === "start") expect((await fetch(`${taban}/stil`)).status).toBe(404);
  });
});
