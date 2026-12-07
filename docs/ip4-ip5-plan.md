# İP4 + İP5 Uygulama Planı (Claude Code için)

> Proje: FinCopilot · Hazırlanma: 4 Aralık 2026 · Son teslim: 1 Ocak 2027 (14. hafta)
> İlke: **LLM konuşur, backend hesaplar, kural motoru karar verir.**
> Bu dosya `docs/ip4-ip5-plan.md` olarak repoya konur. Claude Code adım adım bu planı izler.

## 0. Claude Code için çalışma talimatı

1. Önce şunları oku: `CLAUDE.md`, `docs/backend-fonksiyon-listesi.md`, `docs/veritabani.md`, `docs/mimari.md`, `docs/mock-veri-parametreleri.md`, `docs/ohvps-hesap-bilgisi-referans.md`.
2. **Kod yazmadan önce Bölüm 1'deki kararları Burakhan'a sor.** Her biri için seçenekleri, kısa artı/eksiyi ve önerini ver. Cevap gelmeden ilgili adıma geçme. Kararları `CLAUDE.md` → "Alınan kararlar" tablosuna ekle.
3. Adımları sırayla yap. Her adımın sonunda testleri çalıştır. Testler geçmeden "bitti" deme.
4. Her adımı ayrı commit yap. Commit mesajları Türkçe ve kısa olsun (örnekler adımlarda var).
5. Spesifikasyondan ya da resmi kaynaktan doğrulanamayan bir kural çıkarsa uydurma. "Doğrulanması gerekenler" listesine ekle (Bölüm 5) ve Burakhan'a bildir.
6. Bu iki iş paketi paralel yürür:
   - **İP4** (Mehmet): `ai-service` ve kategorizasyon.
   - **İP5** (Burakhan): .NET kural motoru.
   - Ortak noktalar: kategori tablosu (İP4-1) ve düzenli kalemler (İP4-5). İP5'teki tahmin modülü (İP5-5) bunları kullanır. Bu ikisi bitmeden İP5-5'e geçme.

### Takvim

| Hafta | Tarih | İP4 | İP5 |
|---|---|---|---|
| 10 | 30 Kas – 6 Ara | Kararlar, İP4-1, İP4-2 | Kararlar, İP5-1, İP5-2 |
| 11 | 7 – 13 Ara | İP4-3, İP4-4, İP4-5, İP4-6 | İP5-3, İP5-4 |
| 12 | 14 – 20 Ara | İP4-7 (değerlendirme) | İP5-5, İP5-6, İP5-7 |
| 13 | 21 – 27 Ara | Hata düzeltme, mobil entegrasyon desteği | İP5-8, değerlendirme. **Özellik dondurma** |

---

## 1. Önce sorulacak kararlar

### İP4 kararları

| # | Konu | Seçenekler | Öneri |
|---|---|---|---|
| K1 | **Kategori listesi.** Dokümandaki seed listesi (14 kategori) ile Mock HHS üretecindeki kategoriler (market, yeme_icme, akaryakit, ulasim, giyim, elektronik, saglik_kozmetik, eglence, ev_yasam, seyahat + kira, aidat, fatura, abonelik…) uyuşmuyor. | A) Dokümandaki 14 kategori · B) Birleşik liste, iki seviyeli (aşağıda) | **B**. Mock'taki etiketlerle birebir eşlenebilir olmalı, yoksa değerlendirme yapılamaz. |
| K2 | **Kategorizasyon nerede çalışacak?** | A) Hepsi `ai-service`'te (dokümandaki çizim) · B) Kesin kurallar (kendi hesapları arası transfer, islAmc, islTur, işyeri eşleştirme) .NET'te; yalnızca ML ve LLM `ai-service`'te | **B**. `merchant_aliases` ve kullanıcı kuralları DB'de duruyor, `ai-service` ise DB'ye erişemiyor. Kural aşamaları ağ çağrısı yapmadan, test edilebilir şekilde çalışır. |
| K3 | **ML modeli** | A) TF-IDF (karakter n-gram) + LogisticRegression · B) LinearSVC · C) BERTurk gibi transformer | **A**. Hızlı, güven skoru (olasılık) verir, CPU'da çalışır, 4 haftaya sığar. |
| K4 | **LLM yedeği İP4'te mi?** | A) Şimdi Gemini ile, bayrakla açılıp kapanır · B) İP6'ya bırak, şimdilik `diger` ve düşük güven | **A**, ama `Llm:Enabled=false` varsayılan. Anahtar yoksa sistem çalışmaya devam eder. |
| K5 | **Tekrarlayan kalem tespiti nerede?** | A) `ai-service` (doküman) · B) .NET Application katmanı (deterministik) | **B**. Veri DB'de, kurallar deterministik, xUnit ile test edilir. |
| K6 | **Kullanıcı düzeltmesi kapsamı** | A) Yalnızca o işlem · B) "Bu işyerinin hepsine uygula" seçeneğiyle kullanıcıya özel kural (`user_category_rules`) · C) Global `merchant_aliases`'a yaz | **B**. Global yazmak bir kullanıcının hatasını herkese yayar. Düzeltmeler İP7 (federe öğrenme) için `category_corrections` tablosuna da kaydedilir. |
| K7 | **Etiketli değerlendirme verisi** | A) Yalnızca Mock üretecinden otomatik etiket · B) Otomatik etiket + elle yazılmış, şablon dışı 200–300 açıklamalık test seti | **B**. Sentetik açıklamalar az sayıda şablondan üretildiği için yalnızca A ile F1 yapay olarak yüksek çıkar. Elle yazılan seti Mehmet etiketler/kontrol eder. |

