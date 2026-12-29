/**
 * Pencereler kendi adresinde (geri tuşu kapatır). Uygulama içinden açılan pencere kapatılınca geri gidilir (geçmişte
 * iz kalmaz); adres doğrudan açıldıysa üstteki ekrana geçilir. Bellekte, yol başına (sayfa yenilenince sıfırlanır;
 * kategori penceresinden geri dönünce ayrıntı yeniden kurulsa da bilgi kalır).
 */
const acilanlar = new Set<string>();

export function icerdenAcildi(yol: string) {
  acilanlar.add(yol.split("?")[0]!);
}

export function icerdenMi(yol: string): boolean {
  return acilanlar.has(yol.split("?")[0]!);
}

export function kapandi(yol: string) {
  acilanlar.delete(yol.split("?")[0]!);
}
