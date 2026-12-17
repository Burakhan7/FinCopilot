# İP4-3d ve sonrası – Yol planı (17 Aralık 2026 durumu)

> docs/ip4-ip5-plan.md'ye eklenecek. Tek geliştirici: Burakhan. Özellik dondurma **27 Aralık**, İP4/İP5 teslimi **1 Ocak 2027**, proje teslimi Haziran 2027.
> Kural: spesifikasyonda olmayan alan veya kural uydurulmaz. Emin olunmayan her şey **"doğrulanmalı"** diye işaretlenir. Mimari kararlar Burakhan'a sorulur.

> **Güncelleme (17.12.2026):** İP4-3d-11 **D10 ile çıkarıldı** (kategori sorusu yok). İP4-3d-9'dan sonra İP4-3d-9b eklendi (`ip4-3d-9b-mcc-yayilimi.md`). Çözücü formülü ve güncel takvim: `ip4-ip5-plan.md` İP4-3d. D1–D9 ilgili adımda sorulur.

---

## 1. Çelişkilerin değerlendirmesi: İP4-3d neyi yanlış ya da eksik varsayıyor?

| # | Çelişki | İP4-3d'deki varsayım | Gerçek durum ve etkisi | Plandaki düzeltme |
|---|---|---|---|---|
| 1 | 09 sorgu biçimi ve alanlar | Kart hareketleri Mock'taki alanlarla gelir. `FromCardIslTur` ile kart satırının tipi bulunur. | Spesifikasyonda `islemTuru`, `uyeIsyeri` ve `referansNo` **yok**. Bu yüzden kart tarafındaki "hareket tipi" `islemTuru`'na dayanamaz; `FromCardIslTur` spesifikasyonla çalışmaz. Sorgu tarihle değil `donemDegeri` ile yapılır. Yanıt bir ekstre zarfıdır (`hareketBilgileri` ve üst alanlar). | Kart tipi şu alanlardan türetilir: `borcAlacak`, `saticiKategoriKodu` (varsa), taksit alanları ve maskeli kelime. `FromCardIslTur` kaldırılır (İP4-3d-8). |
| 2 | `srlmYon` | Belirtilmemiş. Mock'ta "Y" azalan. | Ekteki özete göre A azalan, Y artan. Hesap hareketlerinde de aynı ters kullanım olabilir. Sıralama sayfalamayı etkiler: yanlış yön, ilk yüklemede eksik ya da yinelenen sayfa demek. | Mock ve istemci özete uydurulur, sözleşme testi eklenir. Hesap hareketleri için **doğrulanmalı** (İP4-3d-3). |
| 3 | Banka kartı 09 ve 08 | 2b eşleştirmesi Mock'la test edilebilir. | Mock banka kartı için 09 ve 08 sunmuyor. Bu yüzden 2b'nin test verisi yok. | Mock, banka kartı 09 hareketlerini hesaptaki `UYE_ISYERI_ISLEMLERI` satırlarıyla **tutarlı** üretir: aynı tutar, B yönü, tarih ±1 gün, farklı açıklama biçimi (İP4-3d-3). |
| 4 | 08 alanları | `card_statements`: dönem borcu, asgari, limit, kullanılan limit. `CardCycleCalculator` sonraki kesim ve son ödeme tarihini kendisi hesaplar. | Spesifikasyon `sonrakiHesapKesimTarihi`, `sonrakiSonOdemeTarihi`, `kalanEkstreBorcu`, `kalanAsgariOdemeTutari`, `kullanilabilirLimit`, `donemTaksitTutarBilgisi[]` gibi alanları **doğrudan** veriyor. Tutarlar `{tutar, paraBirimi}` biçiminde ve borç eksi işaretli. | Migration ve DTO güncellenir. Hesaplayıcı önce bankanın verdiğini kullanır, eksikse hesaplar. Kaynak açıklamaya yazılır (İP4-3d-5, -6). |
| 5 | Kota | "09 sorgusu da günde 4'e sayılır." | Özette kart hareketleri için günlük çağrı kuralı yok; sınır geçmiş `donemDegeri` aralığı. Plan bu konuda fazla temkinli olabilir, ama yanlış olduğu da kanıtlanmış değil. | **Doğrulanmalı.** Karar gelene kadar temkinli davranış korunur (Karar D6). |
| 6 | Banka kartı geçmişi ve 99 | 2b, 12 aylık ilk yüklemenin tamamını kapsar. | Banka kartı 09 yalnızca 0 ve -1 dönemlerini veriyor (yaklaşık 2 ay). Daha eski banka kartı harcamaları için **tek yol banka metni ayrıştırıcı**. Kredi kartındaki `99` provizyon satırları kesinleşince yeniden gelebilir: çift sayım riski. | Ayrıştırıcı "yedek" değil, eski aylar için **ana yol** sayılır. 99 için ayrı ele alış (Karar D1, D2). |
| 7 | Taksit tutarı (ek) | `amount` = işlem tutarı. | Taksitli satırda `islemTutari` **o dönemin taksiti**; toplam `toplamTaksitTutari`'nda. | `installments` türetimi ve iade eşleştirmesi bu alanlara göre yazılır (İP4-3d-10). |
| 8 | Pozitif dönem değerleri (ek) | Taksit takvimi `installments` tablosundan türetilir (İP5-6). | Kredi kartında 1…18 dönem değerleri büyük olasılıkla **gelecek dönemlere düşen taksitler**. Öyleyse İP5-6 bankanın verisiyle doğrudan beslenebilir. | **Doğrulanmalı.** Doğrulanırsa İP5-6 sadeleşir. |
| 9 | Senkron penceresi (ek) | `sync_jobs` tarih penceresi tutar. | Kart uçları tarih penceresiyle değil dönemle çalışıyor. | `sync_jobs`'a `donem_degeri` alanı eklenir; pencere alanları kart için boş kalır (İP4-3d-5). |
| 10 | Maskeleme (ek) | Kart açıklaması düz metin. | Faiz ve komisyon gibi kelimeler kartta maskeli. Hesapta ise kelimelerin ilk 3 hanesi maskeli olabiliyor. Normalizer ve model maskeli girdiyle karşılaşacak. | Mock maskeli örnek üretir. Maskeleme kendisi "banka masrafı" sinyali olarak kullanılır. Gerçek biçim **doğrulanmalı**. |

