import { type ChildProcess, spawn } from "node:child_process";
import { createServer } from "node:net";
import { fileURLToPath } from "node:url";
import { KOKEN, type Kavanoz } from "./kavanoz";
import { OTP, PIN, type SahteArkaUc, TELEFON } from "./sahte-arka-uc";

/** next start (ya da SUNUCU_KIP=dev ile next dev) sahte backend'e bağlı, boş bir portta. */
const KOK = fileURLToPath(new URL("../..", import.meta.url));
const KIP = process.env.SUNUCU_KIP === "dev" ? "dev" : "start";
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

export interface Sunucu {
  taban: string;
  kapat(): void;
  istek(k: Kavanoz, yol: string, s?: { yontem?: string; govde?: unknown; baslik?: Record<string, string> }): Promise<Response>;
  girisYap(k: Kavanoz): Promise<void>;
  /** Sunucunun şimdiye kadarki stdout + stderr çıktısı. */
  cikti(): string;
}

export async function sunucuBaslat(arka: SahteArkaUc): Promise<Sunucu> {
  const port = await bosPort();
  const taban = `http://127.0.0.1:${port}`;
  const next: ChildProcess = spawn(process.execPath, ["node_modules/next/dist/bin/next", KIP, "-p", String(port), "-H", "127.0.0.1"], {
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

  const istek: Sunucu["istek"] = async (k, yol, s = {}) => {
    const yontem = s.yontem ?? "GET";
    const basliklar: Record<string, string> = { ...(s.baslik ?? {}) };
    const c = k.baslik();
    if (c) basliklar.cookie = c;
    if (yontem !== "GET") basliklar.origin = KOKEN;
    if (s.govde !== undefined) basliklar["content-type"] = "application/json";
    return k.uygula(
      await fetch(taban + yol, {
        method: yontem,
        headers: basliklar,
        body: s.govde === undefined ? undefined : JSON.stringify(s.govde),
        redirect: "manual",
      }),
    );
  };

  for (let i = 0; i < 120; i++) {
    try {
      const r = await fetch(`${taban}/api/auth/durum`);
      if (r.ok)
        return {
          taban,
          kapat: () => next.kill(),
          istek,
          cikti: () => cikti,
          async girisYap(k) {
            arka.ayar.otpBeklemeMs = 0;
            arka.ayar.otpSaatlik = 1000;
            for (const [islem, govde] of [
              ["otp", { phone: TELEFON }],
              ["otp/verify", { code: OTP }],
              ["login", { pin: PIN }],
            ] as const) {
              const r = await istek(k, `/api/auth/${islem}`, { yontem: "POST", govde });
              if (r.status !== 200) throw new Error(`${islem}: ${r.status} ${await r.text()}`);
            }
          },
        };
    } catch {
      // henüz açılmadı
    }
    await bekle(500);
  }
  next.kill();
  throw new Error(`next ${KIP} açılmadı (önce npm run build):\n${cikti}`);
}
