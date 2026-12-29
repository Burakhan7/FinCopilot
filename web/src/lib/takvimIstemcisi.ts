import { api, etkinlikKaydet } from "./api/istemci";
import type { Sonuc } from "./bankaIstemcisi";
import { agHatasi, apiHatasi } from "./hata";
import type { DuzenliKalem, KalemTuru } from "./takvim";

/** PUT /recurring/{id}: ad, tür, tutar düzeltmesi ya da eylem (reject: "Bu düzenli değil", restore: geri al). */
export async function kalemGuncelle(
  id: string,
  govde: { action?: "reject" | "restore"; expectedAmount?: number; name?: string; type?: KalemTuru },
): Promise<Sonuc<DuzenliKalem>> {
  try {
    const { data, error, response } = await api.PUT("/recurring/{id}", {
      params: { path: { id } },
      body: { action: govde.action ?? null, expectedAmount: govde.expectedAmount ?? null, name: govde.name ?? null, type: govde.type ?? null },
    });
    if (!response.ok || !data) return { tamam: false, hata: apiHatasi(response.status, error ?? null) };
    etkinlikKaydet();
    return { tamam: true, veri: data };
  } catch {
    return { tamam: false, hata: agHatasi() };
  }
}

/** POST /recurring: elle eklenen kalem (manual); tahmine girer, otomatik bitmez. */
export async function kalemEkle(g: {
  name: string;
  type: KalemTuru;
  amount: number;
  periodDays: number;
  nextExpectedDate: string;
  direction: "A" | "B";
}): Promise<Sonuc<DuzenliKalem>> {
  try {
    const { data, error, response } = await api.POST("/recurring", { body: g });
    if (!response.ok || !data) return { tamam: false, hata: apiHatasi(response.status, error ?? null) };
    etkinlikKaydet();
    return { tamam: true, veri: data };
  } catch {
    return { tamam: false, hata: agHatasi() };
  }
}

/** DELETE /recurring/{id}: yalnız elle eklenen kalem (tespit edilen reddedilir). */
export async function kalemSil(id: string): Promise<Sonuc<null>> {
  try {
    const { error, response } = await api.DELETE("/recurring/{id}", { params: { path: { id } } });
    if (!response.ok) return { tamam: false, hata: apiHatasi(response.status, error ?? null) };
    etkinlikKaydet();
    return { tamam: true, veri: null };
  } catch {
    return { tamam: false, hata: agHatasi() };
  }
}
