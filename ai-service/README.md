# ai-service

FinCopilot'un Python FastAPI servisi. Şimdilik: işlem kategorizasyonunun **ML** ve **LLM yedeği** aşamaları (İP4-3).
Kesin kurallar (kendi hesapları arası, kullanıcı kuralı, islAmc, islTur, işyeri eşleştirme) .NET'te çalışır (K2);
buraya yalnızca onların karar veremediği işlemler gelir. Tasarım: [docs/ip4-ip5-plan.md](../docs/ip4-ip5-plan.md).

```
app/main.py          FastAPI: GET /health, POST /categorize
app/config.py        ortam değişkenleri (tablo aşağıda)
app/normalizer.py    açıklama normalizasyonu (.NET DescriptionNormalizer'ın birebir karşılığı)
app/features.py      model girdisi: normalize metin + yapısal alanlar (tür, islTur, islAmc, yön, kanal, tutar kovası)
app/model.py         K3: TF-IDF karakter 2–5 + kelime 1–2 n-gram + yapısal alanlar → LogisticRegression
app/categorizer.py   ML → (LLM) → none kaskadı
app/llm_fallback.py  K4: Gemini yedeği (varsayılan kapalı)
app/pii.py           LLM'e gidecek metinden kişi adı, TCKN, IBAN, numara ayıklama
app/categories.py    K1 kategori listesi (.NET CategoryCatalog ile aynı slug'lar)
train/               veri okuma, çoğaltma (lexicon.py sektör sözlüğü, augment.py), eğitim, generate_names.py (Gemini, bir kerelik)
eval/                değerlendirme (rapor: eval/report.md)
data/                labels_synthetic.csv (Mock üreteci), augment_names.csv (Gemini adları), holdout_manual.csv (elle set)
models/              categorizer.joblib (git'e girmez; train ile üretilir)
```

## Çalıştırma (yerel)

Python **3.12 veya üstü** gerekir (kilitteki numpy 2.5). Windows'ta 3.11 varsa: `py -3.13 -m venv .venv`.

```powershell
cd ai-service
py -3.13 -m venv .venv
.venv\Scripts\activate
pip install -r requirements.lock
python -m train.train                         # → models/categorizer.joblib (~10 sn)
$env:AI_SERVICE_KEY = "dev-ai-key"
uvicorn app.main:app --port 8070              # Swagger: http://localhost:8070/docs
pytest -q
```

Docker (model imaj oluşturulurken, kilitli sürümlerle eğitilir):

```powershell
docker build -t fincopilot-ai-service ai-service
docker run --rm -p 8070:8070 -e AI_SERVICE_KEY=dev-ai-key fincopilot-ai-service
```

| Değişken | Varsayılan | Açıklama |
|---|---|---|
| `AI_SERVICE_KEY` | (zorunlu) | `X-Service-Key` başlığında beklenen anahtar (.NET: `AiService:Key`). Yoksa servis açılmaz |
| `AI_MODEL_PATH` | `models/categorizer.joblib` | Model dosyası. Yoksa servis açılır, `/health` `degraded`, `/categorize` 503 |
| `AI_ML_THRESHOLD` | `0.60` | ML güveni bunun altındaysa LLM'e (açıksa) gider, yoksa `none` |
| `AI_LLM_ENABLED` | `false` | Gemini yedeği |
| `GEMINI_API_KEY` | – | LLM açık ama anahtar yoksa yedek kapalı çalışır (uyarı loglanır) |
| `AI_LLM_MODEL` | `gemini-3.5-flash-lite` | Gemini model adı |
| `AI_LLM_TIMEOUT_MS` | `20000` | Tek LLM çağrısının zaman aşımı |

## POST /categorize

`X-Service-Key` başlığı zorunlu (yoksa/yanlışsa 401 `invalid_service_key`). En fazla 500 kalem (fazlası 422).

```json
// istek
{"items":[{"id":"7f3c…","kind":"card","description":"SHELL PETROL A.S.","counterparty":null,
           "islTur":"ALISVERIS","islAmc":null,"direction":"B","kanal":null,"amount":"2150.00"}]}
// yanıt
{"modelVersion":"cat-2026-12-07-994c8abb","items":[{"id":"7f3c…","category":"akaryakit","confidence":0.9958,
  "stage":"ml","merchantName":null,"mlCategory":"akaryakit","mlConfidence":0.9958}]}
```