K1 için önerilen birleşik liste. `slug` (üst kategori), `is_income` işaretli olanlar gelir:

```
Gider:  market, yeme-icme, akaryakit, ulasim, giyim, elektronik, saglik-kozmetik, eglence,
        ev-yasam, seyahat, abonelik, fatura (alt: elektrik, dogalgaz, su, telefon-internet),
        kira, aidat, egitim, vergi-sgk, banka-masrafi (faiz, BSMV, ücret dahil),
        kredi-karti-odemesi, nakit-cekim, transfer-giden, diger
Gelir:  maas, burs-harclik, serbest-gelir, transfer-gelen, iade, diger-gelir
Nötr:   kendi-hesaplari-arasi
```

### İP5 kararları

| # | Konu | Seçenekler | Öneri |
|---|---|---|---|
| K8 | **Faiz ve oran parametreleri nerede tutulacak?** | A) `appsettings` · B) Yürürlük tarihli DB tablosu `financial_parameters` (Mock'taki `params.py` değerleriyle seed) | **B**. Oranlar her ay değişebiliyor. Geçmiş hesaplar o tarihteki oranla yapılır. |
| K9 | **Oran birimi** | `UserSettings` yorumunda "Yıllık oranlar" yazıyor, TCMB oranları ise aylık. | Hepsi **aylık** saklansın, yorum düzeltilsin. Onay al. |
| K10 | **KMH faizine BSMV/KKDF eklensin mi?** | Mock'ta varsayım olarak eklendi, doğrulanmadı. | Varsayılan olarak ekle, bayrakla kapatılabilsin. "Doğrulanması gerekenler"e yaz. |
| K11 | **Değişken harcama tahmini** | A) Son 90 günün günlük ortalaması (düzenli kalemler ve transferler hariç) · B) Haftanın gününe göre ortalama · C) İstatistiksel model (Prophet vb.) | **A**. Açıklanabilir. B ileride eklenebilir. |
| K12 | **Maaş günü** | A) Yalnızca `user_settings.payday_day` · B) `salary` tipli düzenli kalemden otomatik, kullanıcı ayarı önceliklidir | **B** |
| K13 | **Hangi uyarılar İP5'te?** | Aday liste: son ödeme yaklaşıyor ve bakiye yetersiz · 7 gün içinde eksiye düşme · KMH kullanımı · abonelik fiyat artışı · beklenen maaş gelmedi | İlk üçü kesin. Son ikisi zaman kalırsa. |
| K14 | **Güvenli tampon (buffer)** | Sabit TL · net gelirin %'si · kullanıcı ayarı | Varsayılan 1.000 TL, `user_settings.safety_buffer` ile değiştirilebilir. |

---

## 2. İP4 – İşlem kategorizasyonu ve tekrarlayan kalem tespiti

**Başarı ölçütü:** Elle yazılmış test setinde kaskadın tamamı **macro-F1 ≥ 0,90**. Düzenli kalem tespitinde sentetik personalar üzerinde precision ve recall raporlanır.

### İP4-1 · Kategori seed'i ve tablolar (.NET)
- K1'e göre `categories` seed'i. Migration ile, `HasData` ya da açılışta upsert. Slug sabit, `name_tr`, `icon`, `is_income`, `sort_order`.
- Yeni tablolar:
  - `user_category_rules` (id, user_id, match_key, category_id, created_at).
  - `category_corrections` (id, user_id, transaction_kind (account/card), transaction_id, old_category_id, new_category_id, description_normalized, created_at). Bu tablo İP7'nin veri kaynağıdır.
- `merchants` / `merchant_aliases` seed'i: Mock üretecindeki işyeri şablonlarından türet (MIGROS, A101, BIM, SHELL, NETFLIX…). Her işyeri için `default_category_id` ver. Desen tipi `prefix` ya da `regex`.
- Test: seed sayısı, slug'ların tekilliği, kullanıcı silinince bu tablolardaki kayıtların cascade ile silinmesi (KVKK testi genişletilir).
- Commit: `api: kategori seed'i, kullanıcı kuralları ve düzeltme kaydı tabloları`

