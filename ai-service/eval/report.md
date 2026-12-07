# Kategorizasyon değerlendirmesi

Hedef: tam kaskadda doğruluk ≥ 0.90. Model: TF-IDF (karakter 2–5 + kelime 1–2) + yapısal alanlar → LogisticRegression (C=4.0). ML eşiği 0.60.

Eğitim verisi: sentetik 4120 satır (110 şablon) + çoğaltma 4588 satır (sözlük, kişi transferleri; LLM ad listesi var). Karma `71da6d8a375e`.

## 1. Sentetik, şablon bazlı 5 katlı çapraz doğrulama

4120 satır, 25 kategori.

| Skor | Doğruluk | Macro-F1 |
|---|---|---|
| Yalnız ML (eşiksiz) | 0.751 | 0.610 |
| Yalnız ML (eşik 0.60, altı → diğer) | 0.487 | 0.596 |
| **Kurallar + ML** (eşik 0.60) | 0.957 | 0.880 |
| Kurallar + ML (eşiksiz) | 0.962 | 0.860 |
| **Kurallar + ML + LLM** (eşik 0.60) | 0.957 | 0.880 |

LLM: gönderilen 114, yanıt alınan 0, hata nedeniyle yanıtsız 114, kişi/kimlik nedeniyle gönderilmeyen 24.

**Uyarı: bazı LLM çağrıları başarısız oldu; bu LLM skoru eksik ölçümdür.**

Kurallar 3748 satıra (91.0%) karar verdi, doğruluğu 0.994. Kalan 372 satır ML'e gitti.

Eşik tablosu (ML'e giden satırlarda kapsama ve doğruluk; son sütun kurallar + ML kaskadı):

| Eşik | ML kapsama | ML kapsanan doğruluk | Kaskad doğruluk |
|---|---|---|---|
| 0.3 | 87.4% | 0.711 | 0.960 |
| 0.4 | 67.2% | 0.892 | 0.958 |
| 0.5 | 63.7% | 0.924 | 0.957 |
| 0.6 | 62.9% | 0.936 | 0.957 |
| 0.7 | 62.6% | 0.940 | 0.957 |
| 0.8 | 57.8% | 0.972 | 0.955 |
| 0.9 | 28.2% | 0.952 | 0.928 |

En sık hatalar, son kaskad (gerçek → tahmin):

- giyim → diger: 52
- burs-harclik → diger-gelir: 24
- abonelik → eglence: 24
- ulasim → diger: 20
- saglik-kozmetik → diger: 17
- ev-yasam → diger: 13
- ulasim → seyahat: 10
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
              seyahat       0.57      1.00      0.72        13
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
| Yalnız ML (eşiksiz) | 0.778 | 0.636 |
| Yalnız ML (eşik 0.60, altı → diğer) | 0.642 | 0.600 |
| **Kurallar + ML** (eşik 0.60) | 0.738 | 0.694 |
| Kurallar + ML (eşiksiz) | 0.839 | 0.721 |
| **Kurallar + ML + LLM** (eşik 0.60) | 0.943 | 0.784 |

LLM: gönderilen 62, yanıt alınan 62, hata nedeniyle yanıtsız 0, kişi/kimlik nedeniyle gönderilmeyen 0.

Kurallar 58 satıra (20.8%) karar verdi, doğruluğu 0.966. Kalan 221 satır ML'e gitti.

Eşik tablosu (ML'e giden satırlarda kapsama ve doğruluk; son sütun kurallar + ML kaskadı):

| Eşik | ML kapsama | ML kapsanan doğruluk | Kaskad doğruluk |
|---|---|---|---|
| 0.3 | 87.3% | 0.886 | 0.817 |
| 0.4 | 82.4% | 0.912 | 0.803 |
| 0.5 | 76.0% | 0.929 | 0.767 |
| 0.6 | 71.9% | 0.931 | 0.738 |
| 0.7 | 66.5% | 0.939 | 0.703 |
| 0.8 | 60.6% | 0.940 | 0.663 |
| 0.9 | 47.1% | 0.942 | 0.566 |

En sık hatalar, son kaskad (gerçek → tahmin):

- market → yeme-icme: 2
- ulasim → seyahat: 2
- egitim → ev-yasam: 2
- yeme-icme → giyim: 1
- elektronik → telefon-internet: 1
- ev-yasam → yeme-icme: 1
- egitim → abonelik: 1
- yeme-icme → ulasim: 1
- serbest-gelir → transfer-gelen: 1
- maas → transfer-gelen: 1
- burs-harclik → transfer-gelen: 1
- aidat → transfer-giden: 1

<details><summary>Sınıf bazında (son kaskad)</summary>

```
                  precision    recall  f1-score   support

        abonelik       0.95      1.00      0.97        18
           aidat       0.00      0.00      0.00         1
       akaryakit       1.00      1.00      1.00        12
   banka-masrafi       1.00      1.00      1.00         2
    burs-harclik       0.00      0.00      0.00         1
           diger       1.00      1.00      1.00        12
        dogalgaz       1.00      1.00      1.00         5
          egitim       1.00      0.75      0.86        12
         eglence       1.00      1.00      1.00        17
        elektrik       1.00      1.00      1.00         5
      elektronik       1.00      0.93      0.97        15
        ev-yasam       0.88      0.94      0.91        16
           giyim       0.95      1.00      0.98        21
            iade       1.00      1.00      1.00         4
            kira       1.00      1.00      1.00         1
            maas       0.00      0.00      0.00         1
          market       1.00      0.92      0.96        25
     nakit-cekim       1.00      1.00      1.00         2
 saglik-kozmetik       1.00      1.00      1.00        18
   serbest-gelir       0.00      0.00      0.00         1
         seyahat       0.89      1.00      0.94        16
              su       1.00      1.00      1.00         4
telefon-internet       0.89      1.00      0.94         8
  transfer-gelen       0.57      1.00      0.73         4
  transfer-giden       0.75      1.00      0.86         6
          ulasim       0.95      0.90      0.93        21
       vergi-sgk       0.00      0.00      0.00         1
       yeme-icme       0.90      0.93      0.92        30

        accuracy                           0.94       279
       macro avg       0.78      0.80      0.78       279
    weighted avg       0.93      0.94      0.94       279

```
</details>

Eğitim–elle set kesişimi: normalize açıklama birebir 0; ilk sözcüğü eğitimde geçen 144/279 (marka ya da sektör sözcüğü olabilir, bilgi amaçlı).

Elle setin etiketleri henüz kontrol edilmedi (checked=evet satır yok).
