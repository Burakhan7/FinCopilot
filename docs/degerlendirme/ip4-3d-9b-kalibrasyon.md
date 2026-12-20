# İP4-3d-9b baraj kalibrasyonu (Mock)

Tarih: 20.12.2026. Tasarım: [ip4-3d-9b-mcc-yayilimi.md](../ip4-3d-9b-mcc-yayilimi.md) §4.4, karar D13.
Üretilen tablolar (elle düzenlenmez): [kalibrasyon/mock-model.md](kalibrasyon/mock-model.md) (model dahil, üretimdeki
düzen) ve [kalibrasyon/mock-modelsiz.md](kalibrasyon/mock-modelsiz.md) (model yok: ai-service'e ulaşılamadığında), yanlarında
CSV ve SVG grafik.

> **Baraj 0,60 (geçici, temkinli; karar 20.12.2026).** Kural: Mock'ta seçilen 0,50'nin önerisi 0,55, + 0,05 = 0,60
> (`Enrichment:FusionThreshold`, config değişmedi). Sonuç sentetik veriden; **yeni test seti ve gerçek ÖHVPS/BKM verisiyle
> yeniden kalibre edilecek.** İP4-4'te model yeniden eğitildi, kalibrasyon yeniden koşuldu (aşağıda "Yeniden eğitilen
> model"); baraj 0,60 değişmedi.

## Veri

- Mock'ta ayrı **yoğun banka kartı senaryosu** (Ece Kurt, 10000000696, `scenario: yogun-banka-karti`). Varsayılan veri
  ve eğitim dosyası değişmez (`labels_synthetic.csv` bayt bayt aynı). Bütün alışverişler Marmara banka kartıyla yapılır,
  hesap satırında banka metni, son 2 ayda (09 `donemDegeri` 0/-1) 09 satırı ve MCC görünür.
- Alışverişlerin %45'i işyeri listesinde **olmayan**, uydurma yerel işyerlerinde (`merchants.LOCAL_TEMPLATES`).
  Bilerek eklenen zor vakalar:
  - YILDIZ KASABI ~ YILDIZ KASAP: aynı dükkân, Jaro-Winkler 0,95, bulanık yayılım doğru;
  - ATLAS BOWLING CAFE ~ ATLAS BOWLING: farklı kategori, 0,94, bulanık yayılım yanıltıcı;
  - ANKA PASTANESI / ANKA PARFUMERI: ilk sözcük aynı, 0,86, eşik altı;
  - BEREKET TICARET: geniş MCC 5999, yayılım karar vermez.
- `labels_debit_dense.csv`: iki bitiş günü (01.12.2026, 01.06.2026) iki ayrı kullanıcı gibi, toplam 2034 alışveriş.
  Bunların 189'u son 2 ayda MCC'li (%4'ü 09 ile eşleşmez), 1841'i eski aylarda.
- Model girdisi: BERTurk `berturk-2026-12-14-d0792f05`. Bu model islAmc 99 değişikliğinden önce eğitildi; İP4-4'te
  yeniden eğitilince kalibrasyon yeniden koşulur. Model Mock zincir adlarını eğitimde gördü, yerel adları görmedi
  (yalnız model: tümü %95,4, yerel işyerleri %92,5).

## Yöntem (sızıntısız)

Her satır "eski ay" gibi değerlendirilir: MCC'si gizlenir. İşyeri sözlüğü başka satırların 09 MCC'lerinden kurulur.
Karar gerçek `CategoryRules.Decide` ile verilir (liste, MCC yayılımı, model, belirsizlik payı 0,15).

- **Birini dışarıda bırak:** son 2 ayın MCC'li satırları. Her satırda sözlük, o satırın kendi gözlemi çıkarılarak kurulur.
  Bu yöntem üretimde de uygulanabilir.
- **Zamana göre:** sözlük son 2 ayın bütün satırlarından kurulur, değerlendirme eski aylarda yapılır. Doğru kategori
  yalnız Mock'ta bilinir.
- Baraj 0,50–0,95 aralığında 0,05 adımla taranır. **Seçilen** = iki düzende de doğruluğu ≥ %95 veren en düşük baraj.
  **Önerilen** = seçilen + 0,05.

## Sonuç

### İlk koşu (bulanık yayılım 0,75)

| Düzen | Baraj 0,50–0,60: kapsam / doğruluk | 0,80: kapsam / doğruluk | Seçilen → önerilen |
|---|---|---|---|
| Model dahil, birini dışarıda bırak | %97,9 / %99,5 | %92,1 / %100 | 0,50 → 0,55 |
| Model dahil, zamana göre | %96,0 / %99,5 | %92,2 / %99,9 | |
| Modelsiz, birini dışarıda bırak | %93,1 / %100 | %93,1 / %100 | 0,50 → 0,55 |
| Modelsiz, zamana göre | %95,5 / %97,5 | %92,9 / %99,9 | |

Bulgular:
1. Baraj 0,50 ile 0,60 arasında kapsam ve doğruluk aynıydı: güveni 0,50–0,60 arasında olan karar yoktu.
2. Bulanık yayılımın tek başına verdiği kararlar zayıftı. Modelsiz zamana göre düzende 48 bulanık kararın 5'i doğruydu
   (yalnız YILDIZ KASABI). ATLAS BOWLING son 2 ayda hiç görülmedi, ATLAS BOWLING CAFE görüldü: 43 eski satır kafe
   (yeme-içme) sanıldı.

### Karar (20.12.2026) ve güncel koşu (bulanık yayılım 0,55)

Bulanık yayılımın skoru 0,55'e çekildi (`Enrichment:Scores:FuzzyPropagation`, barajın altında). Tek başına karar vermez;
model açık ya da kapalı aynı kural. Satır Kategorisiz kalır, her senkronda yeniden denenir. Gerekçede görünür, ör.
"baraj altı: en iyi aday yeme-icme 0,55 (bulanık eşleşme: ATLAS BOWLING CAFE → 5814 (0,55))". Aynı kategoride model ya
da listeyle birleşmez (ad grubunda kategori başına en yüksek skor kullanılır).

| Düzen | 0,50–0,55: kapsam / doğruluk | **0,60 (kullanılan)**: kapsam / doğruluk | 0,80: kapsam / doğruluk |
|---|---|---|---|
| Model dahil, birini dışarıda bırak | %97,9 / %99,5 | %97,9 / %99,5 | %92,1 / %100 |
| Model dahil, zamana göre | %98,3 / %99,5 | %98,3 / %99,5 | %92,2 / %99,9 |
| Modelsiz, birini dışarıda bırak | %93,1 / %100 | %93,1 / %100 | %93,1 / %100 |
| Modelsiz, zamana göre | %95,5 / %97,5 | **%92,9 / %99,9** | %92,9 / %99,9 |

![Model dahil: doğruluk ve kapsam](kalibrasyon/mock-model.svg)

- **Modelsiz:** bulanığın en iyi aday olduğu 48 eski satırın 48'i 0,60'ta Kategorisiz. Doğruluk %97,5'ten %99,9'a
  çıktı, kapsam %95,5'ten %92,9'a indi. 0,50–0,55 sütunu taramanın bir parçası; o barajlarda bulanık yine karar verir.
- **Model dahil:** zamana göre kapsam %96,0'dan %98,3'e çıktı, doğruluk aynı (%99,5). Önceden 0,75'lik yanlış bulanık aday
  modelin doğru tahminiyle yarışıp satırı belirsiz bırakıyordu; şimdi model öne geçiyor. Bulanığın en iyi aday olduğu
  satır yok.
- Kurala göre seçilen baraj yine 0,50, önerilen 0,55; kararla 0,60.

### Yeniden eğitilen model (İP4-4, 20.12.2026)

Önceki model `berturk-2026-12-14-d0792f05`, yeni model `berturk-2026-12-20-a6d29a4a`: eğitim verisinde her hesap hareketinde
islAmc (kesin uymayana 99), kart satırında `islTur` modele girmez (`tur=-`), taksitli mi özelliği (`taksit=1/0`). Modelsiz
düzen modeli kullanmadığı için aynı kaldı. Önceki modelin tabloları [kalibrasyon/mock-model-onceki.md](kalibrasyon/mock-model-onceki.md)
(CSV, SVG yanında).

| Model dahil | 0,50–0,55: kapsam / doğruluk | **0,60 (kullanılan)**: kapsam / doğruluk | 0,65: kapsam / doğruluk |
|---|---|---|---|
| Birini dışarıda bırak, önceki model | %97,9 / %99,5 | %97,9 / %99,5 | %97,4 / %99,5 |
| Birini dışarıda bırak, yeni model | %98,9 / %98,4 | %98,4 / %98,9 | %97,4 / %100 |
| Zamana göre, önceki model | %98,3 / %99,5 | %98,3 / %99,5 | %98,3 / %99,5 |
| Zamana göre, yeni model | %99,3 / %98,7 | **%99,0 / %99,0** | %98,0 / %99,7 |

- Yeni model daha çok satıra karar veriyor (0,60'ta zamana göre kapsam +0,7 puan), doğruluğu 0,5 puan düşük; ikisi de
  %95 koşulunun çok üstünde. Seçilen baraj yine 0,50, önerilen 0,55; baraj 0,60 kalıyor.
- Fark sentetik veride küçük ve yerel işyeri adlarının modelde nasıl ayrıldığına bağlı; karar yeni test setiyle verilecek.

## Yeniden üretme

```powershell
cd mock-hhs; .venv\Scripts\python scripts\export_labels.py; cd ..
cd ai-service; .venv\Scripts\python -m eval.model_scores data\labels_debit_dense.csv eval\cache\debit_dense_scored.csv; cd ..
cd api
dotnet run --project tools/FinCopilot.RuleEval -- --calibrate-threshold ..\ai-service\eval\cache\debit_dense_scored.csv ..\docs\degerlendirme\kalibrasyon\mock-model.csv ..\docs\degerlendirme\kalibrasyon\mock-model.md
dotnet run --project tools/FinCopilot.RuleEval -- --calibrate-threshold ..\ai-service\data\labels_debit_dense.csv ..\docs\degerlendirme\kalibrasyon\mock-modelsiz.csv ..\docs\degerlendirme\kalibrasyon\mock-modelsiz.md
```
