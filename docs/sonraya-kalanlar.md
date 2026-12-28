# Sonraya kalanlar

İstemci tasarlanırken çıkan, şimdilik yapılmayan işler. Yapılan satır silinmez, tarihiyle "yapıldı" yazılır.

## Konuşulacak

### S1. Kullanıcıya düzeltme önerme (27.12.2026)
Şimdilik kaldırıldı ("Senden bekleyen 3 şey", "Düzenli / Değil" düğmeleri). D10 geçerli: soru sorulmaz.

Burakhan'ın fikri: abartmadan düzeltme sunulabilir, ama "düzeltmezsen ben otomatik olarak şöyle yapacağım" denmeli; yani cevap vermek zorunlu olmamalı.

Karar verilecekler:
- **Ne için?** Kategori mi, abonelik/düzenli ödeme mi, ikisi de mi? Hatanın bedeli farklı: yanlış kategori yalnız raporu, yanlış düzenli ödeme günlük limiti ve tahmini bozar.
- Hangi eşikte gösterilir (tutar, tekrar sayısı, güven)?
- Aynı anda en çok kaç tane, ne sıklıkta?
- Cevap gelmezse ne yapılır ve bu kullanıcıya nasıl yazılır?
- Nerede durur: Bugün, Uyarılar ya da yalnız ilgili satır?

## Backend'de eksik, istemcide göstermelik ("Yakında")

| No | Özellik | Eksik olan | Ekran |
|---|---|---|---|
| S2 | Hareket ilerleme sayacı ("1.284 / 2.070") | Senkron yanıtında işlenen ve toplam sayı | İlk eşitleme |
| S3 | Bildirim ayarları | Ayarı okuyan ve kaydeden uç; bildirim gönderimi İP8'de | Hesap → Bildirimler |
| S4 | "Bekleyen" ve "Transferler" filtreleri | `/transactions` için provizyon ve transfer filtresi | Hareketler |

## Backend'de eksik, istemcide gösterilmeyecek

| No | Özellik | Eksik olan |
|---|---|---|
| S5 | Kategorisiz satıra kategori önerisi ve gerekçesi | Baraj altı adayın yanıtta dönmesi (S1 ile birlikte düşünülecek) |
| S6 | "Geçmişteki 4 işlem de güncellenir" ön bilgisi | Kaydetmeden önce etkilenecek satır sayısı |
| S7 | Banka onayında geri sayım | Rıza yanıtında son onay zamanı |
| S8 | Maaş günü ve güvenlik payını değiştirme | `user_settings` için uç (`payday_day`, `safety_buffer`) |
| S9 | Aktarım tablosunda "Aktarırsan" bakiyeleri | `/forecast` aktarımlarında aktarım sonrası bakiye; W6'da karar |

## Sonraki işler

| No | İş | Ne zaman |
|---|---|---|
| S10 | Yüz tanıma / parmak izi | Mobil adımında |
| S11 | Sohbet ekranı ve menüdeki yeri (bugünkü Flutter menüsünde var, yeni tasarımda yok) | İP6 |
| S12 | Flutter'ın web sürümünü bırakmak ya da tutmak | Web W9 bitince |
| S13 | Çıkış düğmesi Hesap sayfasında geçici yerde (onaylı); Hesap ekranında "Oturum" bölümüne taşınacak | W8 |
| S14 | Bütün cihazlardan çıkış (oturum listesi, tek tek kapatma). Backend'de oturum listesi ucu yok; bugün yalnız PIN sıfırlama hepsini kapatıyor | Konuşulacak |

## W1'den (28.12.2026)

| No | Konu | Not |
|---|---|---|
| S15 | PIN ile giriş ekranında ad yok ("PIN'ini gir") | Girişten önce adı söylemek numaranın kime ait olduğunu sızdırır; tasarımdaki "Tekrar hoş geldin, Selin" yalnız kilit ekranında (ad çerezden). Değiştirilecekse backend'den değil, bu tarayıcıda son girenin ilk adından |
| S16 | Oturum açıkken başka bir numara için PIN sıfırlama ve numara kayıtsız çıkarsa kayıt ekranı açılmaz (proxy oturumu görüp Bugün'e döner) | Uç durum; istenirse kayıt adımı oturum açıkken de serbest bırakılır |
| S17 | Gerçek backend testinin (`npm run ekran:gercek`) oluşturduğu "Test Otomatik E2E" kullanıcıları dev DB'de kalıyor | Hesap silme ucu (KVKK) gelince test sonunda silinir; şimdilik `-Sifirla` temizler |
| S18 | Ekran okuyucuyla PIN kutusu (maskeli metin) ve tuş takımı elle denenmeli; Firefox/Safari'de maske ve parola önerisi | web/README "Doğrulanması gerekenler" |
| S19 | Silinmiş kullanıcının (`/me` 401 `user_not_found`) uçtan uca ekran testi | Veri isteği yapan ilk ekran W2'de; bugün birim testi (BFF çerezleri siler, istemci girişe gider) |
| S20 | BFF'nin iptal/ölü zincir listesi ve tek uçuş durumu süreç belleğinde | Birden çok örnekte paylaşılan depo (Redis vb.) gerekir; README "Sınırlar" |