---

## 2. Yol planı

### 2.1 Takvim (17 Aralık – 1 Ocak)

| Tarih | Adımlar | Süre |
|---|---|---|
| 17 Ara | İP4-3d-0, İP4-3d-1 | 1 gün |
| 18 Ara | İP4-3d-2, İP4-3d-3 | 1 gün |
| 19 Ara | İP4-3d-4, İP4-3d-5 | 1 gün |
| 20 Ara | İP4-3d-6, İP4-3d-7 | 1 gün |
| 21 Ara | İP4-3d-8 | 1 gün |
| 22 Ara | İP4-3d-9, İP4-3d-10 | 1 gün |
| 23 Ara | İP4-4, İP4-5 | 1 gün |
| 24 Ara | İP4-6, İP5-3 | 1 gün |
| 25 Ara | İP5-4, İP5-5 (başlangıç) | 1 gün |
| 26 Ara | İP5-5 (bitiş), İP5-7 | 1 gün |
| **27 Ara** | **Özellik dondurma.** Tam test koşusu, hata düzeltme | 1 gün |
| 28–30 Ara | Yeni test setinin toplanıp etiketlenmesi, İP4-3d-12 (değerlendirme), İP4-7, İP5-8 raporları | 3 gün |
| 31 Ara – 1 Oca | CLAUDE.md ve docs güncellemesi, son push, teslim | 1 gün |

İP4-3d-11 (kişi transferi sorusu) ve İP5-6 **erteleme adayı**; ayrıntı Bölüm 3'te.

### 2.2 Adımlar

#### İP4-3d-0 · Bekleyen değişikliklerin commit'lenmesi
- **Amaç:** Yaklaşık 66 dosyalık değişikliği mantıklı parçalar halinde commit'lemek ve 9 commit'i push etmek. Yeni işe temiz bir tabandan başlamak.
- **Parçalar:** tümü. `test_real.csv` gitignore'da kalır; kişisel veri commit'lenmez.
- **Test:** `dotnet test`, ai-service pytest ve Mock pytest koşar, hepsi yeşil. CI yeşil.
- **Kabul:** `git status` temiz, uzak dal güncel.
- **Süre:** ¼ gün.
- **Commit (örnek bölme):** `api: işyeri listesi ve kurum adı kural aşamaları` · `ai-service: BERTurk modeli ve değerlendirme araçları` · `docs: İP4 ara sonuçları ve teşhis seti notu`

#### İP4-3d-1 · Mock 09'un spesifikasyona uydurulması (kredi kartı)
- **Amaç:** `GET /kartlar/{kartRef}/kart-hareketleri` uç noktasını özetteki Tablo 25'e uydurmak.
- **Mock HHS:**
  - Zorunlu parametre `donemDegeri`. Kredi kartında -12…18 ve 99. Geçersiz değerde 400 döner; hata kodu **doğrulanmalı**, şimdilik mevcut hata zarfı kullanılır.
  - Yanıt zarfı: `kartRef`, `donemDegeri`, `donemBaslangicTarihi`, `donemBitisTarihi`, `ekstreTuru`, `ekstreBorcu`, `asgariOdemeTutari`, `donemTaksitTutari`, `hesapKesimTarihi`, `sonOdemeTarihi`, `hareketBilgileri[]`.
  - Hareket alanları: `islemNo`, `islemTutari {tutar, paraBirimi}`, `orijinalIslemTutari`, `islemTarihi`, `borcAlacak`, `islemAciklamasi` (alışverişte yalnızca işyeri adı), `islemPuanBilgileri`, `toplamTaksitTutari`, `toplamTaksitSayisi`, `taksitDonemi`, `saticiKategoriKodu`.
  - Kaldırılanlar: `islemTuru`, `uyeIsyeri`, `referansNo`.
  - Varsayılan sayfa boyutu 100. Sıralama en yeniden eskiye.
  - Üreteçteki her işyeri şablonuna bir MCC verilir. Faiz, komisyon ve ücret satırlarında açıklama maskeli üretilir. Maske biçimi ayarlanabilir sabit olsun, çünkü gerçek biçim doğrulanmalı.
  - `99` provizyon satırları üretilir. Bir kısmı sonraki "kesinleşme"de 0 döneminde yeniden görünür. Aynı `islemNo` ile mi gelecekleri **doğrulanmalı**; Mock iki durumu da bir bayrakla üretebilmeli.
