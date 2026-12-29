import type { Uyari } from "./uyarilar";

/**
 * Uyarının "Çözümü gör" düğmesinin hedefi. Tek dosya: hedef ekranlar geldikçe yalnız burası değişir.
 *  - W5 Plan: negative_forecast, kmh_in_use (önleyici aktarım, KMH kurtarma)
 *  - W6 Kartlar: card_due_insufficient (ödeme planı)
 *  - W7 Takvim: subscription_price_increase, salary_missing
 *  - W8 Hesap: consent_expiring (bağlantı yenileme)
 * O ekranlar boşken hepsi Uyarılar ekranındaki uyarının kendisine gider; adımlar orada açık.
 */
export interface UyariHedefi {
  href: string;
  etiket: string;
}

export const uyariCapasi = (id: string) => `uyari-${id}`;

export function uyariHedefi(u: Pick<Uyari, "id" | "type" | "severity">): UyariHedefi {
  const burada = `/uyarilar#${uyariCapasi(u.id)}`;
  switch (u.type) {
    case "card_due_insufficient":
    case "negative_forecast":
    case "kmh_in_use":
      return { href: burada, etiket: "Çözümü gör" };
    default:
      return { href: burada, etiket: "Ayrıntıyı gör" };
  }
}

/** Uyarılar ekranındayken hedef yine bu ekransa düğme gösterilmez (adımlar zaten açık). */
export function buEkranda(h: UyariHedefi): boolean {
  return h.href.startsWith("/uyarilar#");
}
