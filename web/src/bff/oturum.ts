import "server-only";
import { createHash } from "node:crypto";
import { type Sonuc, type Tokenlar, tokenIste } from "./arka";
import { kaydet } from "./log";

/**
 * Tek uçuşlu token döndürme (plan §4).
 *
 * Backend refresh token'ı her kullanımda değiştirir; eski token ikinci kez gelirse oturumu kapatır
 * (SessionIssuer.ResolveAsync, reuse_detected). Bu yüzden aynı oturum için /auth/refresh ve /auth/unlock tek
 * sıradadır:
 *  - ucan: token özeti → süren işlem. Aynı token için ikinci işlem başlamaz, sonucu bekler.
 *  - donen: eski token özeti → yeni token'lar (30 sn). Eski çerezle gecikmiş gelen istek backend'e gitmez.
 *  - iptal: çıkış / yeniden giriş / PIN sıfırlamada zincir iptal edilir; süren istekler artık çerez yazamaz.
 *  - olu: backend'in reddettiği refresh token (invalid_refresh_token). Sayfa kapısı oturum saymaz; silme yanıtı
 *    tarayıcıya ulaşmasa da giriş ↔ uygulama döngüsü olmaz.
 *
 * Durum globalThis üzerinde: /api/auth/[...islem] ve /api/[...yol] ayrı derlenir, modül değişkeni iki kopya
 * olabilir. Tek süreç içindir (README: sınırlar).
 */
export const KAYIT_MS = 30_000;
const IPTAL_MS = 10 * 60_000;

interface Kayit {
  tokenlar: Tokenlar;
  bitis: number;
}

interface Durum {
  ucan: Map<string, Promise<Sonuc>>;
  donen: Map<string, Kayit>;
  iptal: Map<string, number>;
  olu: Map<string, number>;
}

const g = globalThis as typeof globalThis & { __fincopilotOturum?: Durum };

function durum(): Durum {
  return (g.__fincopilotOturum ??= { ucan: new Map(), donen: new Map(), iptal: new Map(), olu: new Map() });
}

/** Yalnız testler için. */
export function durumuSifirla() {
  g.__fincopilotOturum = { ucan: new Map(), donen: new Map(), iptal: new Map(), olu: new Map() };
}

export const ozet = (token: string) => createHash("sha256").update(token).digest("base64url");

function temizle(d: Durum, simdi: number) {
  for (const [k, v] of d.donen) if (v.bitis <= simdi) d.donen.delete(k);
  for (const [k, v] of d.iptal) if (v <= simdi) d.iptal.delete(k);
  for (const [k, v] of d.olu) if (v + IPTAL_MS <= simdi) d.olu.delete(k);
}

/** Backend bu refresh token'ı reddetti. */
export function oluIsaretle(rt: string) {
  const d = durum();
  if (!d.olu.has(ozet(rt))) d.olu.set(ozet(rt), Date.now());
}

/** Backend'in reddettiği token mı; `icindeMs` verilirse yalnız son o kadar sürede işaretlendiyse. */
export function oluMu(rt: string, icindeMs = IPTAL_MS): boolean {
  const d = durum();
  temizle(d, Date.now());
  const t = d.olu.get(ozet(rt));
  return t !== undefined && Date.now() - t < icindeMs;
}

/** rt ve 30 sn kayıtlarındaki halefleri: [rt, rt', rt'', …]. */
function zincir(d: Durum, rt: string): string[] {
  const z = [rt];
  for (let i = 0; i < 20; i++) {
    const k = d.donen.get(ozet(z[z.length - 1]!));
    if (!k) break;
    z.push(k.tokenlar.yenileme);
  }
  return z;
}

export function iptalMi(rt: string): boolean {
  const d = durum();
  temizle(d, Date.now());
  return zincir(d, rt).some((r) => d.iptal.has(ozet(r)));
}

/** Zincirin en güncel token'ları (kayıt yoksa null). Kilitliyken kullanılmaz: çağıran kilidi önce denetler. */
export function enGuncel(rt: string): Tokenlar | null {
  const d = durum();
  temizle(d, Date.now());
  const z = zincir(d, rt);
  if (z.length < 2) return null;
  return d.donen.get(ozet(z[z.length - 2]!))!.tokenlar;
}

