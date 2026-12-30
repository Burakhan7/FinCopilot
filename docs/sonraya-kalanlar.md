# Sonraya kalanlar

İstemci tasarlanırken çıkan, şimdilik yapılmayan işler. Yapılan satır silinmez, tarihiyle "yapıldı" yazılır.

## Web bitince kalanlar (W9, 30.12.2026)

Kapananlar: S9, S13, S21, S23, S24, S31, S34, S39, S44, S48, S49. Kalanlar üç grupta; ayrıntı aşağıdaki tablolarda.

**Mobilden önce** (iki istemcinin ortak sözleşmesi; mobil yazılmadan karar verilirse iki kez yapılmaz)
- S32 + S57 Backend metinlerinde tutar ve tarih biçimi (₺, "4 Ocak", yıl yalnız farklıysa). Web ekranda biçimliyle yan yana gösteriyor; mobil de aynı metinleri gösterecek.
- S12 Flutter'ın web sürümü: bırakılması öneriliyor (web istemcisi bitti); karar Burakhan'da.
- S22 `/banks` uygulamadan onay (A) desteğini söylemiyor. Mobil de A'yı deneyip Y'ye geçmek zorunda kalır.
- S27 / S30 Kategorizasyon ve uyarı işinin bittiği bilinmiyor. Web 30 sn sonra bir kez daha tazeliyor; mobilde aynı geçici çözüm ya da bir bitiş sinyali.
- S58 Ek kart (E) borcu ana sayfa toplamında. Bankanın asıl kartın 08'inde de gösterip göstermediği doğrulanmalı (README "Doğrulanması gerekenler").

