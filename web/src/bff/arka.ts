import "server-only";
import { randomUUID } from "node:crypto";
import { ayarlar } from "./ayarlar";
import { kaydet } from "./log";

/** .NET API yanıtı (gövde metin olarak; JSON dışında da olabilir, ör. /health). */
export interface ArkaYanit {
  durum: number;
  govde: string;
  icerik: string | null;
}

export interface Tokenlar {
  erisim: string;
  erisimBitis: number;
  yenileme: string;
  yenilemeBitis: number;
}

/** Token isteğinin sonucu. */
export type Sonuc =
  | { tur: "tamam"; tokenlar: Tokenlar }
  /** Oturum bitti: refresh token geçersiz ya da BFF'de iptal edildi. */
  | { tur: "gecersiz" }
  /** İş kuralı hatası (yanlış PIN, kilitli hesap, doğrulama…): istemciye aynen gider. */
  | { tur: "red"; yanit: ArkaYanit }
  | { tur: "ulasilamadi" };

export async function arkayaGonder(
  yontem: string,
  yol: string,
  s: { govde?: string; erisim?: string; icerik?: string | null; zamanAsimiMs?: number } = {},
): Promise<ArkaYanit | null> {
  const a = ayarlar();
  const basliklar: Record<string, string> = { accept: "application/json", "x-request-id": randomUUID() };
  if (s.icerik) basliklar["content-type"] = s.icerik;
  if (s.erisim) basliklar.authorization = `Bearer ${s.erisim}`;
  try {
    const r = await fetch(a.apiTabani + yol, {
      method: yontem,
      headers: basliklar,
      body: s.govde === undefined || s.govde === "" ? undefined : s.govde,
      redirect: "manual",
      cache: "no-store",
      signal: AbortSignal.timeout(s.zamanAsimiMs ?? a.zamanAsimiMs),
    });
    return { durum: r.status, govde: await r.text(), icerik: r.headers.get("content-type") };
  } catch (e) {
    kaydet("error", "arka_uc_ulasilamadi", { yontem, yol: yol.split("?")[0] ?? "", hata: (e as Error).name });
    return null;
  }
}

/** ProblemDetails gövdesindeki "code" alanı (yoksa null). */
export function kodu(govde: string): string | null {
  if (!govde) return null;
  try {
    const j: unknown = JSON.parse(govde);
    if (j && typeof j === "object" && "code" in j && typeof (j as { code: unknown }).code === "string")
      return (j as { code: string }).code;
  } catch {
    // JSON değil
  }
  return null;
}

/** /auth/refresh, /auth/unlock, /auth/login… : AuthTokens döndüren uçlar. */
export async function tokenIste(yol: string, govde: object): Promise<Sonuc> {
  const r = await arkayaGonder("POST", yol, { govde: JSON.stringify(govde), icerik: "application/json" });
  if (!r) return { tur: "ulasilamadi" };
  if (r.durum === 200) {
    try {
      const j = JSON.parse(r.govde) as {
        accessToken: string;
        accessTokenExpiresAt: string;
        refreshToken: string;
        refreshTokenExpiresAt: string;
      };
      return {
        tur: "tamam",
        tokenlar: {
          erisim: j.accessToken,
          erisimBitis: Date.parse(j.accessTokenExpiresAt),
          yenileme: j.refreshToken,
          yenilemeBitis: Date.parse(j.refreshTokenExpiresAt),
        },
      };
    } catch {
      return { tur: "ulasilamadi" };
    }
  }
  if (r.durum === 401 && kodu(r.govde) === "invalid_refresh_token") return { tur: "gecersiz" };
  if (r.durum >= 500) return { tur: "ulasilamadi" };
  return { tur: "red", yanit: r };
}