- **Test:** Mock sözleşme testleri ve fixture'lar güncellenir. Her dönem değeri için şema testi, geçersiz dönemde hata, sayfalama, alışveriş satırında MCC'nin varlığı, maskeli satır örneği.
- **Kabul:** Mock testlerinin tamamı yeşil. Sözleşme fixture'ı özetle alan alan aynı.
- **Süre:** ½–1 gün.
- **Commit:** `mock-hhs: kart hareketleri ÖHVPS v2.0.0 biçimine uyarlandı (donemDegeri, MCC, maskeleme)`

#### İP4-3d-2 · Mock 08'in (kart detayı) spesifikasyona uydurulması
- **Amaç:** Kart detayını spesifikasyondaki alanlarla vermek.
- **Mock HHS:** `toplamLimit`, `kullanilabilirLimit`, `donemIciHareketToplami`, `ekstreBorcu`, `kalanEkstreBorcu`, `asgariOdemeTutari`, `kalanAsgariOdemeTutari`, `hesapKesimTarihi`, `sonrakiHesapKesimTarihi`, `sonOdemeTarihi`, `sonrakiSonOdemeTarihi`, `nakitCekimLimiti`, `kalanToplamTaksitTutari`, `donemTaksitTutarBilgisi[]`. Tutarlar `{tutar, paraBirimi}`, borç eksi. Eski alanlar kaldırılır.
- **Tutarlılık:** 08'deki `ekstreBorcu` ile 09'daki 0 dönemi üst alanı aynı olmalı. `donemTaksitTutarBilgisi` ile pozitif dönemlerin taksit toplamları tutmalı.
- **Test:** şema, işaret (borç eksi), 08–09 tutarlılığı.
- **Süre:** ½ gün.
- **Commit:** `mock-hhs: kart detayı ÖHVPS v2.0.0 alanlarına uyarlandı`

#### İP4-3d-3 · Mock banka kartı 08/09 ve `srlmYon`
- **Amaç:** 2b eşleştirmesinin test edilebilmesi ve sıralamanın doğru olması.
- **Mock HHS:**
  - Banka kartı için 09: yalnızca 0 ve -1 dönemleri. Her `UYE_ISYERI_ISLEMLERI` hesap satırına karşılık bir kart hareketi üretilir: aynı tutar, B yönü, tarih 0 ya da +1 gün sapmalı, açıklama yalnızca işyeri adı, MCC'li.
  - %3–5 oranında **eşleşmeyen** satır üretilir (yalnız hesapta ya da yalnız kartta). Bu, gerçekte görülebilecek durumu taklit eder.
  - Banka kartı 08: limit alanları olmadan, spesifikasyonda banka kartı için hangi alanlar geliyorsa yalnızca onlar. **Doğrulanmalı.**
  - Banka kartının hangi hesaba bağlı olduğu: spesifikasyonda bir alan yoksa Mock iç tabloda tutar ama API'de **vermez**. .NET tarafı bağı eşleştirmeyle bulur.
  - `srlmYon`: özetteki anlam (A azalan, Y artan). Hesap hareketleri için de kontrol edilir; tersse düzeltilir. Spesifikasyondan doğrulanamazsa `docs/ohvps-hesap-bilgisi-referans.md`'ye not düşülür.
- **Test:** eşleşme oranı, eşleşmeyen satırların varlığı, sıralama yönü sözleşme testi (her iki uç).
- **Süre:** ½ gün.
- **Commit:** `mock-hhs: banka kartı kart hareketleri ve sıralama yönü düzeltmesi`

