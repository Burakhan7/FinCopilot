import { api } from "./api/istemci";
import { agHatasi, apiHatasi } from "./hata";
import type { KartOnerisi, OdemePlani } from "./kartlar";

/** GET /cards/{id}/payment-plan; kart kullanıcının değilse ya da yoksa 404 (gövdesiz). */
export async function odemePlaniOku(id: string): Promise<OdemePlani> {
  const s = await api.GET("/cards/{id}/payment-plan", { params: { path: { id } } }).catch(() => {
    throw agHatasi();
  });
  if (!s.response.ok || !s.data) throw apiHatasi(s.response.status, s.error ?? null);
  return s.data;
}

/** POST /cards/recommend: kaydetmez, aynı istek aynı sonucu verir; sorgu gibi önbelleğe alınır (anahtar = istek). */
export async function kartOner(g: { amount: number; date: string | null; installments: number | null }, signal?: AbortSignal): Promise<KartOnerisi> {
  const s = await api.POST("/cards/recommend", { body: g, signal }).catch((e: unknown) => {
    if (signal?.aborted) throw e;
    throw agHatasi();
  });
  if (!s.response.ok || !s.data) throw apiHatasi(s.response.status, s.error ?? null);
  return s.data;
}