### İP4-2 · Açıklama normalizasyonu ve kural aşamaları (.NET, Application/Enrichment)
- `DescriptionNormalizer`:
  - Büyük harfe çevir, Türkçe karakterleri katla (İ→I, Ş→S…).
  - Rakam bloklarını, terminal ve şube numaralarını, il/ilçe adlarını (Mock'taki DISTRICTS + yaygın iller) ve `TR` son ekini sil.
  - `*`'dan sonrasını ayrı token yap, gereksiz boşlukları at.
  - Örnek: `"MIGROS 4521 KADIKOY TR"` → `"MIGROS"`.
- `CategorizationPipeline`. Sıra önemli; ilk eşleşen kazanır:
  1. **Kendi hesapları arası:** `HESAPLARIM ARASI`, karşı taraf adı kullanıcının adı, ya da aynı tutar ve ±1 dk içinde kullanıcının başka hesabına giriş → `kendi-hesaplari-arasi` (kaynak `rule`, güven 1,0).
  2. **Kullanıcı kuralı** (`user_category_rules`) → kaynak `user`.
  3. **islAmc** eşlemesi. Kodlar `docs/ohvps-hesap-bilgisi-referans.md`'den alınır, uydurma: 01/02/03 → kira, 05 → maas, 10 → egitim (gider) ya da burs-harclik (gelir, yöne göre), 11 → aidat, 16 → vergi-sgk, 19 → saglik-kozmetik, 22 → eglence… Kaynak `islAmc`.
  4. **islTur** eşlemesi: KURUM_FATURA_ODEMESI → fatura (alt kategori karşı taraf adından), SGK_ODEMESI/VERGI_ODEMESI → vergi-sgk, UCRET_KOMISYON_FAIZ → banka-masrafi, KK_ODEMESI → kredi-karti-odemesi, PARA_CEKME → nakit-cekim. Kart tarafında FAIZ/VERGI/UCRET satırları → banka-masrafi. Kaynak `islTur`.
  5. **İşyeri eşleştirme** (`merchant_aliases`) → `merchant_id` + işyerinin varsayılan kategorisi. Kaynak `alias`.
  6. Kalanlar toplu olarak **ai-service**'e gider (İP4-4).
- Kurallar `transactions` ve `card_transactions`'a `category_id`, `category_source`, `category_confidence`, `merchant_id` yazar.
- Kararlılık: `category_source = 'user'` olan bir işlem hiçbir aşamada ezilmez.
- **Uygulamada netleşenler (İP4-2):** islAmc'de ayrıca 06 gelen → serbest-gelir, 21 şans oyunu → eglence; 04/07/09/14/15 gibi geniş kodlar ML'e. Kartta alışveriş satırının iadesi (A) → iade. Kural tutmayan pazar yeri işlemlerinde sadece `merchant_id` yazılır. Prefix kalıp sınırı: ardından harf/rakam gelmemeli (BILETIX ✓ BILETIX.COM).
- Test: her kural için en az 3 olumlu ve 1 olumsuz birim testi. Normalizer için 20+ örnek tablo testi.
- Commit: `api: açıklama normalizasyonu ve kural tabanlı kategorizasyon`

### İP4-3 · ai-service iskeleti ve ML modeli (Python)
- Yapı:
  ```
  ai-service/
    app/main.py            FastAPI, /health, /categorize
    app/config.py          SERVICE_KEY, MODEL_PATH, LLM_ENABLED, GEMINI_API_KEY
    app/categorizer.py     model yükleme, tahmin, eşik
    app/llm_fallback.py    (K4) Gemini, kapalıysa no-op
    app/schemas.py
    train/build_dataset.py Mock etiketleri + elle set → CSV
    train/train.py         TF-IDF char(2-5) + word(1-2) → LogisticRegression, joblib
    eval/evaluate.py       aşama bazlı ve bütün kaskad macro-F1, karışıklık matrisi
    data/                  labels_synthetic.csv, holdout_manual.csv (git'e girer, küçük)
    models/                categorizer.joblib (git'e girmez; train ile üretilir)
    tests/                 pytest
    Dockerfile, requirements.txt + requirements.lock (mock-hhs ile aynı kilit yöntemi), README.md
  ```
- **Etiketli veri (K7):**
  - `mock-hhs`'e bir dışa aktarım betiği ekle: `mock-hhs/scripts/export_labels.py`. Üretecin bildiği gerçek kategoriyi (CATEGORIES anahtarı, sabit ödemeler, abonelikler) K1 listesine eşleyip `description, counterparty, islTur, islAmc, direction, kanal, amount, label` CSV'si üretsin.
  - Üreteç etiketi tutmuyorsa yalnızca betikte hesapla. **API yanıtlarını değiştirme.** 36 test geçmeye devam etmeli.
  - `holdout_manual.csv`: şablonlarda olmayan 200–300 gerçekçi açıklama ("MIGROS JET 123 IZMIR", "SHELL PETROL A.S.", "YEMEKSEPETI*SIPARIS 99" vb.). Claude taslak üretebilir, **etiketleri Mehmet kontrol eder.**
  - Eğitim ve test bölmesi şablon/işyeri grubuna göre yapılır (GroupShuffleSplit), aynı şablon iki tarafa düşmesin.
- `POST /categorize` sözleşmesi (toplu, en fazla 500 kalem):
  ```json
  // istek
  {"items":[{"id":"...","kind":"account|card","description":"...","counterparty":"...",
             "islTur":"...","islAmc":null,"direction":"B","kanal":"K","amount":"520.00"}]}
  // yanıt
  {"modelVersion":"cat-2026-12-08","items":[{"id":"...","category":"market","confidence":0.93,
             "stage":"ml|llm|none","merchantName":"MIGROS"}]}
  ```
- Kimlik doğrulama: `X-Service-Key` başlığı. Anahtar ortam değişkeninden gelir, .NET tarafında `AiService:Key`.
- Eşik: ML güveni ≥ 0,60 ise `ml`. Altındaysa LLM açıksa `llm`, değilse `stage:"none"` ve kategori `diger`. Eşik config'ten gelir ve değerlendirmede ayarlanır.
- Test (pytest): sözleşme, boş liste, 500+ kalemde 422, anahtar yoksa 401, model dosyası yoksa anlamlı hata, tahmin deterministik.
- Commit: `ai-service: FastAPI iskeleti, ML kategorizasyon modeli ve eğitim betikleri`
- **Uygulamada (İP4-3) planla farkları:**
  - Etiket betikte hesaplanmadı: üreteç her hareketin gerçek kategorisini ve şablonunu iç alanlarda (`_label`, `_group`) tutar. Tersine mühendislikten daha doğru; API yanıtları birebir aynı (karma ile doğrulandı), Mock testi `test_labels.py` sızmadığını denetler.
  - `train/build_dataset.py` yerine `train/dataset.py` (okuma + doğrulama); CSV'yi Mock betiği üretiyor.
  - Bölme: GroupShuffleSplit tek bölmede sonuç 0,12–0,41 arası oynadı (110 şablon az); GroupKFold 5 kat, katlar dışı tahmin.
  - `none` kategorisi yöne göre: B → `diger`, A → `diger-gelir` (gelir gider sayılmasın).
  - Yanıta `mlCategory`/`mlConfidence` eklendi (aşama bazlı değerlendirme, eşik ayarı, `category_corrections`).
  - Model Docker imajı oluşturulurken eğitilir; port 8070; ortam değişkenleri `AI_` önekli (README).
- **İlk ölçüm (eval/report.md):** şablon dışı açıklamada yalnız ML doğruluğu sentetik 0,39 / elle set 0,34; eşik 0,60'ta elle setin %25'ine %75 doğrulukla karar veriyor. Model ayarı (C, özellik seçimi) bunu değiştirmiyor; sorun eğitim verisinin çeşitliliği.
- **Karar (Burakhan, 07.12.2026):** sözlükle çoğaltma + Gemini ile bir kerelik işyeri adı listesi (`data/augment_names.csv`, repoya girer, eğitim deterministik). Sözlük kategori bilgisinden yazılır, elle sete bakılmaz; eğitim–elle set normalize kesişimi 0 testle denetlenir. Değerlendirmede üç skor ayrı: yalnız ML, kurallar + ML, kurallar + ML + LLM; hedef tam kaskad ≥ 0,90. Kurallar `api/tools/FinCopilot.RuleEval` (.NET konsol aracı, seed'ler bellekte) ile çalışır; CI'da derlenir, çalıştırılmaz.
- **Dikkat:** elle seti de, sözlüğü de aynı yazar (Claude) hazırladı; birebir kesişim 0 olsa da bağımsızlık tam değil. Mehmet'in kontrolü sırasında kendi yazdığı satırları eklemesi ölçümü güçlendirir.

### İP4-4 · .NET ↔ ai-service entegrasyonu ve senkron sonrası iş
- `IAiCategorizer` (Application) → `AiServiceCategorizer` (Infrastructure, typed HttpClient + Microsoft.Extensions.Http.Resilience: 2 deneme, 10 sn zaman aşımı).
- `EnrichmentJobs.CategorizeNew(userId)` (Hangfire, Worker):
  - Kategorisi boş işlemleri al, kural aşamalarından geçir, kalanları 500'lük partilerle ai-service'e gönder.
  - LLM sonucu güven ≥ 0,8 ise `merchant_aliases`'a önbellekle (kaynak `llm`, global, yalnızca işyeri adı; kişisel veri yok).
- Tetik: `BankDataWriter` yeni işlem yazdıktan sonra kuyruğa ekler (ilk yükleme, zamanlı senkron, `POST /sync`, olaylar).
- ai-service kapalıysa işlemler kategorisiz kalır ve bir sonraki çalışmada yeniden denenir. Senkron **asla** bu yüzden başarısız olmaz.
- Docker: `docker-compose.yml`'a `ai-service` ekle. `scripts/dev-baslat.ps1` onu da başlatsın.
- Test: integration'da `FakeAiCategorizer`. E2E'ye "senkron sonrası işlemlerin ≥%95'i kategorili" senaryosu (ai-service container'ı Testcontainers ile).
- Commit: `api: senkron sonrası kategorizasyon işi ve ai-service istemcisi`

### İP4-5 · Tekrarlayan kalem tespiti (.NET, K5)
- `RecurringDetector` (Application, saf fonksiyon + yazıcı):
  - Gruplama anahtarı (`counterparty_key`): `merchant_id` varsa o; yoksa normalize karşı taraf adı + yön. Kart ve hesap işlemleri birlikte.
  - Aday: aynı anahtarda en az 3 işlem. Maaş, kira ve aidat (islAmc 05/01/11) için en az 2.
  - Periyot: ardışık aralıkların medyanı. 6–8 → 7 gün, 13–16 → 14, 27–33 → aylık, 85–95 → 90, 355–375 → 365. Aralıkların %75'i bu bandın içinde olmalı.
  - Tutar: son 3'ün medyanı. Tolerans: abonelikte %10, kira/aidat/maaşta %15, faturada %50 (mevsimsellik).
  - Tip: islAmc/islTur/kategoriden çıkarılır: `salary`, `rent`, `dues`, `bill`, `subscription` (abonelik kategorisi ya da kart + sabit tutar + aylık), `loan`, `other`.
  - `day_of_month`, `last_seen_at`, `next_expected_date` hesaplanır. Durum `suggested`. `confirmed`, `rejected` ve `manual` kayıtlara dokunulmaz. Eşleşen işlemlere `recurring_item_id` yazılır.
  - Abonelikte son tutar beklenenden %5 fazlaysa `price_increase` işaretlenir (İP5 uyarısı kullanır).
- Tetik: `CategorizeNew`'dan sonra aynı iş zinciri içinde çalışır.
- Test: personalar üzerinden altın senaryolar. Örneğin Ayşe'de Spotify ve Netflix (subscription), yurt ücreti (rent ya da egitim, K1'e göre), maaş; Mehmet'te kira 32.000 → 41.600 artışı, aidat, elektrik/doğalgaz/su; Zeynep'te Bağ-Kur, kira. Kendi hesapları arası transferler **düzenli kalem olmamalı.**
- Commit: `api: tekrarlayan kalem tespiti`

### İP4-6 · API uçları (mobil ve ileride LLM araçları için)

| Uç | Açıklama |
|---|---|
| `GET /categories` | Liste (iki seviye) |
| `GET /transactions?from&to&category&accountId&cardId&q&page` | Hesap ve kart işlemleri birleşik, sayfalı. Kategori, işyeri, kaynak ve güven bilgisiyle |
| `PUT /transactions/{kind}/{id}/category` | `{categoryId, applyToMerchant:bool}`. Kaynak `user` olur. `category_corrections`'a yazılır. `applyToMerchant` ise `user_category_rules`'a eklenir ve kullanıcının diğer işlemleri güncellenir |
| `GET /spending/breakdown?from&to&groupBy=category\|merchant\|bank` | Tutar, yüzde, adet. Transfer ve kendi hesapları arası hariç |
| `GET /recurring` · `PUT /recurring/{id}` | Liste; `confirm` / `reject` / tutar düzeltme |

- FluentValidation, yetki (yalnızca kendi verisi) ve integration testleri.
- Commit: `api: işlem listesi, kategori düzeltme, harcama dağılımı ve düzenli kalemler uçları`

### İP4-7 · Değerlendirme ve rapor
- `ai-service/eval/evaluate.py`: aynı test setinde şunları ölçer:
  - (a) yalnız kurallar, (b) kurallar + ML, (c) kurallar + ML + LLM (açıksa).
  - Her biri için macro-F1, kategori bazında F1, aşama payı (% kaç işlem hangi aşamada çözüldü), ortalama gecikme, LLM çağrı sayısı ve tahmini maliyet.
- Kural aşamaları .NET'te olduğu için değerlendirmede aynı kurallar gerekiyor. İki yol var:
  - Kuralları Python'a da taşımak (tekrar, riskli).
  - .NET'e bir CLI/test komutu eklemek: CSV'yi okuyup kural aşamasını çalıştırsın, sonucu CSV olarak yazsın. **Bunu tercih et.**
- Çıktı: `docs/degerlendirme/ip4-sonuclar.md` (tablolar + karışıklık matrisi PNG). Final raporunun "Discussion of the Results" bölümünde kullanılacak.
- Hedef tutmazsa sırayla: normalizer iyileştirme → yeni alias seed'leri → eşik ayarı → n-gram aralığı. Her denemeyi kaydet.
- Commit: `ai-service: kategorizasyon değerlendirmesi ve sonuç raporu`

**İP4 bitti sayılır, eğer:** tüm testler (dotnet, pytest, mock-hhs 36) geçiyor; elle yazılmış sette macro-F1 ≥ 0,90 ya da değilse nedeni raporlandı; senkron sonrası yeni işlemler otomatik kategorileniyor; düzeltme ve düzenli kalem uçları çalışıyor.

---

## 3. İP5 – Kural motoru ve nakit akışı tahmini

**Başarı ölçütü:** Kural testlerinin **%100'ü** geçer. Her çıktı bir **açıklama** listesi içerir.

### Tasarım kuralları
- Hesaplamalar **Domain** katmanında saf fonksiyonlar (`FinCopilot.Domain/Rules/`): DB ve saat bağımlılığı yok. Tarih `IClock`/parametre olarak gelir, oranlar `FinancialParameters` nesnesiyle.
- Application katmanı veriyi toplar, kuralı çağırır, DTO döner. Bu DTO'lar İP6'da `/internal/tools/*` olarak LLM'e açılacak; aynı sorgular yeniden kullanılır.
- Para: `decimal`, kuruş yuvarlaması `MidpointRounding.AwayFromZero`. Tarihler TR saat dilimi (`Europe/Istanbul`).
- Her çıktı `Explanation` listesi içerir: `[{label:"Dönem borcu", value:"12.450,00 TL"}, {label:"Akdi faiz (aylık %3,75)", value:"…"}]`. Mobil ve LLM bunu gösterir.
- Yalnızca TRY hesaplar ve kartlar hesaba katılır. Döviz için "kapsam dışı" notu düşülür.

### İP5-1 · Parametreler (K8, K9, K10)
- `financial_parameters` tablosu: key, value, effective_from, source. Seed: `docs/mock-veri-parametreleri.md` Bölüm 1:
  - kart akdi faiz kademeleri (%3,25 / %3,75 / %4,25; eşikler 30.000 ve 180.000)
  - gecikme faiz kademeleri (%3,55 / %4,05 / %4,55)
  - KMH akdi %4,25, gecikme %4,55
  - asgari ödeme %20 (limit ≤ 100.000) / %40
  - BSMV %15, KKDF %15
- `IFinancialParameterProvider.Get(date)` → o tarihte geçerli değerler. Kullanıcının `user_settings` oranları varsa onlar önceliklidir.
- `UserSettings` yorumu "aylık" olarak düzeltilir (K9). `safety_buffer` alanı eklenir (K14).
- Test: yürürlük tarihi sınırları, kullanıcı değeri önceliği.
- Commit: `api: tarih bazlı finansal parametreler`

### İP5-2 · Kart döngüleri, asgari ödeme ve faiz hesabı
- `CardCycleCalculator`: her aktif kredi kartı için son `card_statements` kaydından son kesim tarihi, son ödeme tarihi, dönem borcu, asgari ödeme, kalan limit.
  - **Sonraki kesim** = son kesim + 1 ay (aynı gün; ay sonunda son güne kırp).
  - **Sonraki son ödeme** = sonraki kesim + (son ödeme − son kesim) gün farkı.
- `MinPaymentCalculator`: ekstrede varsa onu kullan. Yoksa limit ≤ eşik → %20, değilse %40.
- `CardInterestCalculator`: asgari ödenip kalan borç taşındığında tahmini faiz. Sadeleştirilmiş model: `kalan × aylık akdi oran (dönem borcu kademesine göre) × gün/30 × (1 + BSMV + KKDF)`. Varsayım açıklamada yazılır. Gerçek banka hesabıyla farkı "Doğrulanması gerekenler"e eklenir.
- Test (elle hesaplanmış beklenen değerlerle, **tablo testleri**):
  - limit tam 100.000 → %20; 100.000,01 → %40
  - dönem borcu 29.999,99 / 30.000 / 180.000 / 180.000,01 kademe geçişleri
  - ay sonu kırpma (31 Ocak → 28/29 Şubat)
  - ekstre yoksa kartın atlanması
  - sıfır borç → faiz 0
- Endpoint: `GET /cards/cycles`
- Commit: `api: kart döngüsü, asgari ödeme ve faiz hesabı`

### İP5-3 · Kart önerisi ve kart ödeme planı
- `recommend_card(amount, date)`:
  - Aday: aktif kredi kartı ve kalan limit ≥ tutar.
  - Faizsiz gün = harcamanın gireceği ekstrenin son ödeme tarihi − harcama tarihi. Harcama tarihi kesimden önceyse bu dönemin ekstresine, kesim günü ya da sonrasındaysa sonrakine girer. Kesim günü kuralı bankaya göre değişebilir → "Doğrulanması gerekenler".
  - Sıralama: faizsiz gün azalan → kalan limit azalan.
  - Önceki dönemde asgari ödenmemiş (gecikmede) kart elenir.
  - Çıktı: önerilen kart, faizsiz gün, alternatifler, gerekçe, açıklama.
- `plan_card_payment(cardId)`:
  - Ödenecek tutar (dönem borcu), asgari ödeme, son ödeme tarihi.
  - Kaynak hesap önerisi: son ödemeye kadar beklenen yükümlülükler düşüldükten sonra yeterli bakiyesi olan, KMH'ye düşmeyen hesap.
  - "Asgari öderseniz tahmini faiz: X TL" uyarısı.
  - Hiçbir hesap yetmiyorsa ne kadar eksik olduğu.
- Endpoint'ler: `POST /cards/recommend {amount, date?}`, `GET /cards/{id}/payment-plan`
- Test: 2 kart, farklı kesim günleri. Kesimden 1 gün önce ve kesim günü yapılan harcama; limit yetersiz; eşitlikte limit kuralı; kaynak hesap seçimi (KMH'li hesap tercih edilmemeli).
- Commit: `api: kart önerisi ve kart ödeme planı`

### İP5-4 · KMH kurtarma
- `detect_kmh_usage`:
  - Bakiyesi negatif ya da `KulKrdTtr > 0` olan hesaplar.
  - Bakiye geçmişinden ve işlemlerden eksi bakiyede geçen gün sayısı ve ortalama eksi bakiye.
  - Tahmini faiz = ortalama eksi × aylık KMH oranı × gün/30 × (1 + BSMV + KKDF, K10).
- Öneri: başka bir TRY hesapta (güvenli tampon + son ödemeye kadarki yükümlülükler düşüldükten sonra) yeterli fazla varsa "X TL aktar, aylık ~Y TL faizden kurtul".
- Endpoint: `GET /kmh`
- `savings_events`: uyarıdan sonra 3 gün içinde KMH kapanırsa önlenen faiz `kmh` tipiyle kaydedilir (İP5-7'deki uyarıyla bağlanır).
- Test: Ayşe ya da Mehmet personasındaki KMH dönemi altın senaryo; tam 0 bakiye; transfer kaynağı yok; tampon kuralı.
- Commit: `api: KMH kullanım tespiti ve kurtarma önerisi`

### İP5-5 · Nakit akışı tahmini (İP4-1 ve İP4-5'e bağlı)
- `forecast_cashflow(horizonDays = 30|60|90)`:
  - Başlangıç: TRY vadesiz hesapların güncel bakiyeleri toplamı (KMH limiti hariç; KMH ayrıca gösterilir).
  - Olaylar:
    - `confirmed` ve `suggested` düzenli kalemler (gelir +, gider −), `next_expected_date` ve periyotla tekrarlanır.
    - Kart son ödemeleri: mevcut dönem borcu son ödeme gününde. Gelecek ekstreler = o aya düşen taksitler (`installments`) + son 3 ayın taksit dışı ortalama kart harcaması.
    - Değişken harcama: son 90 günün hesaptan yapılan, düzenli kalem, transfer ve kart ödemesi dışındaki ortalama günlük harcaması (K11).
  - Çıktı: günlük beklenen bakiye listesi, en düşük bakiye ve tarihi, ilk eksiye düşme tarihi (varsa), açıklama.
- `get_safe_to_spend(until = sonraki maaş günü)` (K12):
  - (Güncel nakit − maaşa kadar beklenen tüm yükümlülükler − güvenli tampon) ÷ kalan gün.
  - Ayrıca bugün harcanan ve kalan. Sonuç negatifse 0 ve "bütçe açığı X TL" uyarısı.
- `simulate_new_expense(amount, type: one_off|monthly|installment, installments?, startDate)`:
  - Tahmini olayla birlikte yeniden çalıştırır, eski ve yeni sonucu karşılaştırır: en düşük bakiye farkı, yeni günlük limit, eksiye düşme tarihi, riskli aylar.
  - Taksitte kart limiti kontrolü yapılır.
- `/overview`'daki "günlük limit (Faz 4)" alanı `safe_to_spend` ile doldurulur.
- Endpoint'ler: `GET /forecast?days=`, `GET /safe-to-spend`, `POST /simulate/expense`
- Test:
  - Elle hesaplanmış 10 günlük küçük senaryo (her olay türü bir kez).
  - Maaş günü ayın 31'i ama ay 30 çekiyor.
  - Hiç gelir yok; kart borcu yok.
  - Simülasyonda taksit sayısı 1 ile tek seferlik eşitliği.
  - Personalar üzerinde: Mehmet'in kira artışından sonraki ayın tahmini.
- Commit: `api: nakit akışı tahmini, günlük harcama limiti ve harcama simülasyonu`

### İP5-6 · Taksit takvimi ve gelecek yükümlülükler
- `get_installment_schedule(months = 12)`: `installments` tablosundan ay bazında toplam ve kart kırılımı. `installments` dolmuyorsa önce senkronun `extract_installments` adımını kontrol et; eksikse ekle.
- `get_future_obligations(horizonDays)`: kart son ödemeleri + taksitler + düzenli giderler, tarih sıralı.
- Endpoint'ler: `GET /installments/schedule`, `GET /obligations?days=`
- Commit: `api: taksit takvimi ve gelecek yükümlülükler`

### İP5-7 · Uyarı kuralları (K13)
- `AlertRuleEvaluator` (Worker, senkrondan sonra ve her gün 08:00 TR):
  - `card_due_insufficient`: son ödemeye ≤ 3 gün kaldı ve uygun hesaplardaki bakiye < dönem borcu.
  - `negative_forecast`: tahmin 7 gün içinde eksi.
  - `kmh_in_use`: KMH kullanımı başladı (günlük en fazla bir kez).
  - (zaman kalırsa) `subscription_price_increase`, `salary_missing`.
- Her uyarının `dedupe_key`'i var (örneğin `card_due:{cardId}:{dueDate}`). Mevcut `consent_expiring` yapısı örnek alınır.
- Endpoint'ler: `GET /alerts?unread=`, `PUT /alerts/{id}/read`
- Push gönderimi mobil tarafa kalır (İP8). Şimdilik `SentAt` yalnızca loglanır.
- Test: her kural için tetiklenir/tetiklenmez; aynı gün iki kez çalışınca tek kayıt.
- Commit: `api: uyarı kuralları ve uyarı uçları`

### İP5-8 · Değerlendirme ve rapor
- Tüm kural testlerinin listesi ve sonucu: `dotnet test --filter Category=Rules` ve trx → özet tablo.
- Personalar için örnek çıktılar (kart önerisi, ödeme planı, KMH, tahmin grafiği verisi): `docs/degerlendirme/ip5-sonuclar.md`.
- Commit: `docs: kural motoru test sonuçları`

**İP5 bitti sayılır, eğer:** kural testlerinin %100'ü geçiyor; tüm uçlar integration testli; `/overview` günlük limiti gösteriyor; her çıktıda açıklama var; doğrulanamayan varsayımlar listelenmiş.

---

## 4. Ortak kalite kuralları
- Yeni her uç: FluentValidation, yalnızca kendi verisine erişim (başka kullanıcının id'siyle 404), integration testi.
- Kişisel veri loglanmaz. ai-service'e TCKN, ad soyad ve IBAN gitmez. Karşı taraf adı yalnızca işyeri/kurum adıysa gider (kişi adı gibi görünenler maskelenir: `"AHMET YILMAZ"` → `"KISI"`).
- CI: `ai-service` için pytest adımı `.github/workflows/ci.yml`'a eklenir.
- Her adım sonunda `CLAUDE.md`'deki "Durum" bölümü güncellenir: test sayıları ve ne bitti.

## 5. Doğrulanması gerekenler (başlangıç listesi)

> Kararlar 4 Aralık 2026'da alındı (`CLAUDE.md` → Alınan kararlar). K10 doğrulandı: bireysel KMH faizine faiz tutarı üzerinden %15 BSMV + %15 KKDF eklenir (Yapı Kredi ürün ücretleri, DenizBank Taksitli KMH bilgilendirme formu); listeden çıkarıldı.

- Kesim günü yapılan harcama o dönemin ekstresine mi giriyor, sonrakine mi? Bankaya göre değişebilir.
- Son ödeme tarihi hafta sonuna denk gelirse ilk iş gününe kayıyor mu?
- Asgari ödeme eşiği (100.000 TL) toplam limit mi, kart bazlı limit mi?
- Kart faizi hesabının (gün/30 sadeleştirmesi) banka hesabıyla farkı.