#### İP4-3d-4 · .NET istemcisi, DTO'lar ve fixture'lar
- **Amaç:** `IHhsClient` kart uçlarının yeni sözleşmeyi okuması.
- **Infrastructure:** `MockHhsClient` kart DTO'ları (`KartHareketleriDto`, `KartDetayDto`, `TutarDto`), `donemDegeri` parametresi, sayfalama (100), `srlmYon`.
- **Application:** senkron. Kredi kartı için ilk yüklemede -12…0, 99 ve pozitif dönemler (pozitifler, Karar D7'ye göre). Banka kartı için 0 ve -1. Zamanlı senkronda 0 ve 99 (Karar D6'ya bağlı).
- **Test:** sözleşme fixture'ları (Mock'tan alınan JSON) ile deserialization testleri; tutar işareti; integration testinde ilk yüklemenin tüm dönemleri çekmesi.
- **Bağımlılık:** -1, -2, -3.
- **Süre:** ½ gün.
- **Commit:** `api: kart uçları için ÖHVPS v2.0.0 DTO'ları ve dönem bazlı senkron`

#### İP4-3d-5 · Migration'lar
- **`card_transactions`:** `mcc` (char 4, null), `borc_alacak`, `donem_degeri`, `is_provisional` (bit), `total_installment_amount`, `total_installment_count`, `installment_period`, `orig_amount`/`orig_currency`, `matched_transaction_id` (null, 2b için), `category_reason` (nvarchar). Kaldırılan: `isl_turu`, `merchant_raw` (veri `description_raw`'a taşınır).
- **`transactions`:** `mcc` (null, 2b'den gelir), `merchant_name_clean` (null), `category_reason`, `match_source` (null/`card09`/`parser`).
- **`card_statements`:** 08 alanları (sonraki kesim ve son ödeme dahil), `kalan_*` alanları, `source` (`08`/`09`).
- **Yeni tablo:** `card_installment_schedule` (card_id, donem_degeri, amount). Karar D7'ye bağlı.
- **`sync_jobs`:** `donem_degeri` (null).
- **`mcc_categories`:** mcc (PK), category_id, is_precise (bit), source.
- **Test:** migration up/down, mevcut integration testleri, KVKK cascade testi yeni tablolarla.
- **Süre:** ½ gün.
- **Commit:** `api: kart alanları, MCC ve eşleştirme için veritabanı değişiklikleri`

#### İP4-3d-6 · İP5-2'nin yeni alanlara uyarlanması
- **Amaç:** `CardCycleCalculator` bankanın verdiği tarih ve tutarları kullansın; yalnızca eksikse hesaplasın.
- **Domain:** öncelik sırası: 08'deki `sonraki*` alanları → hesaplama (mevcut kural). Asgari ödeme: 08'deki `asgariOdemeTutari` ve `kalanAsgariOdemeTutari` → eşik kuralı. Açıklamaya kaynak yazılır: "bankadan" ya da "hesaplandı".
- **Test:** mevcut tablo testleri korunur. Ek olarak "08 değeri varken hesap yapılmaz", "08 değeri boşken hesaplanır", kısmi ödeme (`kalanEkstreBorcu` < `ekstreBorcu`).
- **Bağımlılık:** -4, -5.
- **Süre:** ½ gün.
- **Commit:** `api: kart döngüsü hesabı kart detayındaki banka tarihlerini önceliklendiriyor`

#### İP4-3d-7 · MCC tablosu ve MCC aşaması
- **Amaç:** Anlamı kesin MCC kodlarını kategoriye eşlemek.
- **Domain/Infrastructure:** `mcc_categories` seed'i, kamuya açık Visa/Mastercard listelerinden; kaynak README'de. `is_precise=true` yalnızca kesin kodlarda (5411, 5541/5542, 5812/5814, 4111/4121, 5912, 4900…). Geniş kodlar (5999, 5399, 7399…) `is_precise=false` ve modele ipucu olarak gider.
- **ai-service:** model girdisine MCC eklenir: açıklama + `[MCC:5411]` biçiminde ya da ayrı bir özellik. Dev setinde MCC'siz ve MCC'li skorlar ayrı raporlanır. Yeniden eğitim gerekiyorsa kısa tutulur.
- **Test:** seed tekilliği, kesin kodlar için olumlu testler, geniş kodda kural karar vermiyor.
- **Süre:** ½ gün.
- **Commit:** `api: MCC kategori eşleme tablosu ve MCC kural aşaması`

#### İP4-3d-8 · Hareket tipi yönlendirme ve kanıt birleştirme
- **Amaç:** Önce hareketin tipini bulmak, sonra tipe özgü zinciri çalıştırmak, kanıtları birleştirmek ve gerekçe yazmak.
- **Domain (`Enrichment/`):**
  - `MovementTypeClassifier`. Hesap tarafı: `islTur`, `islAmc`, `brcAlc`, kendi hesabı kontrolü. Kart tarafı: `borcAlacak`, MCC, taksit alanları, maskeli kelime. **`islemTuru` kullanılmaz.**
  - 14 tip İP4-3d'deki gibi kalır. Kart tipleri: alışveriş, alacak/iade, ödeme, taksit, banka masrafı, nakit çekim (MCC 6010/6011 ise; **doğrulanmalı**).
  - `EvidenceResolver`. Her aşama `(kategori, güven, kaynak)` döner. Kesin kaynaklar kazanır. Liste ve MCC uyuşursa güven yükselir; çelişirse liste kazanır ama `lowConfidence=true` olur. Model en son.
  - Her harekete `category_reason` yazılır, örneğin "MCC 5411 + liste: Migros". Kaynağı `user` olan hareket hiçbir aşamada ezilmez.
- **Kaldırılan:** `FromCardIslTur`.
- **Test:** her tip için en az 3 olumlu ve 1 olumsuz test. Çelişki durumu, uyuşma durumu, kullanıcı kuralının önceliği. RuleEval aracı yeni çözücüyle çalışır.
- **Süre:** 1 gün.
- **Commit:** `api: hareket tipi yönlendirme, kanıt birleştirme ve kategori gerekçesi`

#### İP4-3d-9 · 2b eşleştirmesi ve banka metni ayrıştırıcı
- **Amaç:** Banka kartı harcamasında tek kayıt tutmak ve en zengin bilgiye ulaşmak.
- **Application:** `DebitCardMatcher`. Hesap hareketi (`UYE_ISYERI_ISLEMLERI`, B) ↔ banka kartı 09 hareketi: aynı tutar, B yönü, ±1 gün (Karar D4). Birden çok aday varsa en yakın tarih seçilir; eşitlik sürüyorsa eşleştirme yapılmaz ve satır ayrıştırıcıya gider. Eşleşirse hesap hareketine `mcc`, `merchant_name_clean` ve `match_source=card09` yazılır, kart satırına `matched_transaction_id`. **Eşleşen kart satırı harcama toplamlarına ayrıca girmez.**
- **Domain:** `BankDescriptionParser`. "POS SATIŞ … İŞYERİ: X PROV: …" gibi kalıplardan işyeri adını çıkarır; `match_source=parser`. Kalıplar banka başına bir tabloda tutulur. Teşhis setindeki bankanın kalıbı ilk örnek olur.
- **Test:** tam eşleşme, iki aday, tarih +2 gün (eşleşmez), eşleşmeyen kart satırı, eşleşmeyen hesap satırı, 0/-1 döneminden eski hesap satırının ayrıştırıcıya gitmesi. Ayrıştırıcı için 20+ tablo testi. Çift sayım testi: harcama toplamı, eşleştirmeden önce ve sonra aynı.
- **Süre:** 1 gün.
- **Commit:** `api: banka kartı hareket eşleştirmesi ve banka metni ayrıştırıcı`

#### İP4-3d-10 · KK ödemesi, iade ve taksit eşleştirmeleri
- **Amaç:** Gideri doğru saymak.
- **Application:**
  - Hesaptaki `KK_ODEMESI` ↔ kartın `borcAlacak=A` ödeme satırı (tutar, ±2 gün). İkisi de transfer sayılır, gider değil.
  - Kart iadesi (A, alışveriş benzeri) ↔ orijinal alışveriş (aynı işyeri, tutar ≤ orijinal, 90 gün içinde) → aynı kategori, gideri düşürür.
  - Taksit: `islemTutari` dönem taksitidir. Kategori ilk alışverişten gelir. `installments` toplam alanlardan türetilir.
  - 99 provizyon: Karar D1'e göre.
- **Test:** her eşleştirme için olumlu, olumsuz ve sınır testleri. Aylık harcama toplamında KK ödemesinin yer almaması.
- **Süre:** ½–1 gün.
- **Commit:** `api: kredi kartı ödemesi, iade ve taksit eşleştirmeleri`

#### İP4-3d-11 · Düzenli kişi transferine soru (erteleme adayı)
- **Amaç:** Aynı `krsUnvan`'dan yaklaşık aylık gelen ya da giden paranın amacını kullanıcıya bir kez sormak ("burs/harçlık/kira mı?"). Cevap kullanıcı kuralı olur.
- **Parçalar:** İP4-5'in çıktısını kullanır. `pending_questions` tablosu, `GET /questions` ve `POST /questions/{id}/answer`. Mobil ekran Ocak'ta.
- **Süre:** ½ gün.
- **Commit:** `api: düzenli kişi transferleri için kullanıcı sorusu`

#### İP4-3d-12 · Dört bölümlü değerlendirme (dondurmadan sonra)
- **Bölümler:**
  1. Teşhis seti, MCC'siz alt sınır.
  2. Teşhis setinin kart satırları ÖHVPS biçimine dönüştürülmüş hali (açıklamadan işyeri adı çıkarılır).
  3. Mock'tan MCC'li sentetik veri.
  4. Yeni test setinde "ilk gün" ve "K6 düzeltmesinden sonra" (her kullanıcının ilk %20 düzeltmesi kural olur, kalan %80'de ölçülür).
- **Raporlama:** hata analizi hareket tipine göre kırılır.
- **Çıktı:** `docs/degerlendirme/ip4-sonuclar.md` güncellenir.
- **Süre:** 1 gün.
- **Commit:** `ai-service: dört bölümlü kategorizasyon değerlendirmesi`

#### İP4-4 · Senkron sonrası otomatik kategorizasyon
- Mevcut plandaki gibi (Hangfire işi, ai-service istemcisi, ai-service kapalıyken senkron başarısız olmaz). Ek olarak sıra şöyle: eşleştirmeler (-9, -10) → tip → çözücü → model.
- **Test:** E2E'de "senkron sonrası hareketlerin ≥%95'i kategorili" ve "çift sayım yok".
- **Süre:** ½ gün.
- **Commit:** `api: senkron sonrası eşleştirme ve kategorizasyon işi`

#### İP4-5 · Düzenli kalem tespiti
- Mevcut plandaki gibi. Ek olarak: eşleşmiş banka kartı satırları tek kayıt olarak sayılır; taksitler düzenli kalem olmaz (zaten takvimde).
- **Süre:** ½ gün.
- **Commit:** `api: tekrarlayan kalem tespiti`

#### İP4-6 · API uçları
- Mevcut plandaki gibi. Ek olarak: yanıtlarda `categoryReason`, `lowConfidence` ve `mcc`; `GET /transactions?lowConfidence=true` filtresi.
- **Süre:** ½ gün.
- **Commit:** `api: işlem listesi, kategori düzeltme, harcama dağılımı ve düzenli kalem uçları`

#### İP5-3 · Kart önerisi ve kart ödeme planı
- Mevcut plandaki gibi. Ek olarak: `kullanilabilirLimit` ve `sonrakiHesapKesimTarihi` 08'den gelir. Kesim günü kuralı hâlâ **doğrulanmalı**.
- **Süre:** ½ gün.
- **Commit:** `api: kart önerisi ve kart ödeme planı`

#### İP5-4 · KMH kurtarma
- Mevcut plandaki gibi. ½ gün.
- **Commit:** `api: KMH kullanım tespiti ve kurtarma önerisi`

#### İP5-5 · Nakit akışı tahmini
- Mevcut plandaki gibi. Ek olarak: gelecekteki kart ödemeleri pozitif dönemlerden ya da `donemTaksitTutarBilgisi`'nden alınır (Karar D7). Değişken harcamada KK ödemesi ve eşleşmiş banka kartı satırları bir kez sayılır.
- **Süre:** 1–1½ gün.
- **Commit:** `api: nakit akışı tahmini, günlük harcama limiti ve harcama simülasyonu`

#### İP5-6 · Taksit takvimi ve gelecek yükümlülükler (erteleme adayı)
- Pozitif dönemler doğrulanırsa doğrudan bankanın verisinden okunur, ½ gün. Doğrulanmazsa `installments`'tan türetilir.
- **Commit:** `api: taksit takvimi ve gelecek yükümlülükler`

#### İP5-7 · Uyarı kuralları
- Kesin olan ilk üç kural. Son ödeme tarihi 08'deki `sonOdemeTarihi`'nden. ½ gün.
- **Commit:** `api: uyarı kuralları ve uyarı uçları`

#### İP5-8 · Değerlendirme ve rapor (dondurmadan sonra)
- Mevcut plandaki gibi. ½ gün.
- **Commit:** `docs: kural motoru test sonuçları`

### 2.3 Ocak – Haziran 2027 (kaba fazlar)

| Dönem | Faz | İçerik | Çıktı |
|---|---|---|---|
| Ocak | Mobil entegrasyon | Bağlı banka, işlemler, kategori düzeltme, düşük güven kuyruğu, düzenli kalem onayı, kişi transferi sorusu (İP4-3d-11 ertelendiyse burada), kart ve KMH ekranları | Uçtan uca demo |
| Şubat | Ertelenenler ve sağlamlaştırma | İP5-6 (ertelendiyse), çok bankalı ayrıştırıcı kalıpları, ikinci test seti (başka banka) | Değerlendirme v2 |
| Mart | İP6 – Sohbet katmanı (yerel) | Yerel LLM ile araç çağırma (`/internal/tools/*`), rakam doğrulama, PII maskeleme, 50–100 soruluk değerlendirme seti | Sohbet ekranı, doğruluk ve halüsinasyon tablosu |
| Nisan | Proaktif özellikler + İP7 | Bildirim (FCM), sabah brifingi, kazanç sayacı; federe öğrenme prototipi (`category_corrections` verisiyle) | Proaktif uygulama |
| Mayıs | Test ve cilalama | Yük ve güvenlik testleri, UI cilası. **Yeni özellik yok** | Sürüm adayı |
| Haziran başı | Teslim | Final rapor, sunum, demo videosu | Jüri |

---

## 3. 27 Aralık'a sığacak asgari kapsam (MVP kesiti)

| Kesin yapılmalı | Neden |
|---|---|
| İP4-3d-0…-10 | Spesifikasyona uyum ve doğru gider hesabı. Bunlar olmadan İP5 çıktıları yanlış veriye dayanır. |
| İP4-4, İP4-5, İP4-6 | Otomatik kategorizasyon ve düzenli kalemler. İP5-5 bunlara bağlı. |
| İP5-3, İP5-4, İP5-5, İP5-7 (ilk üç kural) | İP5'in "bitti" ölçütü. `/overview` günlük limiti. |

| Ertelenebilir | Ertelemenin bedeli |
|---|---|
| İP4-3d-11 (kişi transferi sorusu) | Burs, harçlık ve kira transferleri "kişiye transfer" olarak kalır; yalnızca elle düzeltme ile çözülür. İP4 skorunda gelir kategorilerinde düşüş. Raporda "Ocak'ta" diye yazılır. |
| İP5-6 (ayrı taksit uç noktası) | İP5-5 taksitleri yine de içerir; yalnızca ayrı liste ucu ve ekranı olmaz. Bedeli küçük. |
| İP5-7'deki fiyat artışı ve maaş gelmedi uyarıları | Planda zaten "zaman kalırsa". Bedel yok. |
| Model yeniden eğitimi (MCC girdisiyle) | MCC kural aşaması kesin kodları zaten çözer. Model yalnızca MCC'siz girdiyle çalışır; geniş kodlarda biraz kayıp olur. |
| Çok bankalı ayrıştırıcı kalıpları | Şimdilik yalnızca teşhis setindeki bankanın kalıbı. Başka bankanın eski banka kartı satırları modele kalır. |

**Sıkışırsa ilk kesilecek sıra:** İP4-3d-11 → İP5-6 → model yeniden eğitimi → İP4-3d-10'daki iade eşleştirmesi (KK ödemesi eşleştirmesi **kesilmez**).

---

## 4. Burakhan'ın karar vermesi gerekenler

| # | Konu | Seçenekler | Artı / eksi | Öneri |
|---|---|---|---|---|
| D1 | **99 provizyon hareketleri** | A) Hiç kaydetme · B) `is_provisional=true` ile kaydet, raporlarda "bekleyen" diye ayrı göster, kesinleşince eşleşen satırla değiştir · C) Kesin hareket gibi kaydet | A: basit, ama son birkaç günün harcaması görünmez. B: doğru ve güncel, eşleştirme (tutar + işyeri + tarih) gerekir. C: çift sayım riski. | **B**. Kesinleşmede `islemNo` aynı kalıyorsa eşleştirme kolay; doğrulanmalı. |
| D2 | **Banka kartının eski ayları** (0/-1 öncesi) | A) Yalnızca ayrıştırıcı + model · B) Eski aylar "zenginleştirilmemiş" diye işaretlenir, kullanıcıya gösterilmez · C) Zamanla birikir: her ay 0/-1 çekildikçe geçmiş zenginleşir, eskiler ayrıştırıcıyla | A: tutarlı ama daha düşük doğruluk. B: veri kaybı. C: A ile aynı, artı ileriye dönük her ay tam bilgi. | **C** (pratikte A + zamanla dolma). |
| D3 | **Kart detayındaki tarihler** | A) 08'den gelen tarihler öncelikli, eksikse hesap · B) Hep hesapla, 08'i yalnızca karşılaştır · C) Yalnızca 08 | A: doğru ve sağlam. B: banka tatil kaydırmasını kaçırır. C: alan boşsa çıktı olmaz. | **A** |
| D4 | **Eşleştirme pencereleri** | 2b: ±0 / ±1 / ±2 gün. KK ödemesi: ±1 / ±2 / ±3 gün. İade: 30 / 90 / 180 gün. | Dar pencere yanlış eşleşmeyi azaltır ama kaçırma artar. Geniş pencerede tersi. | 2b **±1**, KK ödemesi **±2**, iade **90 gün**. Değerler config'te tutulur, Mock'taki sapmayla ayarlanır. |
| D5 | **Güven değerleri** | A) Sabit tablo (kullanıcı 1,0 · islAmc/islTur 0,95 · liste+MCC uyuşma 0,95 · liste 0,85 · MCC 0,85 · model = olasılık) · B) Değerlendirmeyle kalibre edilir · C) Yalnızca kaynak tutulur, güven tutulmaz | A: basit, açıklanabilir. B: daha doğru, ama veri az. C: `lowConfidence` hesaplanamaz. | **A** şimdi; Şubat'ta B. `lowConfidence` eşiği 0,60. |
| D6 | **Kart uçlarında kota** | A) Günde 4'e say (temkinli) · B) Sayma, yalnızca dönem sınırı · C) Ayrı sayaç, günde 4 | A: güvenli, ama banka kartı ekleyince kota daralır. B: spesifikasyonla uyumlu olabilir, ama yanlışsa gerçek bankada hata alınır. C: orta yol. | Doğrulanana kadar **C**. |
| D7 | **Pozitif dönemler (1…18)** | A) Çek, `card_installment_schedule`'a yaz · B) Çekme, `installments`'tan türet · C) İkisini birden yap, karşılaştır | A: bankanın kesin verisi. B: ek sorgu yok. C: doğrulama için iyi, ama iş fazla. | Anlamı doğrulanırsa **A**; doğrulanmazsa **B**. |
| D8 | **Yeni test seti** | A) Kredi kartı ekstresi (2–3 arkadaştan, farklı banka) + bir başka dönemden hesap hareketleri, 300+ satır · B) Yalnızca kendi farklı dönemin · C) Sentetik | A: ÖHVPS'e en yakın biçim ve kullanıcı çeşitliliği. B: kolay ama aynı banka, aynı kişi. C: başarı kararı için geçersiz. | **A**. Etiketleme kurallar dondurulduktan **sonra** yapılır; set modele ve kurallara kapalı tutulur. |
| D9 | **MCC eşleme kaynağı** | A) Visa merchant data standards · B) Mastercard quick reference · C) Açık bir GitHub derlemesi | A ve B resmi ama formatları farklı. C hızlı, ama lisans kontrolü gerekir. | **A + B karşılaştırması**, yalnızca kesin kodlarda; kaynak README'ye yazılır. |

