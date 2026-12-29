import { api, etkinlikKaydet } from "./api/istemci";
import type { Sonuc } from "./bankaIstemcisi";
import { agHatasi, apiHatasi } from "./hata";
import type { Hareket, HareketTuru } from "./hareketler";

/** GET /transactions/{kind}/{id}: listedeki satırın aynısı (yalnız sahibine; yoksa 404 transaction_not_found). */
export async function hareketOku(kind: HareketTuru, id: string): Promise<Hareket> {
  const sonuc = await api.GET("/transactions/{kind}/{id}", { params: { path: { kind, id } } }).catch(() => {
    throw agHatasi();
  });
  if (!sonuc.response.ok || !sonuc.data) throw apiHatasi(sonuc.response.status, sonuc.error ?? null);
  return sonuc.data;
}

export interface DuzeltmeSonucu {
  updated: number;
  ruleId: string | null;
}

/** PUT /transactions/{kind}/{id}/category. Hepsine uygula: kişisel kural + geçmiş satırlar (tek tek verilenler hariç). */
export async function kategoriDuzelt(
  kind: HareketTuru,
  id: string,
  categoryId: number,
  applyToMerchant: boolean,
): Promise<Sonuc<DuzeltmeSonucu>> {
  try {
    const { data, error, response } = await api.PUT("/transactions/{kind}/{id}/category", {
      params: { path: { kind, id } },
      body: { categoryId, applyToMerchant },
    });
    if (!response.ok || !data) return { tamam: false, hata: apiHatasi(response.status, error ?? null) };
    etkinlikKaydet();
    return { tamam: true, veri: { updated: data.updated, ruleId: data.ruleId } };
  } catch {
    return { tamam: false, hata: agHatasi() };
  }
}
