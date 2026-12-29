import { ETKINLIK_BASLIGI, api, etkinlikKaydet, gecenSure, oturumYanitiniIsle } from "./api/istemci";
import type { paths } from "./api/sema";
import { type ApiHatasi, agHatasi, apiHatasi, yanittanHata } from "./hata";

/**
 * Banka bağlama çağrıları. /api/banka/* BFF'nin kendi uçları (consentId ve dönüş kodları çerezde); veri okumaları
 * vekilden (/api/banks, /api/consents…). Arka plan sorguları (`arkaPlan`) kullanıcı etkileşimi sayılmaz: kilit yalnız
 * son gerçek etkileşime kadar uzar.
 */
export type Sonuc<T> = { tamam: true; veri: T } | { tamam: false; hata: ApiHatasi };

export async function bankaIste<T>(
  islem: "baslat" | "durum" | "donus",
  govde?: object,
  arkaPlan = false,
): Promise<Sonuc<T>> {
  const gecen = gecenSure();
  let r: Response;
  try {
    r = await fetch(`/api/banka/${islem}`, {
      method: islem === "durum" ? "GET" : "POST",
      headers: {
        ...(govde ? { "content-type": "application/json" } : {}),
        ...(gecen !== null ? { [ETKINLIK_BASLIGI]: gecen } : {}),
      },
      body: govde ? JSON.stringify(govde) : undefined,
      credentials: "same-origin",
      cache: "no-store",
    });
  } catch {
    return { tamam: false, hata: agHatasi() };
  }
  await oturumYanitiniIsle(r);
  if (!r.ok) return { tamam: false, hata: await yanittanHata(r) };
  if (!arkaPlan) etkinlikKaydet();
  return { tamam: true, veri: (await r.json()) as T };
}

type GetYolu = {
  [Y in keyof paths]: paths[Y] extends { get: { parameters: { path?: never } } } ? Y : never;
}[keyof paths];
type GetYaniti<Y extends GetYolu> = paths[Y] extends { get: { responses: { 200: { content: { "application/json": infer T } } } } }
  ? T
  : never;

type GetSorgusu<Y extends GetYolu> = paths[Y] extends { get: { parameters: { query?: infer Q } } } ? Q : never;

/** GET (TanStack Query için), isteğe bağlı sorgu parametreleriyle: hata ApiHatasi olarak fırlar. */
export async function oku<Y extends GetYolu>(yol: Y, sorgu?: GetSorgusu<Y>): Promise<GetYaniti<Y>> {
  let sonuc: { data?: unknown; error?: unknown; response: Response };
  try {
    // openapi-fetch'in aşırı yüklemeleri birleşik yol tipiyle çözülemiyor; yanıt tipi yukarıda yoldan türetiliyor.
    sonuc = await (api.GET as unknown as (y: string, s?: object) => Promise<typeof sonuc>)(
      yol,
      sorgu ? { params: { query: sorgu } } : undefined,
    );
  } catch {
    throw agHatasi();
  }
  // Gövdeyi openapi-fetch okudu (error): hata oradan.
  if (!sonuc.response.ok) throw apiHatasi(sonuc.response.status, sonuc.error ?? null);
  return sonuc.data as GetYaniti<Y>;
}

/**
 * Banka sayfasına git (bekleyen Y bağlantısı): BFF 303 ile bankanın adresine yönlendirir; adres JavaScript'e inmez.
 * Tam sayfa gezinmesi (Next yönlendiricisi değil): yanıt başka bir siteye gider.
 */
export function bankaSayfasinaGit() {
  window.location.assign(new URL("/api/banka/git", window.location.origin).href);
}

/** PUT /api/me/tckn: ilk kayıtta yalnız numara; değiştirirken PIN (SMS biletini BFF ekler). */
export async function tcknKaydet(tckn: string, pin?: string): Promise<Sonuc<null>> {
  try {
    const { response, error } = await api.PUT("/me/tckn", { body: { tckn, ...(pin ? { pin } : {}) } });
    if (!response.ok) return { tamam: false, hata: apiHatasi(response.status, error ?? null) };
    etkinlikKaydet();
    return { tamam: true, veri: null };
  } catch {
    return { tamam: false, hata: agHatasi() };
  }
}