---

## 5. Doğrulanması gerekenler

1. Maskelemenin gerçek biçimi: kartta faiz ve komisyon nasıl maskeleniyor (`*****`? `XXX`?), hesapta "ilk 3 hane" kuralı tam olarak nedir.
2. `islAcklm`'nin ekstre metniyle birebir aynı olup olmadığı. Spesifikasyon "yansıtmalıdır" diyor, ama banka uygulaması farklı olabilir.
3. Banka kartının hangi hesaba bağlı olduğunu gösteren bir alan var mı (08 veya kart listesi 07)?
4. Banka kartı için 08'de hangi alanlar dolu geliyor?
5. Kart uçlarında günlük sorgu sınırı (D6).
6. Pozitif dönem değerlerinin anlamı (D7) ve `99` satırlarının kesinleşmede `islemNo`'yu koruyup korumadığı (D1).
7. `srlmYon` anlamı; hesap hareketlerinde A/Y.
8. `borcAlacak=N`'nin kartta hangi durumlarda kullanıldığı.
9. Nakit çekim kart satırında MCC'nin (6010/6011) gelip gelmediği.
10. Geçersiz `donemDegeri` için hata kodu.
11. v2.0.1 / v2.1.0 sürümlerinde kart alanlarında değişiklik var mı.
12. Ön provizyon kullanan MCC'ler (5542, 7011, 3501–3999, 7512, 3351–3441) ve kesin tutarın provizyondan düşük gelmesi (D1 eki; kaynak kök README).
13. Önceki listeden açık kalanlar: kesim günü kuralı, son ödemenin hafta sonuna kayması, asgari ödeme eşiğinin limit tanımı, faiz hesabı sadeleştirmesinin farkı.