- `stage`: `ml` (güven ≥ eşik) · `llm` (eşik altı, LLM açık ve listedeki bir kategoriyi döndürdü) · `none`.
- `none` → kategori yöne göre `diger` (B) ya da `diger-gelir` (A), güven 0. Gelirin gider sayılmaması için yön kullanılır.
- `merchantName`: yalnızca LLM doldurur (işyerinin sade adı; .NET güven ≥ 0,8 ise `merchant_aliases`'a önbellekler, İP4-4).
- `mlCategory` / `mlConfidence`: ML'in eşik altında kalsa da verdiği tahmin. Aşama bazlı değerlendirme, eşik ayarı ve
  kullanıcı düzeltmesi kaydı (`category_corrections`) için.
- 503 `model_not_loaded`: model dosyası yok ya da başka scikit-learn sürümüyle eğitilmiş.

## LLM yedeği ve kişisel veri (K4)

Kapalıyken hiçbir veri dışarı gitmez. Açıkken eşik altı kalemler 50'lik partilerle Gemini'ye gider; gönderilen:
maskelenmiş normalize açıklama, şirketse karşı taraf, tür/yön/islTur ve tutar kovası (2'nin kuvveti). Gönderilmeyen:
işlem kimliği (yerine sıra no), tam tutar, kişi adı (`[KISI]`), TCKN/IBAN/hesap/kart/telefon (6+ rakamlı token).
Havale/EFT/FAST'ta karşı taraf kişi ya da bilinmiyorsa kalem LLM'e hiç gitmez. Yanıt şemayla sınırlanır; listede
olmayan kategori ya da bozuk yanıt atlanır, hata olursa kalemler `none` kalır.

## Veri ve değerlendirme (K7)

Eğitim verisi = sentetik + çoğaltma; elle set eğitime hiç girmez (ne de Docker imajına):

- `data/labels_synthetic.csv`: `mock-hhs/scripts/export_labels.py` üretir. Etiket üretecin bildiği gerçek kategori,
  `group` açıklamanın şablonu (110 şablon).
- `train/lexicon.py` + `train/augment.py`: sektör sözlüğü (ECZANE, PETROL, KEBAP, OTEL, KIRTASIYE…; kategori bilgisinden
  yazıldı) ad kökleriyle birleşip POS biçimine sokulur; kişiye/kişiden havale-EFT-FAST satırları. Deterministik.
- `data/augment_names.csv`: Gemini ile **bir kez** üretilen kategori başına gerçekçi işyeri adları, repoya girer;
  eğitim LLM'e bağlı değildir. Üretmek için:
  ```powershell
  $env:GEMINI_API_KEY = "..."
  python -m train.generate_names        # elle setle birebir aynı çıkan adları atar, sayısını yazar
  ```
- `data/holdout_manual.csv`: şablonlarda olmayan 279 açıklama. Etiketler Claude taslağıdır, Mehmet kontrol edip
  `checked` sütununu `evet` yapar (rapor kontrol edilenleri ayrıca gösterir). Eğitim ile elle setin normalize açıklama
  kesişimi 0 olmalı: `tests/test_training.py` denetler.

`python -m eval.evaluate` → `eval/report.md` (hedef: tam kaskadda doğruluk ≥ 0,90). Üç skor ayrı raporlanır:
**yalnız ML**, **kurallar + ML**, **kurallar + ML + LLM** (`--llm`: eşik altı gerçekten Gemini'ye gider;
`AI_LLM_ENABLED=true` ve `GEMINI_API_KEY` gerekir). Kurallar .NET'teki gerçek kural aşamalarıdır:
`api/tools/FinCopilot.RuleEval` (`dotnet run` ile çağrılır, seed'ler bellekte, SQL gerekmez; .NET SDK yoksa ya da
`--no-rules` ile kural skorları atlanır). Sentetikte şablon bazlı 5 katlı çapraz doğrulama (her satır kendi şablonunu
görmemiş modelden), elle sette bütün eğitim verisiyle eğitilmiş model; eşik tablosu ve en sık hatalar.

## Doğrulanması gerekenler

- `AI_LLM_MODEL` varsayılanı (`gemini-3.5-flash-lite`): Aralık 2026'da `gemini-2.5-flash` yeni kullanıcılara kapalıydı (404), API bu modeli önerdi. Ücretsiz kota sınırları ve Google'ın önerdiği Interactions API'ye geçiş gerekip gerekmediği kontrol edilmeli.
- `app/pii.py` kişi/şirket ayrımı belirteç listesine dayanır (LTD, STI, AS, …); gerçek banka verisindeki
  karşı taraf yazımlarıyla kontrol edilmeli.
