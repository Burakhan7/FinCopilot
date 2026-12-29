/**
 * "Nasıl hesaplandı?" penceresi kendi adresinde (/gunluk-limit): geri tuşu kapatır. Bugün'den açıldıysa kapatma geri
 * gider (geçmişte iz kalmaz); adres doğrudan açıldıysa Bugün'e geçer. Bellekte (sayfa yenilenince sıfırlanır).
 */
let bugundenGeldi = false;

export function bugundenAcildi() {
  bugundenGeldi = true;
}

export function bugundenMi(): boolean {
  const v = bugundenGeldi;
  bugundenGeldi = false;
  return v;
}
