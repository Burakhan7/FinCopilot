import "server-only";
import { hkdfSync, randomBytes } from "node:crypto";

/** BFF ayarları; istek anında okunur (testler ve `next start` ortamı değiştirebilsin). */
export interface Ayarlar {
  /** .NET API kökü, sonda eğik çizgi yok. */
  apiTabani: string;
  /** Durum değiştiren isteklerde kabul edilen Origin değerleri. */
  kokenler: string[];
  /**
   * WEB_SESSION_SECRET'tan HKDF-SHA256 ile amaca göre türetilen anahtarlar; ana gizli hiçbir yerde doğrudan kullanılmaz.
   * etkinlik: kilit çerezinin HMAC'i. akis: giriş akışı çerezinin AES-256-GCM şifrelemesi. riza: bekleyen banka
   * bağlantısı çerezi, gkd: bankadan dönüş parametreleri çerezi (banka.ts; ikisi de AES-256-GCM).
   */
  anahtar: Anahtarlar;
  /** Bu kadar işlem yapılmazsa kilitlenir. */
  kilitMs: number;
  /** Çerezlerde Secure. */
  guvenli: boolean;
  /** .NET API'ye istek zaman aşımı. */
  zamanAsimiMs: number;
}

const g = globalThis as typeof globalThis & { __fincopilotGeciciGizli?: Buffer };

export interface Anahtarlar {
  etkinlik: Buffer;
  akis: Buffer;
  riza: Buffer;
  gkd: Buffer;
}

const turetilen = new Map<string, Anahtarlar>();

/** Amaç etiketi farklı her anahtar bağımsızdır; biri sızsa diğeri çıkarılamaz. */
function turet(gizli: Buffer): Anahtarlar {
  const k = gizli.toString("base64");
  let t = turetilen.get(k);
  if (!t) {
    const tur = (amac: string) => Buffer.from(hkdfSync("sha256", gizli, "fincopilot-web", `fincopilot/${amac}/v1`, 32));
    t = { etkinlik: tur("etkinlik"), akis: tur("akis"), riza: tur("riza"), gkd: tur("gkd-donus") };
    turetilen.set(k, t);
  }
  return t;
}

export function ayarlar(): Ayarlar {
  const uretim = process.env.NODE_ENV === "production";
  const metin = process.env.WEB_SESSION_SECRET ?? "";
  let gizli: Buffer;
  if (metin.length >= 32) gizli = Buffer.from(metin, "utf8");
  else if (uretim) throw new Error("WEB_SESSION_SECRET en az 32 karakter olmalı.");
  // Geliştirme: süreç başına rastgele (sunucu yeniden başlayınca kilit açılması istenir).
  else gizli = g.__fincopilotGeciciGizli ??= randomBytes(32);

  const dakika = Number(process.env.WEB_LOCK_MINUTES ?? "5");
  return {
    apiTabani: (process.env.API_BASE_URL ?? "http://localhost:8080").replace(/\/+$/, ""),
    kokenler: (process.env.WEB_ORIGIN ?? "http://localhost:3000")
      .split(",")
      .map((k) => k.trim())
      .filter(Boolean),
    anahtar: turet(gizli),
    kilitMs: (Number.isFinite(dakika) && dakika > 0 ? dakika : 5) * 60_000,
    guvenli: uretim,
    zamanAsimiMs: 30_000,
  };
}