**İP6 ile** (sohbet modeli aynı DTO'ları tool olarak kullanır)
- S11 Sohbet ekranı ve menüdeki yeri.
- S1 / S5 Kullanıcıya düzeltme önerme ve baraj altı kategori adayı: sohbetin "neden böyle?" cevabıyla birlikte konuşulabilir.
- S33 KMH limiti: sohbet "limite X kaldı" diyemez. Ya banka verir ya kullanıcı girer.

**Sonra**
- Mobil adımında: S10 biyometri, S3 bildirim ayarları (İP8 push ile).
- Backend uçları: S2 hareket sayacı, S4 bekleyen/transfer filtresi, S6 etkilenecek satır sayısı, S7 onay geri sayımı, S8 maaş günü/güvenlik payı ayarı, S14 oturum listesi, S28 düzenli kalem filtresi, S29 bugünkü kart harcaması ayrı alan, S35 işyeri/banka filtresi, S36 kategori yön denetimi, S37 değişen satırlar, S40 kesilmiş ekstrenin taksitleri, S41 sanal/ek kart önerisi, S45 simülasyonda kart seçimi, S50 elle kalemde sıklık/tarih, S51 kart içindeki abonelikler, S52 vergi türüne göre seri, S53 izin başlangıcı, S54 vazgeçilen yenilemenin iptali, S55 banka başına eşitleme, S56 PIN değiştirme ucu.
- Altyapı ve test: S17 / S26 test kullanıcıları (hesap silme ucuyla), S18 ekran okuyucu ve Firefox/Safari elle denemesi, S19 silinmiş kullanıcı ekran testi, S20 / S25 çok örnekli BFF deposu.
- Ekranda küçük: S15 PIN ekranında ad, S16 oturum açıkken başka numarayla kayıt, S38 yıllık karşılaştırma, S42 ödeme başlatma (kapsam dışı), S43 iki bacaklı kendi aktarımı, S46 eğilim çubuğu tonu, S47 dar sütunda aylar tablosu.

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
| ~~S9~~ | ~~Aktarım tablosunda "Aktarırsan" bakiyeleri~~ | **Çözüldü (W6, 29.12.2026):** `/forecast` `transfers[].balances` (hedef ve her kaynak: bugün, aktarmazsan / aktarırsan en düşük + tarih, seçilen dönemin tam tahmini) |

## Sonraki işler

| No | İş | Ne zaman |
|---|---|---|
| S10 | Yüz tanıma / parmak izi | Mobil adımında |
| S11 | Sohbet ekranı ve menüdeki yeri (bugünkü Flutter menüsünde var, yeni tasarımda yok) | İP6 |
| S12 | Flutter'ın web sürümünü bırakmak ya da tutmak | Web W9 bitince |
| ~~S13~~ | ~~Çıkış düğmesi Hesap sayfasında geçici yerde~~ | **Çözüldü (W8):** Hesap → Oturum |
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

## W2'den (28.12.2026)

| No | Konu | Not |
|---|---|---|
| ~~S21~~ | ~~İzin yenileme ve `consent_already_active`~~ | **Çözüldü (W8, D23):** `POST /consents` `renew: true`; onaya kadar eski izin çalışır, onayda hesap/kart satırları yeni izne taşınır |
| S22 | `/banks` bankanın uygulamadan onayı (A) destekleyip desteklemediğini söylemiyor | Bugün A denenir, `decoupled_not_supported` gelirse BFF bir kez Y'ye geçer, kullanıcı doğrudan bankanın sayfasına gider (ekranda ayrıca not yok). Backend `BankDto`'ya alan eklenirse ilk istekte doğru yöntem |
| ~~S23~~ | ~~`tckn_change_blocked` yalnız mesaj~~ | **Çözüldü (W8):** mesajın yanında "Bağlı bankalarına git" (`/hesap#bagli-bankalar`), kaldırma orada |
| ~~S24~~ | ~~KMH: izin yenilenince hesap satırları yeniden oluşuyor~~ | **Çözüldü (W8, D23):** satırlar yeniden kullanılır; KMH veri başlangıcı ve son eşitleme aynı bankadaki bütün izinlerin pencerelerinden |
| S25 | BFF'nin banka dönüşü tek uçuşu süreç belleğinde | S20 ile aynı: çok örnekte paylaşılan depo; olmazsa ikinci callback `consent_not_pending` alır, sonuç yine doğru |
| S26 | Gerçek banka testinin "Deniz Arslan Test" kullanıcısı dev DB'de kalıyor (bağlantıları test sonunda kaldırılıyor) | S17 ile birlikte: hesap silme ucu gelince |
| S27 | Bankanın kategorizasyonu bitti mi bilinmiyor (`enrichment_runs` API'de yok, düzenli kalemde banka/hesap bağı yok) | İkinci banka bağlanırken eşitleme ekranı düzenli ödemeleri 2 dk boyunca tazeler, sayılar güncellenir. Backend `ConsentDto.lastSync`'e kategorizasyon durumu (ya da `/recurring`'e hesap) eklerse ekran tam bitişi bekler |

## W3'ten (29.12.2026)

| No | Konu | Not |
|---|---|---|
| S28 | Mobil para çizgisinin geçmiş kısmı: `/transactions`'ta "düzenli kaleme bağlı" filtresi yok | Bugün maaştan önceki dönem sayfalı okunur (en çok 5 × 200 satır), istemci `recurringItemId` olanları ayırır. Backend `recurring=true` filtresi eklerse tek istek |
| S29 | Ayrılan (`reserved`) ile çizgi başlığı (`/obligations.totalKnown`) farklı olabilir | Kartın bilinen son ödeme tutarı bugünkü kart harcamasını içerir, reserved içermez (o tutar `spentToday`'de). Pencerede not var; backend bugünkü kart harcamasını ayrı alan olarak verirse not tutarla yazılır |
| S30 | Eşitleme sonrası kategorizasyon/uyarı işinin bittiği bilinmiyor | Eşitleme bitince sorgular tazelenir, 30 sn sonra bir kez daha (S27 ile aynı kök). Backend bir bitiş sinyali verirse ikinci tazeleme kalkar |
| ~~S31~~ | ~~"Çözümü gör" hedefleri şimdilik Uyarılar ekranındaki uyarı~~ | **Çözüldü (W5–W8):** her tip kendi ekranına (`src/lib/uyariHedefleri.ts`): kart → `/kartlar/{id}`, eksi tahmin → `/plan?hesap=`, KMH → `/plan/kmh`, fiyat artışı ve maaş → `/takvim?kalem=`, izin → `/hesap?banka=` |
| S32 | Uyarı açıklamalarında tutarlar backend metninde ("1.234,56 TL"), ekranda ₺ ile biçimli tutarlarla yan yana | Metin aynen gösterilir (kural: başlık/metin backend'den); birleştirme backend metin biçimi kararı |

## W4'ten (29.12.2026)

| No | Konu | Not |
|---|---|---|
| S33 | KMH limiti bankadan gelmiyor | ÖHVPS hesap/bakiye yanıtında KMH limit tutarı yok (`kulKrdTtr` yalnız kullanılan). Bu yüzden "limite X kaldı" yazılamıyor; faiz metinleri "limitin yeterse" diyor (KMH, nakit akışı, uyarılar). Banka limiti verirse ya da kullanıcı girerse metin tutarla yazılır |
| ~~S34~~ | ~~Karşı hesabı bağlı olmayan düzenli "kendi hesaplarım arası" aktarım günlük limitte ve tahminde görünmüyor~~ | **Çözüldü (W6, D19):** giden düzenli kendi aktarımı `own_transfer` kalemi ("Kendi hesabına aktarım"); karşı bacak bağlı bir hesapta görünmüyorsa günlük limitte, tahminde ve yükümlülüklerde gider gibi sayılır, öbür banka bağlanınca düşer, bağlantı kaldırılınca yeniden sayılır; kategori ve harcama dağılımı değişmez |
| S35 | Dağılımda işyeri ve banka satırlarından listeye geçiş yok | `/transactions`'ta `merchant` ve `bank` filtresi yok (yalnız `category`, `accountId`, `cardId`, `q`). Satırlar tıklanmaz; kategori satırı listeye gider (slug → id). Backend filtre eklerse satırlar bağlantı olur |
| S36 | Kategori düzeltmede yön denetimi yalnız istemcide | `PUT …/category` gider hareketine gelir kategorisini de kabul ediyor; istemci seçenekleri yöne göre süzer (gider: gider + transfer-giden; gelir: gelir + transfer-gelen; iade: gider + transfer + İade). Backend'de doğrulama kararı |
| S37 | `updated` hedef satırı saymaz, hangi satırların değiştiği dönmez | Liste o satırları bilemez: düzeltilen satır yerinde kalır ("Bu filtreden çıktı"), diğerleri için "N hareket daha güncellendi · Listeyi yenile" şeridi; kendiliğinden yenilenmez (kaydırma yeri korunur) |
| S38 | Dağılımda "Yıl" için karşılaştırma cümlesi yok | Önceki 12 ay verimizde yok (geçmiş 365 gün); cümle yalnız Bu ay / Geçen ay / 3 ay. Sağ panel her zaman bu ayın kategori dağılımı (soldaki filtreyi izlemez) |

## W5'ten (29.12.2026)

| No | Konu | Not |
|---|---|---|
| ~~S39~~ | ~~Ana sayfa kart borcu sanal kartı iki kez sayabilir~~ | **Çözüldü (W9):** kart borcu = sanal olmayan kartlarda kalan borç + yeni dönem (`CardStates`, Kartlar ekranıyla aynı), sanal kart yaklaşan ödemelerde de yok; gelecek taksitler ayrı (`cardFutureInstallments`, Bugün'de "Gelecek taksitler hariç" → Takvim). Ek kart (E) toplamda, README "Doğrulanması gerekenler" |
| S40 | Kesilmiş ekstrenin taksit dökümü yok | `/installments/schedule` bugünden ileriye bakıyor; ekstre ekranında yalnız "Sıradaki ekstreye girecek taksitler" var. Kesilmiş ekstredeki taksitler için backend'de dönem −1/0 kırılımı gerekir |
| S41 | Öneri sanal kartları sessizce eliyor | `POST /cards/recommend` sanal kartı `excluded`'a yazmıyor; "Uygun olmayan kartlar" listesinde görünmez. Ek kart (`E`) limit paylaşımı da hesaba katılmıyor |
| S42 | Ödeme için bankaya bağlantı yok | "Bankanın uygulamasından öde" metni; ÖHVPS ödeme başlatma (ÖBH) kapsam dışı |

## W6'dan (29.12.2026)

| No | Konu | Not |
|---|---|---|
| S43 | İki hesap da bağlıyken düzenli kendi aktarımı hesap başına tahminde yok | D19 yalnız karşı bacağı görünmeyen aktarımı sayar; iki bacak da bizdeyse toplam değişmediği için kalem tahmine girmez. Hesap başına kırılımda bu yüzden aktarım görünmez (Zeynep: her ayın 2'sinde Ege → Esnek ~11.000 TL). Kullanıcı yapabilir ama kesin değil; önleyici aktarım önerisi onu saymaz. Şimdilik çözülmüyor |
| ~~S44~~ | ~~Simülasyonda "Kaldıramazsın" bir günlük öne çekmede de çıkar~~ | **Çözüldü (W7, D21):** zaten eksiye düşülüyorsa harcama tarihi 7 günden az öne çekiyorsa `already_negative`, iki tarih yazılı (`Forecast:AlreadyNegativeMinDays`); Zeynep 18.000 ₺ / 6 taksit artık already_negative |
| S45 | Simülasyonda kart/hesap seçimi yok | `POST /simulate/expense` `cardId`/`accountId` alıyor; ekran göndermiyor (taksitte backend İP5-3 önerisinin ilk kartını seçer, tek seferlikte toplamdan düşer). Seçim kutusu sonraya |
| S46 | Yalnız grafikteki hesap için "eğilim" ayrımı yok | Kırmızı çubuk kuralı tam tahminden (değişken harcama dahil); risk listesi `knownRisks` ile eğilimi ayırıyor ama çubuk rengi ayırmıyor. Gerekirse "yalnız bu hızla" çubuğu ayrı ton |
| S47 | Dar sağ sütunda aylar tablosu sıkışık | 1440'ta simülasyon sütunu ~330 px; tablo kart görünümüne yalnız `.tabloKap` kapsayıcısı 520 px'in altındaysa geçiyor, aylar tablosu dört sütunla sığıyor ama sıkışık |

## W7'den (29.12.2026)

| No | Konu | Not |
|---|---|---|
| ~~S48~~ | ~~Üç ayda bir, tutarı değişen ödeme bulunmuyor~~ | **Çözüldü (W8, D22):** VERGI_ODEMESI / SGK_ODEMESI serisi tutar değişse de `tax` kalemi olur |
| ~~S49~~ | ~~SGK/vergi için kalem tipi yok~~ | **Çözüldü (W8, D22):** `tax` ("Vergi ve SGK"), Bağ-Kur primi de bu tipte |
| S50 | Elle eklenen kalemin sıklığı ve tarihi düzenlenmiyor | `PUT /recurring/{id}` yalnız ad, tür, tutar alıyor; sıklık/sonraki tarih için sil + yeniden ekle |
| S51 | Kartla ödenen abonelik Takvim'in ödeme listesinde ayrı görünmüyor | Backend bilerek kartın son ödemesine katıyor (çift sayım yok); Takvim'de yalnız "Düzenli ödemeler"de. Kart satırında "içinde: Netflix, Adobe…" kırılımı backend'den gelebilir |

## W8'den (30.12.2026)

| No | Konu | Not |
|---|---|---|
| S52 | Aynı kuruma ödenen farklı vergiler tek seri | Düzenli kalem anahtarı karşı taraf adı (GELIR IDARESI BASKANLIGI): geçici vergi (3 aylık) ile KDV (aylık) aynı seriye düşer, aralıklar bantta kalmaz ve ikisi de kalem olmayabilir. Açıklamadaki vergi türüyle (GECICI VERGI, KDV, MTV) anahtar ayrılabilir; Mock'ta yalnız geçici vergi var |
| S53 | Bankanın izninde "İzin verildi" rızanın oluşturulma anı | `ConsentDto`'da izin başlangıcı ayrı alan yok; `createdAt` kullanılıyor (yenilemede yenileme günü). Bankanın verdiği izin başlangıcı (`hesapIslBslZmn` vb.) DTO'ya eklenebilir |
| S54 | Yenilemeden "Vazgeç" bankadaki bekleyen rızayı iptal etmiyor | Bekleyen (B) yeni rıza bir sonraki istekte (01) ya da rıza bakımında (takılı B/Y) kapanır; eski izin etkilenmez. İstenirse BFF bekleyeni `DELETE /consents/{id}` ile kapatabilir |
| S55 | Bankanın izninde "Şimdi eşitle" yok | Mock'ta banka başına düğme var; `POST /sync` bütün bankaları eşitliyor, üst çubuktaki "Eşitle" bunu yapıyor. Banka başına eşitleme için uçta `consentId` gerekir |
| S56 | Oturum açıkken PIN değiştirme SMS ile sıfırlama | Ayrı "eski PIN + yeni PIN" ucu yok; sıfırlama bütün oturumları kapatır (ekranda yazılı). Yeni uç istenirse backend kararı |

## W9'dan (30.12.2026)

| No | Konu | Not |
|---|---|---|
| S57 | Backend metinlerinde tarih "05.01.2027", tutar "1.234,56 TL" | S32'nin genişi: plan, KMH, kart önerisi, ödeme planı, uyarı ve günlük limit açıklamaları. Ekranın kendi yazdıkları ₺ ve "5 Ocak" (yıl yalnız farklıysa "28 Haziran 2027"). Tek biçime çekmek ~50 tutar + ~40 tarih yeri ve ~50 test beklentisi; Domain'de "bugün" olmadığı için "yıl yalnız farklıysa" kuralı ek parametre ister. Mobilden önce karar |
| S58 | Ek kart (E) borcu ana sayfa toplamında | Sanal kart (S) toplamdan çıkarıldı (S39). Ek kartın borcu asıl kartın 08'inde de görünüyorsa iki kez sayılır; Mock'ta ek kart yok, spesifikasyonda yazmıyor. README "Doğrulanması gerekenler" |
| S59 | Tarih kutusu (`<input type="date">`) tarayıcı dilinde | İngilizce tarayıcıda "mm/dd/yyyy" görünür; değer ve doğrulama tr-TR. Kendi tarih seçicimiz istenirse ayrı iş |
