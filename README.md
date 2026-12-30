# FinCopilot

**Yapay zekâ destekli, bankadan bağımsız kişisel finans koçu.**

Kullanıcının farklı bankalardaki hesap ve kart verilerini Açık Bankacılık (TCMB ÖHVPS v2.0.0, Hesap Bilgisi Hizmeti) üzerinden toplar, anlamlandırır ve proaktif öneriler sunar:

- Tüm bankalarda tek mali tablo: nakit, borç, ileri tarihli yükümlülükler
- Otomatik harcama kategorizasyonu ve abonelik tespiti
- Kart kesim/son ödeme takibi, en kârlı kart ve ödeme planı önerisi
- Nakit akışı tahmini, günlük harcanabilir tutar, yeni masraf simülasyonu
- Doğal dilde soru sorma (LLM + function calling; hesaplamaları backend yapar)

> İlke: **LLM konuşur, backend hesaplar, kural motoru karar verir.**

## Repo yapısı

| Klasör | İçerik | Teknoloji |
|---|---|---|
| `web/` | Web istemcisi ve BFF (tarayıcı yalnız `/api/*` ile konuşur, token httpOnly çerezde) | Next.js 16, TypeScript, TanStack Query |
| `mobile/` | Mobil istemci (web bitene kadar donduruldu) | Flutter |
| `api/` | Ana backend: kullanıcı, rıza, senkronizasyon, kural motoru | .NET 10, Clean Architecture, CQRS/MediatR, EF Core |
| `ai-service/` | Kategorizasyon, tahmin, LLM orkestrasyonu | Python, FastAPI |
| `mock-hhs/` | ÖHVPS şemalarına uyumlu sahte banka (HHS) sunucusu ve GKD simülasyonu | Python, FastAPI |
| `docs/` | Spesifikasyon notları, fonksiyon listesi, yol planı | Markdown |

## Dokümanlar

- [Sistem mimarisi](docs/mimari.md)
- [Veritabanı şeması](docs/veritabani.md)
- [ÖHVPS Hesap Bilgisi referansı](docs/ohvps-hesap-bilgisi-referans.md)
- [Backend fonksiyon listesi](docs/backend-fonksiyon-listesi.md)
- [Fonksiyon / veri kaynağı / sorun tablosu (PDF)](docs/fincopilot-fonksiyon-tablosu.pdf)
- [Yol planı](docs/yol-plani.md)
- [Web istemcisi planı](docs/istemci-web-plani.md) · [web/README](web/README.md) · [Mobil için notlar](docs/mobil-icin-notlar.md) · [Sonraya kalanlar](docs/sonraya-kalanlar.md)

## Durum

Faz 0 ✅ hazırlık · Faz 1 ✅ Mock HHS · Faz 2 backend ✅ (kayıt/giriş, banka bağlama, senkronizasyon, olaylar) · İP4 ✅ kategorizasyon (kurallar + yerel BERTurk modeli), düzenli kalemler · İP5 ✅ kart önerisi, ödeme planı, KMH kurtarma, nakit akışı, günlük limit, simülasyon, uyarılar · **Web istemcisi ✅ (W0–W9, 30.12.2026)**. Sırada mobil (Flutter, aynı uçlar), sonra İP6 sohbet modeli. Ayrıntılar için [yol planı](docs/yol-plani.md).

## Web

Tarayıcıdan bütün akış: kayıt (telefon + SMS + PIN), banka bağlama (bankanın uygulamasında ya da sayfasında onay), ilk eşitleme, Bugün (günlük harcama limiti, para çizgisi, uyarılar), Hareketler (kategori düzeltme, dağılım), Kartlar ("Hangi kartla alayım?", ödeme planı), Plan (30/60/90 gün tahmin, aktarım önerisi, harcama denemesi, KMH), Takvim (ödemeler, taksitler, düzenli ödemeler), Hesap (izin yenileme, bağlantı kaldırma, kategori kuralları). Açık/koyu tema, 390 px'e kadar.