async function ucur(d: Durum, rt: string, is: () => Promise<Sonuc>): Promise<Sonuc> {
  const h = ozet(rt);
  // get → set arasında await yok: aynı token için iki işlem başlayamaz.
  const p = (async () => {
    const s = await is();
    if (s.tur === "tamam") {
      d.donen.set(h, { tokenlar: s.tokenlar, bitis: Date.now() + KAYIT_MS });
      if (d.iptal.has(h)) d.iptal.set(ozet(s.tokenlar.yenileme), Date.now() + IPTAL_MS);
    }
    return s;
  })().finally(() => d.ucan.delete(h));
  d.ucan.set(h, p);
  const s = await p;
  if (s.tur === "tamam" && iptalMi(rt)) return { tur: "gecersiz" };
  return s;
}

/** Access token yenileme: süren işlem ya da 30 sn kaydı varsa backend'e gitmez. */
export async function yenile(rt: string): Promise<Sonuc> {
  const d = durum();
  for (let tur = 0; tur < 6; tur++) {
    temizle(d, Date.now());
    if (iptalMi(rt)) return { tur: "gecersiz" };
    const z = zincir(d, rt);
    if (z.length > 1) return { tur: "tamam", tokenlar: d.donen.get(ozet(z[z.length - 2]!))!.tokenlar };
    const u = d.ucan.get(ozet(rt));
    if (u) {
      const s = await u;
      if (s.tur === "tamam") continue; // kayıt oluştu, bir sonraki turda döner
      if (s.tur === "gecersiz" || s.tur === "ulasilamadi") return s;
      continue; // kilit açma reddedildi (yanlış PIN): token değişmedi, kendi yenilememiz
    }
    const s = await ucur(d, rt, () => tokenIste("/auth/refresh", { refreshToken: rt }));
    if (s.tur === "gecersiz") kaydet("warn", "yenileme_reddedildi");
    if (s.tur === "red") return { tur: "ulasilamadi" };
    return s;
  }
  return { tur: "ulasilamadi" };
}

/**
 * Kilit açma: kayıttan PIN'siz yanıt vermez, PIN'i her zaman backend doğrular. Süren bir yenileme ya da
 * kilit açma varsa onu bekler, sonra zincirin en yeni token'ıyla gider (eski token ikinci kez gönderilmez).
 */
export async function kilidiAc(rt: string, pin: string, cihaz: string): Promise<Sonuc> {
  const d = durum();
  for (let tur = 0; tur < 6; tur++) {
    temizle(d, Date.now());
    if (iptalMi(rt)) return { tur: "gecersiz" };
    const z = zincir(d, rt);
    const son = z[z.length - 1]!;
    const u = d.ucan.get(ozet(son));
    if (u) {
      await u;
      continue;
    }
    return ucur(d, son, () => tokenIste("/auth/unlock", { refreshToken: son, pin, deviceId: cihaz }));
  }
  return { tur: "ulasilamadi" };
}

/** Süren işlem bitene kadar bekler, sonra zincirin en yeni token'ları (çıkışta backend'e access için). */
export async function bekleVeGuncel(rt: string): Promise<{ rt: string; tokenlar: Tokenlar | null }> {
  const d = durum();
  for (let tur = 0; tur < 6; tur++) {
    const z = zincir(d, rt);
    const son = z[z.length - 1]!;
    const u = d.ucan.get(ozet(son));
    if (!u) return { rt: son, tokenlar: z.length > 1 ? d.donen.get(ozet(z[z.length - 2]!))!.tokenlar : null };
    await u;
  }
  return { rt, tokenlar: null };
}

/**
 * Zinciri iptal eder (çıkış, yeniden giriş, PIN sıfırlama): 30 sn kayıtları hemen silinir, zincirdeki hiçbir
 * token BFF'de bir daha kullanılmaz, süren istekler çerez yazamaz.
 */
export function iptalEt(rt: string) {
  const d = durum();
  const z = zincir(d, rt);
  const bitis = Date.now() + IPTAL_MS;
  for (const r of z) {
    d.iptal.set(ozet(r), bitis);
    d.donen.delete(ozet(r));
  }
}
