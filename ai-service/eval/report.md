# Kategorizasyon modeli değerlendirmesi

Model: TF-IDF (karakter 2–5 + kelime 1–2) + yapısal alanlar → LogisticRegression (C=4.0). Eşik 0.60. Veri: `labels_synthetic.csv` sha256 `994c8abb044c`.

## 1. Sentetik, şablon bazlı 5 katlı çapraz doğrulama (110 şablon; her tahmin, o şablonu görmemiş modelden)

4120 satır, 25 kategori.

| Aşama | Doğruluk | Macro-F1 |
|---|---|---|
| Yalnız ML (eşiksiz) | 0.394 | 0.326 |
| ML → none (eşik 0.60) | 0.156 | 0.256 |

| Eşik | Kapsama | Kapsanan doğruluk |
|---|---|---|
| 0.3 | 59.4% | 0.496 |
| 0.4 | 41.9% | 0.568 |
| 0.5 | 33.0% | 0.616 |
| 0.6 | 23.9% | 0.651 |
| 0.7 | 19.3% | 0.721 |
| 0.8 | 16.6% | 0.719 |
| 0.9 | 10.8% | 0.806 |

En sık karışanlar (gerçek → tahmin):

- yeme-icme → abonelik: 240
- ulasim → yeme-icme: 210
- yeme-icme → ulasim: 169
- ulasim → abonelik: 148
- ulasim → eglence: 132
- yeme-icme → giyim: 122
- kredi-karti-odemesi → elektronik: 107
- abonelik → eglence: 92
- eglence → abonelik: 82
- kredi-karti-odemesi → kira: 74

<details><summary>Sınıf bazında (yalnız ML)</summary>

```
                       precision    recall  f1-score   support

             abonelik       0.17      0.39      0.23       285
                aidat       0.00      0.00      0.00        24
            akaryakit       0.00      0.00      0.00        97
        banka-masrafi       0.92      0.97      0.95       190
         burs-harclik       1.00      0.45      0.62        44
                diger       0.00      0.00      0.00         4
             dogalgaz       0.00      0.00      0.00        24
              eglence       0.00      0.00      0.00       168
             elektrik       0.00      0.00      0.00        48
           elektronik       0.06      0.58      0.11        12
             ev-yasam       0.04      0.21      0.07        19
                giyim       0.07      0.17      0.10       120
kendi-hesaplari-arasi       0.86      1.00      0.92       142
                 kira       0.33      0.68      0.44        74
  kredi-karti-odemesi       0.00      0.00      0.00       236
                 maas       0.93      1.00      0.96        50
               market       0.78      0.67      0.72       576
      saglik-kozmetik       0.42      0.29      0.34       152
        serbest-gelir       1.00      0.92      0.96        51
              seyahat       0.05      0.46      0.09        13
                   su       0.00      0.00      0.00        24
     telefon-internet       0.99      1.00      0.99        72
               ulasim       0.07      0.03      0.05       573
            vergi-sgk       0.08      0.12      0.10        32
            yeme-icme       0.62      0.42      0.50      1090

             accuracy                           0.39      4120
            macro avg       0.34      0.37      0.33      4120
         weighted avg       0.44      0.39      0.40      4120

```
</details>

Not: şu kategoriler bazı katlarda eğitim tarafında hiç yoktu (bütün örnekleri tek şablondan), ML o katta bunları bilemez: aidat, diger, dogalgaz, elektrik, su.

## 2. Elle yazılmış set (bütün sentetik veriyle eğitilmiş model)

279 satır, 28 kategori.

| Aşama | Doğruluk | Macro-F1 |
|---|---|---|
| Yalnız ML (eşiksiz) | 0.337 | 0.288 |
| ML → none (eşik 0.60) | 0.229 | 0.234 |

| Eşik | Kapsama | Kapsanan doğruluk |
|---|---|---|
| 0.3 | 58.4% | 0.479 |
| 0.4 | 42.3% | 0.576 |
| 0.5 | 31.9% | 0.685 |
| 0.6 | 25.4% | 0.746 |
| 0.7 | 19.7% | 0.818 |
| 0.8 | 15.1% | 0.905 |
| 0.9 | 11.1% | 0.871 |

En sık karışanlar (gerçek → tahmin):

- elektronik → seyahat: 9
- yeme-icme → abonelik: 7
- yeme-icme → saglik-kozmetik: 6
- market → yeme-icme: 5
- giyim → seyahat: 5
- seyahat → giyim: 4
- transfer-giden → kira: 4
- ulasim → saglik-kozmetik: 3
- giyim → yeme-icme: 3
- giyim → market: 3

<details><summary>Sınıf bazında (yalnız ML)</summary>

```
                  precision    recall  f1-score   support

        abonelik       0.23      0.44      0.30        18
           aidat       1.00      1.00      1.00         1
       akaryakit       1.00      0.75      0.86        12
   banka-masrafi       0.18      1.00      0.31         2
    burs-harclik       0.50      1.00      0.67         1
           diger       0.00      0.00      0.00        12
        dogalgaz       0.50      0.20      0.29         5
          egitim       0.00      0.00      0.00        12
         eglence       0.42      0.29      0.34        17
        elektrik       0.25      0.20      0.22         5
      elektronik       0.50      0.20      0.29        15
        ev-yasam       0.60      0.19      0.29        16
           giyim       0.17      0.24      0.20        21
            iade       0.00      0.00      0.00         4
            kira       0.20      1.00      0.33         1
            maas       0.00      0.00      0.00         1
          market       0.52      0.60      0.56        25
     nakit-cekim       0.00      0.00      0.00         2
 saglik-kozmetik       0.15      0.28      0.19        18
   serbest-gelir       0.33      1.00      0.50         1
         seyahat       0.26      0.50      0.34        16
              su       0.00      0.00      0.00         4
telefon-internet       0.57      0.50      0.53         8
  transfer-gelen       0.00      0.00      0.00         4
  transfer-giden       0.00      0.00      0.00         6
          ulasim       0.60      0.43      0.50        21
       vergi-sgk       0.00      0.00      0.00         1
       yeme-icme       0.32      0.40      0.36        30

       micro avg       0.34      0.34      0.34       279
       macro avg       0.30      0.37      0.29       279
    weighted avg       0.35      0.34      0.32       279

```
</details>

Elle setin etiketleri henüz kontrol edilmedi (checked=evet satır yok).