| Bugün | Kartlar | Plan (koyu) |
|---|---|---|
| ![Bugün](docs/ekran-goruntuleri/bugun.png) | ![Kartlar](docs/ekran-goruntuleri/kartlar.png) | ![Plan](docs/ekran-goruntuleri/plan.png) |
| **Takvim** | **Bugün (koyu, 390 px)** | |
| ![Takvim](docs/ekran-goruntuleri/takvim.png) | ![Bugün koyu](docs/ekran-goruntuleri/bugun-koyu-390.png) | |

Görüntüler testlerin sahte verisiyle (`npm run ekran:goruntu`); gerçek kişi verisi yok.

### Çalıştırma

Docker Desktop açık olmalı. Repo kökünde (PowerShell):

```powershell
.\scripts\dev-baslat.ps1          # SQL Server, ai-service, Mock HHS (8090), Api (8080), Worker
cd web
npm ci                            # ilk kez
npm run dev                       # http://localhost:3000
```

Deneme kullanıcıları Mock HHS'de (`http://localhost:8090/_mock/info`): SMS kodu `123456`, banka şifresi `Test1234`. Testler: `npm test` (birim), `npm run ekran` (Playwright, sahte backend), `npm run ekran:gercek` (çalışan ortamla). Ayrıntı [web/README](web/README.md).

## Doğrulanması gerekenler

Spesifikasyondan henüz doğrulanamayan ve varsayımla ilerlenen noktalar:

- **HHS-YÖS API (banka listesi):** Gerçek ortamda `banks` tablosu bu API'den dolacak. Uç adı ve alan adları incelenmedi; şimdilik liste `appsettings` → `Hhs:Banks`'ten geliyor (`api/src/FinCopilot.Infrastructure/Hhs/BankCatalog.cs`).
- **Kart detay (08) ve kart hareketleri (09) alan adları:** bkz. [ÖHVPS referansı](docs/ohvps-hesap-bilgisi-referans.md) §8. Backend Mock HHS'nin kullandığı adlara göre yazıldı (`hesapKesimTarihi`, `donemBorcu`, `limitTutari`, `islemTutari`, `taksitSayisi`, `dovizBilgisi`…; `api/src/FinCopilot.Infrastructure/Hhs/OhvpsModels.cs`). Nakit limit alanları mock'ta yok. Kart hareket türü (`islemTuru`) değerleri de Mock'tan: `ALISVERIS`, `TAKSITLI_ALISVERIS`, `YURTDISI_ALISVERIS`, `ODEME`, `FAIZ`, `VERGI`, `UCRET`; kategori kuralları bunlara göre (`api/src/FinCopilot.Application/Enrichment/CategoryRules.cs`). Nakit avans satırının adı bilinmiyor.
- **islAmc'nin gerçekte nasıl dolduğu:** Spesifikasyonda zorunlu (Tablo 19). Bankaların kişiye kira/harçlık
  havalesinde amaç kodunu ne sıklıkla doğru seçtiği, ne kadarının 99 (diğer) geldiği bilinmiyor; Mock'ta kişiye kira
  %70 `01`, kalanı `99` + açıklamada "kira" (varsayım). Kodlardan birine kesin uymayan hareketlerde (fatura, SGK,
  kendi hesapları arası, KK ödemesi, masraf, POS) Mock `99` verir; bankaların bunlarda 99 mu yoksa başka bir kod mu
  (ör. SGK'ya 16, KK ödemesine 09/14, sanal POS'a 04) gönderdiği bilinmiyor. Kurallar 99'dan kategori çıkarmaz.
- **Banka metni kalıpları (`BankDescriptionParser`):** `pos-isyeri` gerçek bir ekstreden (bankanın HHS kodu bilinmiyor;
  ÖHVPS `islAcklm`'nin ekstre metniyle aynı olduğu varsayımı); `pos-satis` ("POS SATIŞ … İŞYERİ: X PROV: …") yalnız
  plandaki örnekten, gerçek veriyle doğrulanmadı. Diğer bankaların biçimi bilinmiyor.
- **2b eşleştirmesinde tarih:** 09 `islemTarihi`'nin saat taşıyıp taşımadığı ve hesap hareketiyle aynı gün mü (provizyon
  günü) yoksa kesinleşme günü mü geldiği bilinmiyor; pencere TR takvim günüyle ±1. Banka kartının bağlı hesabı
  spesifikasyonda yok: aynı bankadaki hesaplarla eşlenir.
