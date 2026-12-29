import { api } from "./api/istemci";
import { agHatasi, apiHatasi } from "./hata";
import type { Simulasyon, SimulasyonIstegi } from "./plan";

/** POST /simulate/expense: hiçbir şey kaydetmez, aynı istek aynı sonucu verir; sorgu gibi önbelleğe alınır (anahtar = istek). */
export async function harcamaDene(g: SimulasyonIstegi, signal?: AbortSignal): Promise<Simulasyon> {
  const s = await api.POST("/simulate/expense", { body: g, signal }).catch((e: unknown) => {
    if (signal?.aborted) throw e;
    throw agHatasi();
  });
  if (!s.response.ok || !s.data) throw apiHatasi(s.response.status, s.error ?? null);
  return s.data;
}
