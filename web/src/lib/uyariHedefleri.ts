import { guidMi } from "./hareketler";
import { hhsKodMu } from "./hesap";
import type { Uyari } from "./uyarilar";

/**
 * Uyarının "Çözümü gör" düğmesinin hedefi. Tek dosya: hedef ekranlar geldikçe yalnız burası değişir.
 *  - W5 Kartlar ✅: card_due_insufficient → /kartlar/{cardId} (ödeme planı); payload'da cardId yoksa bu ekran
 *  - W6 Plan ✅: negative_forecast → /plan?hesap={accountId} (hesap riski; toplamda /plan), kmh_in_use → /plan/kmh
 *  - W7 Takvim ✅: subscription_price_increase, salary_missing → /takvim?kalem={itemId} (kalemin penceresi açık)
 *  - W8 Hesap ✅: consent_expiring → /hesap?banka={hhsKod} (bankanın izni, "İzni yenile")
 * O ekranlar boşken hepsi Uyarılar ekranındaki uyarının kendisine gider; adımlar orada açık.
 */
export interface UyariHedefi {
  href: string;
  etiket: string;
}

export const uyariCapasi = (id: string) => `uyari-${id}`;

export function uyariHedefi(u: Pick<Uyari, "id" | "type" | "severity"> & { payload?: unknown }): UyariHedefi {
  const burada = `/uyarilar#${uyariCapasi(u.id)}`;
  switch (u.type) {
    case "card_due_insufficient": {
      const kart = u.payload && typeof u.payload === "object" ? (u.payload as Record<string, unknown>).cardId : undefined;
      return { href: typeof kart === "string" && guidMi(kart) ? `/kartlar/${kart}` : burada, etiket: "Çözümü gör" };
    }
    case "negative_forecast": {
      const hesap = u.payload && typeof u.payload === "object" ? (u.payload as Record<string, unknown>).accountId : undefined;
      return { href: typeof hesap === "string" && guidMi(hesap) ? `/plan?hesap=${hesap}` : "/plan", etiket: "Çözümü gör" };
    }
    case "consent_expiring": {
      const banka = u.payload && typeof u.payload === "object" ? (u.payload as Record<string, unknown>).hhsKod : undefined;
      return { href: hhsKodMu(banka) ? `/hesap?banka=${banka}` : "/hesap", etiket: "İzni yenile" };
    }
    case "kmh_in_use":
      return { href: "/plan/kmh", etiket: "Çözümü gör" };
    case "subscription_price_increase":
    case "salary_missing": {
      const kalem = u.payload && typeof u.payload === "object" ? (u.payload as Record<string, unknown>).itemId : undefined;
      return { href: typeof kalem === "string" && guidMi(kalem) ? `/takvim?kalem=${kalem}` : "/takvim", etiket: u.type === "salary_missing" ? "Maaşı gör" : "Aboneliği gör" };
    }
    default:
      return { href: burada, etiket: "Ayrıntıyı gör" };
  }
}

/** Uyarılar ekranındayken hedef yine bu ekransa düğme gösterilmez (adımlar zaten açık). */
export function buEkranda(h: UyariHedefi): boolean {
  return h.href.startsWith("/uyarilar#");
}
