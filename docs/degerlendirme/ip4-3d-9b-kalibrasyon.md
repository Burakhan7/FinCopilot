# İP4-3d-9b baraj kalibrasyonu (Mock)

Tarih: 20.12.2026. Tasarım: [ip4-3d-9b-mcc-yayilimi.md](../ip4-3d-9b-mcc-yayilimi.md) §4.4, karar D13.
Üretilen tablolar (elle düzenlenmez): [kalibrasyon/mock-model.md](kalibrasyon/mock-model.md) (model dahil, üretimdeki
düzen) ve [kalibrasyon/mock-modelsiz.md](kalibrasyon/mock-modelsiz.md) (model yok: ai-service'e ulaşılamadığında), yanlarında
CSV ve SVG grafik.

> **Geçici, temkinli baraj.** Sonuç sentetik veriden. Gerçek ÖHVPS/BKM verisiyle ve yeni test setiyle yeniden kalibre
> edilecek. Baraj config'e yazılmadan önce Burakhan'a sorulur; şimdilik `Enrichment:FusionThreshold = 0,60`.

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

| Düzen | Baraj 0,50–0,60: kapsam / doğruluk | 0,80: kapsam / doğruluk | Seçilen → önerilen |
|---|---|---|---|
| Model dahil, birini dışarıda bırak | %97,9 / %99,5 | %92,1 / %100 | 0,50 → **0,55** |
| Model dahil, zamana göre | %96,0 / %99,5 | %92,2 / %99,9 | |
| Modelsiz, birini dışarıda bırak | %93,1 / %100 | %93,1 / %100 | 0,50 → 0,55 |
| Modelsiz, zamana göre | %95,5 / %97,5 | %92,9 / %99,9 | |

![Model dahil: doğruluk ve kapsam](kalibrasyon/mock-model.svg)

### Bulgular

1. **Baraj 0,50 ile 0,60 arasında kapsam ve doğruluk aynı.** Güveni 0,50–0,60 arasında olan karar yok. Mock'a göre
   seçilen 0,50 (taramanın alt sınırı), önerilen 0,55. Barajı 0,60'tan 0,55'e indirmek Mock'ta hiçbir satırı
   değiştirmiyor.
2. **Bulanık yayılımın tek başına karar verdiği satırlar zayıf.** Modelsiz zamana göre düzende 48 bulanık kararın 5'i
   doğru (yalnız YILDIZ KASABI). ATLAS BOWLING son 2 ayda hiç görülmedi, ATLAS BOWLING CAFE görüldü: 43 eski satır kafe
   (yeme-içme) sanıldı. Model dahil düzende bulanık yayılım hiçbir kararın gerekçesinde kazanan kaynak olmadı (bu satırlarda
   model başka kategoriyi daha yüksek skorla önerdi ya da fark payı karar vermedi). Modelsiz doğruluk yine de %97,5.

### Açık soru (Burakhan)

- Baraj: Mock'a göre 0,55. Kapsam 0,60 ile aynı olduğu için **0,60'ın korunmasını** öneriyorum. Yeni test seti gelince
  yeniden koşulur.
- Bulanık yayılım modelsiz durumda (ai-service kapalı) yanıltıcı olabilir. Seçenekler: bulanık skoru 0,75'te bırakmak
  (modelsiz doğruluk yine %97,5, risk rapor ediliyor), bulanık skoru barajın altına çekmek (tek başına karar vermez,
  pratikte kapanır) ya da model yokken bulanığı kullanmamak.

## Yeniden üretme

```powershell
cd mock-hhs; .venv\Scripts\python scripts\export_labels.py; cd ..
cd ai-service; .venv\Scripts\python -m eval.model_scores data\labels_debit_dense.csv eval\cache\debit_dense_scored.csv; cd ..
cd api
dotnet run --project tools/FinCopilot.RuleEval -- --calibrate-threshold ..\ai-service\eval\cache\debit_dense_scored.csv ..\docs\degerlendirme\kalibrasyon\mock-model.csv ..\docs\degerlendirme\kalibrasyon\mock-model.md
dotnet run --project tools/FinCopilot.RuleEval -- --calibrate-threshold ..\ai-service\data\labels_debit_dense.csv ..\docs\degerlendirme\kalibrasyon\mock-modelsiz.csv ..\docs\degerlendirme\kalibrasyon\mock-modelsiz.md
```
