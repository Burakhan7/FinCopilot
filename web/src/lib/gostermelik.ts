/**
 * Göstermelik veriler (plan §2.6): backend'de karşılığı olmayan alanlar yalnız buradan gelir ve <Yakinda>
 * içinde gösterilir. Backend gelince ilgili satır buradan silinir.
 */
export const GOSTERMELIK = {
  /** S3: bildirim ayarları (Hesap ekranı, W8; ayarı kaydeden uç yok). /stil sayfasındaki örnek de bunu kullanır. */
  bildirimAyarlari: [
    { ad: "Hesabın eksiye düşecekse", aciklama: "Aktarım önerisiyle", acik: true },
    { ad: "Kart son ödemesinde para yetmeyecekse", aciklama: "Son ödemeden 3 gün önce", acik: true },
    { ad: "Abonelik zamlanınca", aciklama: "Eski ve yeni tutarla", acik: true },
    { ad: "Banka izni bitmeden", aciklama: "Bitmeden 7 gün önce", acik: true },
  ],
  /** S2: ilk eşitlemede hareket ilerleme sayacı (yalnız eşitleme sürerken). */
  hareketSayaci: { islenen: 1284, toplam: 2070 },
} as const;