- **KK ödemesi ve iade biçimi (İP4-3d-10):** Başka bankadan kart ödemesinde hesap satırının biçimi (karşı taraf kartın
  bankası mı, kart sahibi mi; açıklamada kart numarası geçiyor mu) bilinmiyor; karşı taraf bankanın adıyla `banks.name`'in
  ayırt edici sözcükleri karşılaştırılır ("Türkiye İş Bankası" gibi adlarda tutmayabilir). Kendi adına yapılan FAST/EFT
  kart sözcüğü ya da son 4 haneyle aday sayılır. Kart iadesinin 09'da alışverişin işyeri adı ve MCC'siyle geldiği,
  taksitli alışverişe tam iadede bankanın yansımış taksitleri tek satırda iade edip kalanları iptal ettiği (08'deki
  gelecek taksitlerin düştüğü) varsayımdır; kısmi iadede taksitlerin yeniden hesaplanması modellenmedi. Banka kartı
  iadesinin hesapta `UYE_ISYERI_ISLEMLERI` + A olarak geldiği varsayımdır (09'da A satırı); Mock'ta banka kartı iadesi yok.
- **İşlem listesi dizi adı:** Mock HHS `isller` kullanıyor (`{"hspRef", "isller": [...]}`); spesifikasyondaki adla karşılaştırılmalı.
- **Sayfalama başlıkları:** `X-Total-Count` / `X-Total-Pages` mock varsayımı; sistem tetikli sorguda her sayfanın kotadan düşüp düşmediği spesifikasyondan doğrulanmalı (mock'ta düşüyor).
- **Hata yanıtı gövdesi:** Mock HHS `errorCode` / `moreInformationTr` kullanıyor; spesifikasyondaki hata nesnesiyle karşılaştırılmalı (`mock-hhs/app/errors.py`).
- **Sistem tetikli kota kapsamı:** Mock HHS günde 4 sorguyu *yol başına* sayıyor (`/bakiye`, `/hesaplar/{ref}/bakiye`, `/hesaplar/{ref}/islemler` ayrı). Backend buna göre tasarlandı (BAKIYE olayında `/hesaplar/{ref}/bakiye` kullanılır); spesifikasyonda kotanın rıza başına mı yol başına mı olduğu doğrulanmalı.
- **Ayrık GKD'de yetKod'un iletimi:** Mock HHS, onaydan sonra yetKod'u rıza sorgusunda (`gkd.yetKod`) döndürüyor. Spesifikasyondaki yöntem doğrulanmalı.
- **Olay gövdesi ve imza:** `POST /olay-dinleme` gövdesi Mock HHS'nin gönderdiği alanlara göre (`olayNo, olayAbonelikNo, olayTipi, kaynakTipi, kaynakNo, olayZamani, katilimciBlg`). `POST /sistem-olay-dinleme` gövdesi bilinmiyor (sadece saklanıyor). Gerçek ortamda `X-JWS-Signature` doğrulaması eklenmeli.
- **Asgari ödeme eşiği yürürlük tarihi:** BDDK'nın limit eşiğini 50.000'den 100.000 TL'ye çıkardığı kararın kesin yürürlük tarihi bulunamadı; `financial_parameters` seed'inde 01.10.2026 varsayıldı (`api/src/FinCopilot.Infrastructure/Persistence/Configurations/RuleConfigurations.cs`).
- **Kart faiz kademe sınırları:** TCMB tablosu "30.000 TL'ye kadar / 30.000–180.000 / 180.000 üzeri" diyor; tam 30.000 ve tam 180.000 TL'nin hangi kademeye girdiği metinden kesin değil. Backend ve Mock: < 30.000 → 1., 30.000–180.000 (dahil) → 2., > 180.000 → 3. kademe.
- **Kart faiz tahmini (sadeleştirilmiş):** "sadece asgari ödenirse" faizi, kalan borç × aylık akdi oran × (sonraki kesim − son kesim)/30 + faiz üzerinden BSMV/KKDF olarak hesaplanıyor (Mock ile aynı model). Bankalar faizi harcama tarihlerinden ya da ekstre tarihinden işletebilir; gerçek ekstreyle karşılaştırılmalı (`api/src/FinCopilot.Domain/Rules/CardCycleCalculator.cs`). 08'de `kalanEkstreBorcu` varsa taşınan tutar kalan borç − kalan asgari ödemedir (kısmi ödeme); tarihler ve asgari önce 08'den alınır, yalnız eksikse hesaplanır (İP4-3d-6).
- **Kesim günü ay sonuysa:** sonraki kesim "son kesim + 1 ay" ile bulunuyor; 31'inde kesilen kart Şubat'ta 28'ine kırpılır, sonraki ay 31'e dönmesi için kartın kesim günü bilgisi gerekir (ÖHVPS'te ayrı alan var mı doğrulanmalı).
- **Ön provizyon kullanan MCC'ler (D1):** `mcc_categories.is_preauth` = 5542 (otomatik akaryakıt pompası), 7011 ve 3501–3999 (konaklama, otel zincirleri), 7512 ve 3351–3441 (araç kiralama). Kod aralıkları Visa Merchant Data Standards Manual / ISO 18245'ten; bu iş kollarında kesin tutarın provizyondan düşük gelebildiği (ön provizyon / incremental authorization) kart şeması kurallarından bilinen uygulama, Türk bankalarının 09'da bunu nasıl yansıttığı doğrulanmalı. Kesinleşme kuralı: kesin tutar ≤ provizyon, aynı normalize işyeri, tek aday; pencere akaryakıtta `Provision:PreauthFuelWindowDays` (3), otel/araçta `Provision:PreauthLodgingWindowDays` (7) gün (`api/src/FinCopilot.Domain/Enrichment/MccCatalog.cs`, `ProvisionSettler`).
- **MCC → kategori tablosu (İP4-3d-7):** kod tanımları ISO 18245 / Visa Merchant Data Standards Manual / Mastercard Quick Reference Booklet; karşılaştırma kamuya açık birleşik listeyle ([greggles/mcc-codes](https://github.com/greggles/mcc-codes), kamu malı). Kesin kodların Türkiye'deki kategori eşlemesi bizim yorumumuz: 5462 fırın → yeme-içme, 5441 şekerci → market, 5722 beyaz eşya → ev-yaşam, 4112 yolcu treni → ulaşım, hava yolu (4511, 3000–3299) → ulaşım (Mock etiketi ve işyeri listesiyle aynı, 18.12.2026), 4900 → fatura (alt kategori kurumdan). Geniş tutulanlar (ipucu, karar vermez): 7997 spor kulübü (Mock'ta abonelik), 5942 kitapçı ve 5943 kırtasiye (eğitim/diğer belirsiz), 5734 yazılım, 4812 telefon satışı (operatör faturası da olabilir), 9399 kamu hizmeti. Kaynakta olmayan 5552 (elektrikli araç şarjı) eklenmedi. Gerçek bankaların aynı işyerine hangi kodu verdiği doğrulanmalı (`api/src/FinCopilot.Domain/Enrichment/MccCatalog.cs`).
- **Kart hareket tipi (İP4-3d-8):** ÖHVPS 09'da işlem türü yok; kart ödemesi alacak satırındaki ödeme sözcüğünden (ODEME, ODEMENIZ, TESEKKUR), banka masrafı MCC'siz borç satırındaki FAIZ/KOMISYON/BSMV/KKDF/UCRET sözcüğünden ya da maskeli biçiminden ("***Z", "****"), nakit çekim MCC 6010/6011'den bulunuyor. Gerçek bankaların bu satırlarda hangi metni ve MCC'yi gönderdiği doğrulanmalı (`MovementTypeClassifier`).
- **Ödeme kuruluşu adları (İP4-3d-7):** `Enrichment:PaymentFacilitators` (IYZICO, IYZ, PAYTR, PARAM, PAPARA, SIPAY, PAYU, MOKA); açıklamada ayrı kelime olarak geçerse MCC güveni 0,50'ye düşer. PF üzerinden geçen işlemde MCC'nin alt işyerinin mi kuruluşun mu olduğu doğrulanmalı.
- **İşyeri sözlüğü ve MCC yayılımı (İP4-3d-9b):** anahtar banka metninden ayrıştırılan işyeri adının normalize hali
  (`MerchantKey`, ilçe/il, rakam blokları, `TR` atılır). Teşhis setinde banka metninde terminal/işyeri numarası yok,
  `MUTABAKAT` işleme özgü. Diğer bankalarda olup olmadığı, aynı işyerinin hesap hareketinde ve 09'da ne sıklıkla farklı
  yazıldığı (kısaltma, şube eki) ve bir işyerinin MCC'sinin zamanla değişip değişmediği doğrulanmalı (değişirse
  `conflict` yakalar, anahtar kullanılmaz). Baraj kalibrasyonu yalnız sentetik veriyle yapıldı
  (`docs/degerlendirme/ip4-3d-9b-kalibrasyon.md`); gerçek veriyle yeniden yapılmalı.
- **Transfer masrafı satırının islTur'u (21.12.2026):** gerçek ekstrede transferin masrafı ayrı satırlarda, karşı tarafsız
  ve "… REFERANSLI HAVALE KOMİSYONU TAHSİLATI" / "… HAVALE - BSMV TAHSİLATI" biçiminde geliyor. ÖHVPS'te bu satırların
  `islTur`'u transferin türü mü (HAVALE) yoksa `UCRET_KOMISYON_FAIZ` mı, doğrulanmalı. Kural ikisini de banka masrafı
  sayar: borç + karşı taraf boş + masraf sözcüğü (BSMV, KKDF, KOMİSYON, MASRAF, FAİZ; ÜCRET yalnız TAHSİLAT ile; maskede
  yalnız kısmi maske, tam "****" hesapta kart numarasıdır). Mock: Deniz'in kişiye havalesi.
- **Kredi taksiti (İP4-5):** düzenli kalemde `loan` yalnız `islTur=KREDI_ODEMESI` ile tanınır. Banka kredisi ödemesinin
  `islAmc` karşılığı yok (14 = borç verme/ödeme kişiler arası olabilir); bankaların taksit satırında hangi `islAmc`'yi
  gönderdiği doğrulanmalı. Kategori: `kredi-odemesi` (22.12.2026, K1'e eklendi; `KREDI_ODEMESI` → kesin kaynak).
- **Kesim günü harcaması (İP5-3):** kesim günü yapılan kart harcaması o dönemin ekstresine girer varsayıldı (`Cards:CutoffInclusive = true`, bankaya göre `Cards:CutoffInclusiveByBank`). Banka işlemi ertesi gün kaydederse sonraki ekstreye girer; bankalar bazında doğrulanmalı.
- **Bekleyen provizyon ve kullanılabilir limit (İP5-3):** 08 `kullanilabilirLimit`'in bekleyen provizyonları zaten düşmüş olduğu varsayıldı; kart önerisi bu değerden provizyonu bir daha düşmez. Mock'ta öyle (olağan provizyon dönem içi harcamada, ön provizyon ve 99'da görünen iptal adayı ayrıca). Gerçek bankada doğrulanmalı.
- **Kalan limit yedek hesabı (İP5-3):** 08'de `kullanilabilirLimit` yoksa toplam limit − (kalanEkstreBorcu + donemIciHareketToplami + bekleyen provizyon + ileriki dönem taksitleri); ileriki taksitler = `kalanToplamTaksitTutari` − bu dönemin taksit satırları (08 toplamı yoksa `card_installment_schedule` toplamı). Gerçek bankada kredi kartının `donemIciHareketToplami`'nın kalan ekstre borcunu ve ekstre ödemelerini içerip içermediği spesifikasyonda yazmıyor; doğrulanmalı. Mock (22.12.2026) yalnız son kesimden sonraki kesin hareketleri verir (ekstre ödemesi hariç, kalan borç hariç) ve kullanılabilir limiti görünen verilerden kurar: toplam − kullanılabilir = kalan ekstre + dönem içi + 99'daki provizyonlar + ileriki dönem taksitleri.
- **`kalanToplamTaksitTutari` kapsamı (İP5-3):** bu dönemin (ekstresi henüz kesilmemiş) taksitini içerip içermediği spesifikasyonda yazmıyor; doğrulanmalı. Mock'ta içerir (bu dönem + ileriki dönemler), yedek limit bu yüzden bu dönemin taksit satırlarını toplamdan düşer. Tam iade edilen taksitli alışverişin kalan taksitleri toplamdan ve plandan çıkar.
- **Gecikme faizi tahmini (İP5-3):** asgarinin ödenmeyen kısmına gecikme faizi (`card_late_*` kademesi) son ödemeden sonraki kesime kadar + BSMV/KKDF varsayıldı. Bankanın hesap yöntemi doğrulanmalı.
- **KMH faiz gün sayımı (İP5-4):** tahmin aylık oran / 30 × gün sonu eksi bakiye (Mock'la aynı); banka gün/365 × yıllık oran ya da başka bir sayım kullanabilir. Faizin gün sonu bakiyesine mi, gün içi en düşük bakiyeye mi işlediği ve tahakkuk günü (Mock: ay sonu; tahakkuk satırı yoksa dönem ay başından sayılır) doğrulanmalı.
- **KMH tahakkuk satırı (İP5-4):** bankanın faiz satırı `islTur=UCRET_KOMISYON_FAIZ` + açıklamada FAİZ, vergi satırları BSMV/KKDF sözcüğüyle tanınıyor (Mock kalıbı); gerçek bankanın açıklama kalıbı doğrulanmalı.
- **Taksitte vade farkı (İP5-5):** simülasyonda taksitli harcamanın toplam tutarı kullanıcıdan alınır (vade farkı dahil); bankaların taksitli alışverişte vade farkı uygulayıp uygulamadığı ve 08/09'da nasıl göründüğü bilinmiyor, otomatik vade farkı eklenmez.
- **KMH'li hesap (İP5-5):** KMH limitinin tutarı ÖHVPS'te yok; hesap şu ipuçlarından biriyle KMH'li sayılır: `hspTip=KREDILI_MEVDUAT_HESABI`, son bakiyede `krdHsp.kulKrdTtr` > 0 ya da `krdHsp` (`krdDhlGstr`) gelmesi, geçmişte eksi bakiye görüntüsü ya da bankanın KMH faiz satırı. Limit bilinmediği için "KMH limitine X kaldı" bilgisi verilmez, limit aşımı tahmin edilmez; KMH'siz hesapta eksi bakiye "ödeme başarısız olabilir". Mock: `krdHsp` yalnız KMH limiti olan hesapta (`kulKrdTtr` = kullanılan, `krdDhlGstr` her zaman "0") ve bu hesaplar `KREDILI_MEVDUAT_HESABI`; gerçek bankalarda vadesiz hesaba bağlı KMH'nin hangi `hspTip`'le geldiği, `krdHsp`'nin KMH kullanılmazken de gönderilip gönderilmediği ve `krdDhlGstr`'nin anlamı (bakiye KMH'yi içeriyor mu) doğrulanmalı.
- **Sanal ve ek kart borcu (S39, 30.12.2026):** `altKartTipi` S (sanal) kartın asıl kartla limiti ve borcu paylaştığı varsayıldı; ana sayfanın kart borcuna, yaklaşan ödemelere, karta öneriye ve tahmine girmez. Ek kart (E) toplamda kalır: bankanın ek kartı ayrı kart olarak, kendi 08 borcu ve limitiyle mi gönderdiği, yoksa borcun asıl kartın ekstresinde mi göründüğü (ikisi birden gelirse çift sayılır) spesifikasyonda yazmıyor; doğrulanmalı. Mock'ta sanal ve ek kart yok.
- **v2.0.1 farkları:** Sitede v2.0.1 yayınlanmış; v2.0.0 ile farkları kontrol edilmeli.

## Not

Bu proje bir bitirme projesidir. Gerçek banka bağlantısı yoktur; veri `mock-hhs/` üzerindeki sahte banka sunucusundan ve sentetik veriden gelir. Uygulama yalnızca okuma yapar, para hareketi başlatmaz ve yatırım tavsiyesi vermez.
