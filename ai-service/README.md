# ai-service

FinCopilot'un Python FastAPI servisi. Yapay zekâ **tamamen yereldir**, servis internete çıkmaz (karar: 14.12.2026).
İki ayrı parçası var:

1. **Kategorizasyon modeli** (bu klasörde, hazır): BERTurk uncased, kendi verimizle eğitilmiş.
2. **Sohbet modeli** (İP6'da eklenecek): backend'in okuma araçlarını çağırabilen yerel bir LLM.

Kesin kurallar (kendi hesapları arası, kullanıcı kuralı, islAmc, islTur, kurum adı, işyeri listesi) .NET'te çalışır (K2);
buraya yalnızca onların karar veremediği işlemler gelir. Tasarım: [docs/ip4-ip5-plan.md](../docs/ip4-ip5-plan.md).
Sonuçlar: [docs/degerlendirme/ip4-sonuclar.md](../docs/degerlendirme/ip4-sonuclar.md).

```
app/main.py          FastAPI: GET /health, POST /categorize
app/config.py        ortam değişkenleri (tablo aşağıda)
app/normalizer.py    açıklama normalizasyonu (.NET DescriptionNormalizer'ın birebir karşılığı)
app/features.py      model girdisi: normalize metin + yapısal alanlar (tür, islTur, islAmc, yön, kanal, tutar kovası)
app/bert.py          varsayılan model: BERTurk
app/model.py         model yükleme + karşılaştırma modeli (TF-IDF + LogisticRegression)
app/categories.py    K1 kategori listesi (.NET CategoryCatalog ile aynı slug'lar)
train/               veri okuma, çoğaltma (lexicon.py, augment.py), train_bert.py (varsayılan), train.py (TF-IDF)
eval/                evaluate.py (rapor), bilge.py (karşılaştırma modeli), test_set.py (anonimlik denetimi)
data/                labels_synthetic.csv, labels_bankformat.csv, augment_names.csv, dev_manual.csv, test_real.template.csv
models/              berturk/ (git'e girmez; eğitimle üretilir)
```

## Çalıştırma (yerel)

Python **3.12 veya üstü** gerekir. Windows'ta: `py -3.13 -m venv .venv`.

```powershell
cd ai-service
py -3.13 -m venv .venv
.venv\Scripts\activate
pip install -r requirements.lock
# Eğitim için ekran kartlı PyTorch (NVIDIA); yalnız servis için gerekmez
pip install torch==2.14.1 --index-url https://download.pytorch.org/whl/cu126 --force-reinstall --no-deps
python -m train.train_bert                    # → models/berturk/ (~3 dk; ilk seferde 445 MB temel model iner)
$env:AI_SERVICE_KEY = "dev-ai-key"
uvicorn app.main:app --port 8070              # Swagger: http://localhost:8070/docs
pytest -q                                     # eğitilmiş model gerektirmez
```

Docker (önce model eğitilmiş olmalı, imaja kopyalanır):

```powershell
docker build -t fincopilot-ai-service ai-service                          # berturk (models/berturk gerekli)
docker build --target tfidf -t fincopilot-ai-service:tfidf ai-service     # tfidf: imaj kurulurken işlemcide eğitilir
$env:AI_SERVICE_KEY = [guid]::NewGuid().ToString('N')
docker run --rm -p 8070:8070 -e AI_SERVICE_KEY=$env:AI_SERVICE_KEY fincopilot-ai-service
```

**Model türü (İP4-4):** CI ve E2E `tfidf` kullanır (BERTurk dosyaları git'te yok); yerel geliştirme ve değerlendirme
`berturk`. Sözleşme iki modelde birebir aynı (`tests/test_contract_models.py`; BERTurk testi model klasörü yoksa atlanır).
`modelVersion` hangi modelin çalıştığını gösterir (`tfidf-ci-…`, `berturk-…`). **E2E'deki kategori oranı model
kalitesini göstermez** (TF-IDF, sentetik veri); kalite `eval/evaluate.py` ile ölçülür.

| Değişken | Varsayılan | Açıklama |
|---|---|---|
| `AI_SERVICE_KEY` | (zorunlu) | `X-Service-Key` başlığında beklenen anahtar (.NET: `AiService:Key`). Yoksa servis açılmaz |
| `MODEL_KIND` | `berturk` | `berturk` ya da `tfidf` |
| `AI_MODEL_PATH` | türe göre | `berturk` → `models/berturk` (klasör), `tfidf` → `models/categorizer.joblib`; türle uyumsuzsa servis açılmaz. Model yoksa servis açılır, `/health` `degraded`, `/categorize` 503 |
| `AI_LOW_CONFIDENCE` | `0.60` | Güveni bunun altındaki tahminler `lowConfidence` işaretlenir |

## POST /categorize

`X-Service-Key` başlığı zorunlu (yoksa/yanlışsa 401 `invalid_service_key`). En fazla 500 kalem (fazlası 422).

```json
// istek
{"items":[{"id":"7f3c…","kind":"card","description":"ORNEK PETROL A.S.","direction":"B","amount":"2150.00",
           "mcc":"5541","installmentCount":1}]}
// yanıt
{"modelVersion":"berturk-2026-12-14-…","items":[{"id":"7f3c…","category":"akaryakit","confidence":0.9958,
  "lowConfidence":false}]}
```

- Kart kaleminde `islTur` yok (ÖHVPS 09'da işlem türü alanı yok): gelse de model kullanmaz (`tur=-`). Kartta modele
  giren yapısal alanlar: `kind=card`, yön ve taksitli mi (`installmentCount` > 1). Eğitim CSV'sinde taksit sayısı yok,
  Mock'un iç türünden (`TAKSITLI_ALISVERIS`) türetilir (`train/dataset.py`); CSV değişmez.
- `category`: her zaman modelin en olası tahmini. `lowConfidence` ise uygulama tahmini gösterir, kullanıcıdan onay ister.
- 503 `model_not_loaded`: model klasörü yok, yarım ya da (TF-IDF'te) başka scikit-learn sürümüyle eğitilmiş.

## Modeller

| Model | Rolü | Lisans |
|---|---|---|
| [BERTurk uncased](https://huggingface.co/dbmdz/bert-base-turkish-uncased) | Varsayılan | MIT |
| TF-IDF + LogisticRegression | Karşılaştırma (önceki ML) | – |
| [Bilge-embedding-1B](https://huggingface.co/BILGEM-AI/Bilge-embedding-1B) + LoRA | Karşılaştırma, serviste yok | [bilge-community-1.0](https://bilge.gov.tr/license) |

Bilge ile geliştirilmiştir — https://bilge.gov.tr/license (yalnızca karşılaştırma modeli). Çalıştırmak için model
sayfasındaki şartlar Hugging Face hesabıyla kabul edilir, `hf auth login` yapılır ve
`pip install -r requirements-compare.txt` kurulur. Model kendi Python kodunu getirir; sürümü incelenen koda sabitlidir.

Transformers'ın Hugging Face'ten ek "kernel" kodu indirmesi kapalıdır (`USE_HUB_KERNELS=NO`, `app/bert.py`).

## İşyeri listesi

Zincirler modele tahmin ettirilmez, .NET'teki `MerchantCatalog` tanır. İki kaynağı var:

- Elle yazılmış kalıplar (Mock HHS şablonları, abonelikler, fatura kurumları, pazar yerleri).
- `osm_brands.csv`: **OpenStreetMap**, Geofabrik Türkiye dosyası `turkey-261213.osm.pbf` (13.12.2026 tarihli).
  © OpenStreetMap katkıcıları, [ODbL 1.0](https://www.openstreetmap.org/copyright); türetilmiş liste de ODbL altındadır.
  `api/tools/brands/build_brands.py` üretir: `brand` etiketi en az 10 yerde geçen her marka, kategorisi OSM etiketinden
  (yerlerin en az %70'i aynı kategorideyse; değilse işyeri tanınır, kategori modele kalır). Elle ekleme ya da çıkarma yok;
  geliştirme ve test satırlarına bakılmadı. OSM fiziksel yerleri kapsar: yalnızca internetten satış yapanlar listede olmaz.

**Liste donduruldu (14.12.2026).** Test seti bundan sonra toplanır, toplandıktan sonra listeye ekleme yapılmaz. Denetim:
`.NET CatalogTests.Catalog_is_frozen`.

## Veri ve değerlendirme (K7)

Eğitim verisi (deterministik, `train/dataset.py`):

- `data/labels_synthetic.csv`: `mock-hhs/scripts/export_labels.py` üretir. Etiket üretecin bildiği gerçek kategori.
  Banka kartı harcaması çıplak işyeri adıyla (.NET modele `BankDescriptionParser`'ın ayrıştırdığı adı gönderir).
- `data/labels_bankformat.csv`: aynı betik; banka metniyle gelen banka kartı satırları (Mock'ta Marmara). Yalnız
  ayrıştırıcı/kural değerlendirmesi için, eğitimde kullanılmaz.
- `data/labels_refunds.csv`: aynı betik; iade senaryosu kullanıcısının iade satırları (İP4-3d-10), eğitimde kullanılmaz.
- `data/labels_debit_dense.csv`: aynı betik; yoğun banka kartı senaryosunun alışverişleri (İP4-3d-9b baraj
  kalibrasyonu): banka metni, çıplak ad, gerçek kategori, `window` (09 dönemi 0/-1) ve yalnız orada görülebilen `mcc`.
  `eval/model_scores.py` modele çıplak adı verip `model_category`/`model_probability` ekler; RuleEval
  `--calibrate-threshold` okur. Sonuç: `docs/degerlendirme/ip4-3d-9b-kalibrasyon.md`.
- `train/lexicon.py` + `train/augment.py`: sektör sözlüğü ad kökleriyle birleşip POS biçimine sokulur; kişilerle ve
  kurumlarla havale-EFT-FAST satırları.
- `data/augment_names.csv`: kategori başına gerçekçi işyeri adları (1016). Aralık 2026'da bir kez Gemini ile üretildi
  (betik: commit `186cc65`); ne eğitim ne servis dış bir hizmete bağlıdır.

Değerlendirme setleri eğitime girmez (birebir kesişim 0, `tests/test_training.py`):

- **Geliştirme seti** `data/dev_manual.csv`: 279 elle yazılmış açıklama. Hataları incelendiği için bağımsız kanıt değildir.
- **Test seti** `data/test_real.csv`: gerçek ekstrelerden en az 100 satır. **Başarı kararı yalnızca buna göre verilir.**

Rapor iki skoru ayrı verir: **(a)** bütün satırlar, zincirler dahil (hedef macro-F1 ≥ 0,90); **(b)** işyeri listede
olmayan harcamalar, yani modelin kendi başarısı.

```powershell
python -m eval.evaluate                                # BERTurk + TF-IDF → docs/degerlendirme/ip4-sonuclar.md
python -m eval.evaluate --models berturk,tfidf,bilge   # üç model (ilk sefer ~45 dk, sonra önbellekten)
```

.NET SDK gerekir: kurallar `api/tools/FinCopilot.RuleEval` ile gerçek koddan çalışır.

### Test setini toplama

1. `copy data\test_real.template.csv data\test_real.csv`, örnek satırları sil.
2. Ekstrelerden **arka arkaya** satırlar al (ör. iki tam ay). Kolay ya da ilginç olanları seçme: skor (a) gerçek dağılımı ölçer.
3. Kişi adlarını `AD SOYAD` yap; IBAN, kart, hesap, TCKN ve telefon numaralarını sil. İşyeri adını olduğu gibi bırak.
4. Sütunlar: `kind` card/account · `direction` B (çıkan) / A (gelen) · `islTur` kartta `ALISVERIS`, banka kartıyla
   harcamada `UYE_ISYERI_ISLEMLERI`, para gönderme/almada `HAVALE`/`EFT`/`FAST` · bilinmeyen alan boş.
5. `label`: `app/categories.py`'deki slug'lardan biri. Modelin tahminine bakmadan ver.
6. `python -m eval.test_set` biçimi ve kalan numaraları denetler (kişi adlarını bulamaz, onları sen kontrol et).

**Banka Excel'inden** (hesap hareketleri; başlıkta Açıklama, İşlem Tutarı, Label): `Label` sütununu Excel'de doldur, sonra

```
pip install openpyxl
python -m eval.import_statement --owner "Ad Soyad" data\test_real1.xlsx data\test_real2.xlsx data\test_real3.xlsx
python -m eval.test_set
```

Dönüştürücü (`eval/import_statement.py`) yönü tutarın işaretinden, islTur'u açıklamadaki kesin sözcüklerden alır;
kart/IBAN/uzun numaraları ve "GÖND: …", "BANKA/…-AD SOYAD/…" kalıplarındaki adları siler (hesap sahibininse
`HESAP SAHIBI`). Serbest metindeki adlar (ör. "… HAVALE") kalabilir: çıktıya göz at. Bu ekstrelerde `transfer-giden`/
`transfer-gelen` kullanıcının kendi hesapları arası diye işaretlendiği için `kendi-hesaplari-arasi`'na çevrilir.
`--owner` çıktıya yazılmaz. Excel dosyaları da git'e girmez.

Dosya kişisel harcama verisidir, git'e girmez (`.gitignore`). Test setinin hatalarına bakıp kural ya da liste
değiştirilirse set bağımsızlığını yitirir; yenisi gerekir.

**Bugünkü 234 satır teşhis setidir** (İP4-3d kararı): hataları incelendi, başarı kararı yeni test setiyle verilir.
Rapor (a)'yı iki kez verir: **katı** (etiket = satırın gerçekte ne olduğu) ve **D10 skoru** (kural motorunun kişi
transferi dediği satırlarda etiket ve tahmin yöne göre `transfer-gelen/giden`'e toplanır, `kendi-hesaplari-arasi`
hariç); fark "D10'un bedeli". Teşhis setinin sınırları (21.12.2026):

- Kendi hesapları arası etiketli 7 satırda karşı taraf adı hesap sahibinin adıyla hiçbir sözcükte eşleşmiyor (diğer
  bankadaki hesap ve sahibi görünmüyor; kural kişi transferi der). Bu satırların Excel etiketi `transfer-gelen/giden`;
  dönüştürücü yukarıdaki kuralla `kendi-hesaplari-arasi`'na çevirdi.
- Banka masrafı satırları (transferin türüyle, karşı tarafsız "… REFERANSLI HAVALE KOMİSYONU/BSMV TAHSİLATI") bu setten
  bulunup kurala eklendi (`MovementTypeClassifier.IsAccountFee`); bu satırlarda set bağımsız değildir.

## Doğrulanması gerekenler

- Gerçek banka ekstrelerinde kurum adlarının yazımı (.NET `OrganizationRules` belirteçleri: SITESI YONETIMI, VERGI
  DAIRESI, A.S., LTD STI…).
- Excel'den alınan test setinde islTur bankanın ÖHVPS yanıtından değil, açıklamadaki sözcüklerden türetilir
  (POS → `UYE_ISYERI_ISLEMLERI`, ATM → `PARA_CEKME`, FAST/EFT/HAVALE). Gerçek bankanın ÖHVPS'te aynı işlem için hangi
  `islTur`'u verdiği doğrulanmalı; sözcük içermeyen havaleler (ör. "BANKA A.Ş./…-AD SOYAD/not") türsüz kalır, kurallar
  bunlarda karar veremez.
- Bilge kullanım şartları ile lisansı, çıktıların başka model eğitiminde kullanımı konusunda farklı şeyler söylüyor.
  Biz Bilge çıktısıyla eğitim yapmıyoruz; ileride gerekirse netleştirilmeli.
