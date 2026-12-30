import type { components } from "./api/sema";

/** Backend'in hata gövdeleri; tipler api/openapi.json'dan üretilir (elle yazılmaz). */
export type ProblemDetails = components["schemas"]["ProblemDetails"];
export type ValidationProblemDetails = components["schemas"]["ValidationProblemDetails"];

/** BFF'nin kendi ürettiği kodlar (backend'de yok; gövde yine ProblemDetails biçiminde, src/bff/yanit.ts). */
export type BffKodu =
  | "session_expired"
  | "locked"
  | "backend_unavailable"
  | "not_found"
  | "origin_rejected"
  | "invalid_body"
  | "verification_required"
  | "flow_expired"
  | "bank_flow_missing";

/** İstemcinin koyduğu kodlar: doğrulama hatası (errors) ve ağ hatası. */
export type IstemciKodu = "validation" | "network";

/**
 * API hatası tek tip: backend ProblemDetails (code ile ya da code'suz), doğrulama hatası (errors) ve BFF'nin kendi hataları
 * aynı biçimde. Backend'in iş kuralı kodları (invalid_pin, account_locked…) OpenAPI'de sabit liste değil; string olarak gelir.
 */
export interface ApiHatasi {
  durum: number;
  /** ProblemDetails.code; doğrulama hatasında "validation", ağ hatasında "network"; code'suz hatada (yetki, bulunamadı) null. */
  kod: BffKodu | IstemciKodu | (string & {}) | null;
  /** Kullanıcıya gösterilecek metin (backend'in title alanı aynen; doğrulamada ilk alan mesajı). */
  baslik: string;
  ayrinti: string | null;
  /** Alan → mesajlar (doğrulama hatası). */
  alanlar: Record<string, string[]>;
  /** Yalnız bank_error: bankanın hata kodu (ProblemDetails.bankErrorCode). */
  bankaKodu: string | null;
  /** ProblemDetails.traceId: sunucu loguyla eşlemek için. */
  izNo: string | null;
}

const VARSAYILAN = "Bir şeyler ters gitti. Biraz sonra tekrar dene.";

function metin(v: unknown): string | null {
  return typeof v === "string" && v.trim() ? v : null;
}

/** Gövde ProblemDetails biçiminde mi (title + status zorunlu). */
export function problemMi(govde: unknown): govde is ProblemDetails {
  const j = govde as Partial<Record<keyof ProblemDetails, unknown>> | null;
  return !!j && typeof j === "object" && typeof j.title === "string" && typeof j.status === "number";
}

/** ProblemDetails + errors (alan → mesaj dizisi). */
export function dogrulamaHatasiMi(govde: unknown): govde is ValidationProblemDetails {
  const e = problemMi(govde) ? (govde as { errors?: unknown }).errors : null;
  return !!e && typeof e === "object" && !Array.isArray(e);
}

export function apiHatasi(durum: number, govde: unknown): ApiHatasi {
  const alanlar: Record<string, string[]> = {};
  if (dogrulamaHatasiMi(govde))
    for (const [k, v] of Object.entries(govde.errors as Record<string, unknown>))
      if (Array.isArray(v)) alanlar[k] = v.filter((x): x is string => typeof x === "string");

  const p = problemMi(govde) ? govde : null;
  const kod = metin(p?.code) ?? (Object.keys(alanlar).length > 0 ? "validation" : null);
  const ilkAlan = Object.values(alanlar)[0]?.[0] ?? null;
  // Kodsuz 5xx (beklenmeyen hata): ASP.NET'in başlığı İngilizce ve kullanıcıya bir şey söylemez → genel metin.
  const beklenmeyen = durum >= 500 && !kod;
  return {
    durum,
    kod,
    baslik: beklenmeyen ? VARSAYILAN : ((kod === "validation" ? ilkAlan : null) ?? metin(p?.title) ?? metin(govde) ?? VARSAYILAN),
    ayrinti: metin(p?.detail),
    alanlar,
    bankaKodu: metin(p?.bankErrorCode),
    izNo: metin(p?.traceId),
  };
}

export async function yanittanHata(r: Response): Promise<ApiHatasi> {
  const ham = await r.text().catch(() => "");
  let govde: unknown = ham;
  try {
    govde = ham ? JSON.parse(ham) : null;
  } catch {
    // düz metin
  }
  return apiHatasi(r.status, govde);
}

export const agHatasi = (): ApiHatasi => ({
  durum: 0,
  kod: "network",
  baslik: "Bağlantı kurulamadı. İnternet bağlantını kontrol et.",
  ayrinti: null,
  alanlar: {},
  bankaKodu: null,
  izNo: null,
});

export function apiHatasiMi(e: unknown): e is ApiHatasi {
  return !!e && typeof e === "object" && "durum" in e && "baslik" in e && "alanlar" in e;
}
