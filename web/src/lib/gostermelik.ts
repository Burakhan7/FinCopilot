/**
 * Göstermelik veriler (plan §2.6): backend'de karşılığı olmayan alanlar yalnız buradan gelir ve <Yakinda>
 * içinde gösterilir. Backend gelince ilgili satır buradan silinir.
 */
export const GOSTERMELIK = {
  /** S3: bildirim ayarları (W8). /stil sayfasındaki örnek de bunu kullanır. */
  bildirimAyarlari: [
    { ad: "Son ödeme yaklaşınca", acik: true },
    { ad: "Eksiye düşme riski", acik: true },
  ],
  /** S2: ilk eşitlemede hareket ilerleme sayacı (yalnız eşitleme sürerken). */
  hareketSayaci: { islenen: 1284, toplam: 2070 },
} as const;
