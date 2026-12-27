/**
 * API hatası tek tip: backend ProblemDetails ({ status, title, code }), doğrulama hatası ({ errors }) ve BFF'nin
 * kendi hataları (session_expired, locked, backend_unavailable…) aynı biçimde.
 */
export interface ApiHatasi {
  durum: number;
  /** ProblemDetails "code"; doğrulama hatasında "validation", ağ hatasında "network". */
  kod: string | null;
  /** Kullanıcıya gösterilecek metin (backend'in title alanı aynen). */
  baslik: string;
  ayrinti: string | null;
  /** Alan → mesajlar (doğrulama hatası). */
  alanlar: Record<string, string[]>;
}

const VARSAYILAN = "Bir şeyler ters gitti. Biraz sonra tekrar dene.";

function metin(v: unknown): string | null {
  return typeof v === "string" && v.trim() ? v : null;
}

export function apiHatasi(durum: number, govde: unknown): ApiHatasi {
  const j = govde && typeof govde === "object" ? (govde as Record<string, unknown>) : {};
  const alanlar: Record<string, string[]> = {};
  if (j.errors && typeof j.errors === "object") {
    for (const [k, v] of Object.entries(j.errors as Record<string, unknown>))
      if (Array.isArray(v)) alanlar[k] = v.filter((x): x is string => typeof x === "string");
  }
  const kod = metin(j.code) ?? (Object.keys(alanlar).length > 0 ? "validation" : null);
  const ilkAlan = Object.values(alanlar)[0]?.[0] ?? null;
  return {
    durum,
    kod,
    baslik: (kod === "validation" ? ilkAlan : null) ?? metin(j.title) ?? metin(govde) ?? VARSAYILAN,
    ayrinti: metin(j.detail),
    alanlar,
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
});

export function apiHatasiMi(e: unknown): e is ApiHatasi {
  return !!e && typeof e === "object" && "durum" in e && "baslik" in e && "alanlar" in e;
}