---

## 6. Riskler

| Risk | Olasılık / etki | Azaltma |
|---|---|---|
| 10 günde 20'ye yakın adım; tek geliştirici | Yüksek / yüksek | Bölüm 3'teki kesme sırası. Her gün sonunda yeşil test ve commit. İP4-3d-11 ve İP5-6 baştan erteleme adayı. |
| Mock'u spesifikasyona uyarlarken mevcut .NET testlerinin kırılması | Yüksek / orta | Önce fixture güncellenir (-1…-3), sonra DTO (-4). Aynı gün içinde kırık bırakılmaz. Integration testleri adım sonunda koşar. |
| Eşleştirmede yanlış eşleşme ya da çift sayım | Orta / yüksek | "Toplam değişmez" testi, belirsiz eşleşmede eşleştirmeme kuralı, pencereler config'te. |
| Spesifikasyon belirsizlikleri (Bölüm 5) | Orta / orta | Davranış bayrakla değiştirilebilir (Mock ve config). Raporda varsayım olarak yazılır. |
| Yeni test setinde de hedefin (0,90) tutmaması | Orta / orta | Dört bölümlü rapor; "K6 sonrası" sonucu ve hareket tipine göre hata analizi. Hedef tutmazsa nedenleri raporlanır; plan zaten buna izin veriyor. |
| Test setinin kurallara sızması (aşırı uyum) | Orta / yüksek | Kurallar dondurulmadan yeni set açılmaz. Teşhis seti yalnızca ayrıştırıcı kalıbı için kullanılır, başarı kararında kullanılmaz. |
| MCC listesinin lisans ve doğruluk sorunu | Düşük / düşük | Yalnızca kesin kodlar; iki kaynakla karşılaştırma; kaynak README'de. |
| GPU (6 GB) ve yeniden eğitim süresi | Düşük / orta | Yeniden eğitim ertelenebilir (Bölüm 3). MCC kural aşaması modelden bağımsız çalışır. |
| Push edilmemiş 9 commit ve 66 dosya | Orta / yüksek | İP4-3d-0 bugün yapılır. |
