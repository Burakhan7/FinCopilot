import { api, etkinlikKaydet } from "./api/istemci";
import type { Sonuc } from "./bankaIstemcisi";
import { agHatasi, apiHatasi } from "./hata";

/** DELETE /consents/{id}: bağlantıyı kaldırır (bankada iptal, 03). Kaydedilmiş geçmiş silinmez (D23: yeniden bağlanınca geri gelir). */
export async function baglantiKaldir(id: string): Promise<Sonuc<null>> {
  try {
    const { error, response } = await api.DELETE("/consents/{id}", { params: { path: { id } } });
    if (!response.ok) return { tamam: false, hata: apiHatasi(response.status, error ?? null) };
    etkinlikKaydet();
    return { tamam: true, veri: null };
  } catch {
    return { tamam: false, hata: agHatasi() };
  }
}

/** DELETE /category-rules/{id}: kural silinir, değiştirdiği hareketler otomatik kategoriye döner (`reset`). */
export async function kuralSil(id: string): Promise<Sonuc<{ reset: number }>> {
  try {
    const { data, error, response } = await api.DELETE("/category-rules/{id}", { params: { path: { id } } });
    if (!response.ok || !data) return { tamam: false, hata: apiHatasi(response.status, error ?? null) };
    etkinlikKaydet();
    return { tamam: true, veri: data };
  } catch {
    return { tamam: false, hata: agHatasi() };
  }
}
