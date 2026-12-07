# Kategorizasyon değerlendirmesi

Hedef: tam kaskadda doğruluk ≥ 0.90. Model: TF-IDF (karakter 2–5 + kelime 1–2) + yapısal alanlar → LogisticRegression (C=4.0). ML eşiği 0.60.

Eğitim verisi: sentetik 4120 satır (110 şablon) + çoğaltma 2556 satır (sözlük, kişi transferleri; LLM ad listesi yok (python -m train.generate_names ile üretilir)). Karma `0d53ed81111b`.

## 1. Sentetik, şablon bazlı 5 katlı çapraz doğrulama

4120 satır, 25 kategori.

| Skor | Doğruluk | Macro-F1 |
|---|---|---|
| Yalnız ML (eşiksiz) | 0.604 | 0.531 |
| Yalnız ML (eşik 0.60, altı → diğer) | 0.374 | 0.527 |
| **Kurallar + ML** (eşik 0.60) | 0.957 | 0.877 |
| Kurallar + ML (eşiksiz) | 0.964 | 0.866 |
| Kurallar + ML + LLM | – | – |

LLM skoru için: `AI_LLM_ENABLED=true`, `GEMINI_API_KEY` ve `python -m eval.evaluate --llm`.

Kurallar 3748 satıra (91.0%) karar verdi, doğruluğu 0.994. Kalan 372 satır ML'e gitti.

Eşik tablosu (ML'e giden satırlarda kapsama ve doğruluk; son sütun kurallar + ML kaskadı):

| Eşik | ML kapsama | ML kapsanan doğruluk | Kaskad doğruluk |
|---|---|---|---|
| 0.3 | 84.1% | 0.738 | 0.960 |
| 0.4 | 73.9% | 0.833 | 0.959 |
| 0.5 | 70.2% | 0.854 | 0.958 |
| 0.6 | 63.7% | 0.924 | 0.957 |
| 0.7 | 60.2% | 0.933 | 0.955 |
| 0.8 | 37.4% | 0.928 | 0.936 |
| 0.9 | 17.2% | 0.969 | 0.920 |

En sık hatalar, son kaskad (gerçek → tahmin):

- giyim → diger: 52
- burs-harclik → diger-gelir: 24
- abonelik → eglence: 24
- saglik-kozmetik → diger: 17
- ulasim → diger: 17
- ulasim → seyahat: 13
- ev-yasam → diger: 13
- elektronik → diger: 6
- diger → egitim: 4
- yeme-icme → diger: 3
- eglence → diger: 2
- market → diger: 1

<details><summary>Sınıf bazında (son kaskad)</summary>

```
                       precision    recall  f1-score   support

             abonelik       1.00      0.92      0.96       285
                aidat       1.00      1.00      1.00        24
            akaryakit       1.00      1.00      1.00        97
        banka-masrafi       1.00      1.00      1.00       190
         burs-harclik       1.00      0.45      0.62        44
                diger       0.00      0.00      0.00         4
             dogalgaz       1.00      1.00      1.00        24
              eglence       0.87      0.99      0.93       168
             elektrik       1.00      1.00      1.00        48
           elektronik       1.00      0.50      0.67        12
             ev-yasam       0.86      0.32      0.46        19
                giyim       1.00      0.57      0.72       120
kendi-hesaplari-arasi       1.00      1.00      1.00       142
                 kira       1.00      1.00      1.00        74
  kredi-karti-odemesi       1.00      1.00      1.00       236
                 maas       1.00      1.00      1.00        50
               market       1.00      1.00      1.00       576
      saglik-kozmetik       1.00      0.89      0.94       152
        serbest-gelir       1.00      1.00      1.00        51
              seyahat       0.50      1.00      0.67        13
                   su       1.00      1.00      1.00        24
     telefon-internet       1.00      1.00      1.00        72
               ulasim       1.00      0.95      0.97       573
            vergi-sgk       1.00      1.00      1.00        32
            yeme-icme       1.00      1.00      1.00      1090

            micro avg       0.96      0.96      0.96      4120
            macro avg       0.93      0.86      0.88      4120
         weighted avg       0.99      0.96      0.97      4120

```
</details>

## 2. Elle yazılmış set (bütün eğitim verisiyle eğitilmiş model)

279 satır, 28 kategori.

| Skor | Doğruluk | Macro-F1 |
|---|---|---|
| Yalnız ML (eşiksiz) | 0.738 | 0.614 |
| Yalnız ML (eşik 0.60, altı → diğer) | 0.591 | 0.576 |
| **Kurallar + ML** (eşik 0.60) | 0.688 | 0.670 |
| Kurallar + ML (eşiksiz) | 0.803 | 0.700 |
| Kurallar + ML + LLM | – | – |

LLM skoru için: `AI_LLM_ENABLED=true`, `GEMINI_API_KEY` ve `python -m eval.evaluate --llm`.

Kurallar 58 satıra (20.8%) karar verdi, doğruluğu 0.966. Kalan 221 satır ML'e gitti.

Eşik tablosu (ML'e giden satırlarda kapsama ve doğruluk; son sütun kurallar + ML kaskadı):

| Eşik | ML kapsama | ML kapsanan doğruluk | Kaskad doğruluk |
|---|---|---|---|
| 0.3 | 80.5% | 0.882 | 0.771 |
| 0.4 | 76.0% | 0.899 | 0.749 |
| 0.5 | 71.5% | 0.905 | 0.720 |
| 0.6 | 66.5% | 0.912 | 0.688 |
| 0.7 | 60.6% | 0.918 | 0.652 |
| 0.8 | 52.9% | 0.923 | 0.602 |
| 0.9 | 39.4% | 0.920 | 0.509 |

En sık hatalar, son kaskad (gerçek → tahmin):

- yeme-icme → diger: 12
- giyim → diger: 12
- seyahat → diger: 8
- elektronik → diger: 7
- ulasim → diger: 6
- saglik-kozmetik → diger: 6
- eglence → diger: 6
- ev-yasam → diger: 4
- abonelik → diger: 4
- market → diger: 3
- market → yeme-icme: 2
- egitim → diger: 2

<details><summary>Sınıf bazında (son kaskad)</summary>

```
                  precision    recall  f1-score   support

        abonelik       0.93      0.78      0.85        18
           aidat       0.00      0.00      0.00         1
       akaryakit       1.00      0.92      0.96        12
   banka-masrafi       1.00      1.00      1.00         2
    burs-harclik       0.00      0.00      0.00         1
           diger       0.14      1.00      0.25        12
        dogalgaz       1.00      0.80      0.89         5
          egitim       1.00      0.75      0.86        12
         eglence       1.00      0.65      0.79        17
        elektrik       1.00      1.00      1.00         5
      elektronik       0.88      0.47      0.61        15
        ev-yasam       1.00      0.69      0.81        16
           giyim       0.89      0.38      0.53        21
            iade       1.00      1.00      1.00         4
            kira       1.00      1.00      1.00         1
            maas       0.00      0.00      0.00         1
          market       0.95      0.80      0.87        25
     nakit-cekim       1.00      1.00      1.00         2
 saglik-kozmetik       1.00      0.67      0.80        18
   serbest-gelir       0.00      0.00      0.00         1
         seyahat       0.88      0.44      0.58        16
              su       1.00      1.00      1.00         4
telefon-internet       0.89      1.00      0.94         8
  transfer-gelen       0.57      1.00      0.73         4
  transfer-giden       0.75      1.00      0.86         6
          ulasim       0.93      0.67      0.78        21
       vergi-sgk       0.00      0.00      0.00         1
       yeme-icme       0.84      0.53      0.65        30

        accuracy                           0.69       279
       macro avg       0.74      0.66      0.67       279
    weighted avg       0.88      0.69      0.74       279

```
</details>

Eğitim–elle set kesişimi: normalize açıklama birebir 0; ilk sözcüğü eğitimde geçen 99/279 (marka ya da sektör sözcüğü olabilir, bilgi amaçlı).

Elle setin etiketleri henüz kontrol edilmedi (checked=evet satır yok).
