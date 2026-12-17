# İP4 kategorizasyon sonuçları

`python -m eval.evaluate` üretir, elle düzenlenmez. Tarih: 16.12.2026. Eğitim verisi 9248 satır, karma `d0792f05a425`.

Sistem önce kesin .NET kurallarını ve işyeri listesini uygular, kalanı yerel model tahmin eder. Parantez içindeki aralık, farklı tohumlarla yapılan üç eğitimin en düşük ve en yüksek skorudur.

## 1. Test seti (gerçek ekstreler)

Bağımsız set: işyeri listesi dondurulduktan sonra toplandı, etiketleri Burakhan verdi. Başarı kararı bu sete göredir.

234 satır, 13 kategori. Kurallar 12 satıra karar verdi, 12 tanesi doğru; kalan 222 satır modele gitti.

### (a) Bütün satırlar

| Sistem | Doğruluk | Macro-F1 |
|---|---|---|
| Yalnız kurallar (kalanı diğer) | 0,098 | 0,120 |
| Kurallar + BERTurk uncased (varsayılan) | 0,536 (0,521–0,547) | 0,364 (0,322–0,398) |
| Kurallar + TF-IDF + LogisticRegression | 0,423 | 0,355 |
| Kurallar + Bilge-embedding-1B + LoRA | 0,396 (0,389–0,402) | 0,295 (0,274–0,335) |

BERTurk uncased (varsayılan), ilk tohum: macro-F1 0,372, %95 güven aralığı 0,309–0,445. Hedef (macro-F1 ≥ 0,900) **tutmadı**.

### (b) İşyeri listede olmayan harcamalar (85 satır)

| Sistem | Doğruluk | Macro-F1 |
|---|---|---|
| Kurallar + BERTurk uncased (varsayılan) | 0,561 (0,541–0,576) | 0,503 (0,483–0,528) |
| Kurallar + TF-IDF + LogisticRegression | 0,471 | 0,382 |
| Kurallar + Bilge-embedding-1B + LoRA | 0,302 (0,153–0,435) | 0,217 (0,081–0,372) |

### Güven (BERTurk uncased (varsayılan), ilk tohum, modele giden satırlar)

| Güven ≥ | Satır payı | Bu satırlarda doğruluk |
|---|---|---|
| 0,50 | %93 | 0,524 |
| 0,60 | %86 | 0,531 |
| 0,70 | %78 | 0,572 |
| 0,80 | %66 | 0,671 |
| 0,90 | %64 | 0,688 |
| 0,95 | %47 | 0,750 |

### En sık hatalar (gerçek → tahmin)

- kredi-karti-odemesi → banka-masrafi: 24
- burs-harclik → diger-gelir: 15
- kendi-hesaplari-arasi → diger-gelir: 6
- market → ulasim: 6
- kendi-hesaplari-arasi → telefon-internet: 5
- diger → nakit-cekim: 5
- abonelik → nakit-cekim: 5
- yeme-icme → ulasim: 4
- yeme-icme → nakit-cekim: 4
- market → yeme-icme: 4
- yeme-icme → eglence: 3
- burs-harclik → telefon-internet: 3

5'ten az örneği olan kategoriler macro-F1'i çok oynatır: aidat, eglence, saglik-kozmetik.

<details><summary>Kategori bazında</summary>

```
                       precision    recall  f1-score   support

             abonelik       1.00      0.29      0.44         7
                aidat       0.00      0.00      0.00         2
        banka-masrafi       0.71      0.98      0.83        61
         burs-harclik       1.00      0.05      0.10        19
                diger       0.43      0.27      0.33        11
              eglence       0.00      0.00      0.00         3
kendi-hesaplari-arasi       1.00      0.29      0.45        17
  kredi-karti-odemesi       1.00      0.14      0.25        28
               market       0.91      0.65      0.75        31
          nakit-cekim       0.29      1.00      0.45         7
      saglik-kozmetik       0.00      0.00      0.00         2
               ulasim       0.47      0.90      0.62        10
            yeme-icme       0.81      0.47      0.60        36

            micro avg       0.67      0.55      0.60       234
            macro avg       0.59      0.39      0.37       234
         weighted avg       0.78      0.55      0.55       234
```

</details>

## 2. Geliştirme seti

Elle yazılmış açıklamalar. Hataları incelenip sistem iyileştirildiği için **bağımsız kanıt değildir**; satırların dağılımı da gerçek harcama dağılımı değildir. Etiketler taslaktır.

279 satır, 28 kategori. Kurallar 100 satıra karar verdi, 97 tanesi doğru; kalan 179 satır modele gitti.

### (a) Bütün satırlar

| Sistem | Doğruluk | Macro-F1 |
|---|---|---|
| Yalnız kurallar (kalanı diğer) | 0,391 | 0,474 |
| Kurallar + BERTurk uncased (varsayılan) | 0,903 (0,889–0,914) | 0,919 (0,913–0,931) |
| Kurallar + TF-IDF + LogisticRegression | 0,892 | 0,920 |
| Kurallar + Bilge-embedding-1B + LoRA | 0,891 (0,875–0,900) | 0,877 (0,864–0,903) |

BERTurk uncased (varsayılan), ilk tohum: macro-F1 0,913, %95 güven aralığı 0,865–0,942.

### (b) İşyeri listede olmayan harcamalar (162 satır)

| Sistem | Doğruluk | Macro-F1 |
|---|---|---|
| Kurallar + BERTurk uncased (varsayılan) | 0,872 (0,846–0,895) | 0,878 (0,843–0,906) |
| Kurallar + TF-IDF + LogisticRegression | 0,846 | 0,856 |
| Kurallar + Bilge-embedding-1B + LoRA | 0,858 (0,833–0,877) | 0,862 (0,858–0,871) |

### Güven (BERTurk uncased (varsayılan), ilk tohum, modele giden satırlar)

| Güven ≥ | Satır payı | Bu satırlarda doğruluk |
|---|---|---|
| 0,50 | %96 | 0,854 |
| 0,60 | %93 | 0,862 |
| 0,70 | %90 | 0,888 |
| 0,80 | %88 | 0,905 |
| 0,90 | %85 | 0,934 |
| 0,95 | %82 | 0,952 |

### En sık hatalar (gerçek → tahmin)

- giyim → eglence: 2
- elektronik → ev-yasam: 2
- diger → kredi-karti-odemesi: 2
- market → diger: 1
- market → yeme-icme: 1
- market → elektronik: 1
- yeme-icme → eglence: 1
- ulasim → abonelik: 1
- ulasim → seyahat: 1
- giyim → saglik-kozmetik: 1
- giyim → abonelik: 1
- elektronik → saglik-kozmetik: 1

5'ten az örneği olan kategoriler macro-F1'i çok oynatır: aidat, banka-masrafi, burs-harclik, iade, kira, maas, nakit-cekim, serbest-gelir, su, transfer-gelen, vergi-sgk.

<details><summary>Kategori bazında</summary>

```
                  precision    recall  f1-score   support

        abonelik       0.85      0.94      0.89        18
           aidat       1.00      1.00      1.00         1
       akaryakit       0.92      1.00      0.96        12
   banka-masrafi       1.00      1.00      1.00         2
    burs-harclik       1.00      1.00      1.00         1
           diger       0.83      0.83      0.83        12
        dogalgaz       1.00      0.80      0.89         5
          egitim       1.00      0.92      0.96        12
         eglence       0.75      0.88      0.81        17
        elektrik       1.00      1.00      1.00         5
      elektronik       0.83      0.67      0.74        15
        ev-yasam       0.88      0.88      0.88        16
           giyim       1.00      0.81      0.89        21
            iade       1.00      1.00      1.00         4
            kira       0.50      1.00      0.67         1
            maas       1.00      1.00      1.00         1
          market       1.00      0.88      0.94        25
     nakit-cekim       1.00      1.00      1.00         2
 saglik-kozmetik       0.82      1.00      0.90        18
   serbest-gelir       1.00      1.00      1.00         1
         seyahat       0.87      0.81      0.84        16
              su       1.00      1.00      1.00         4
telefon-internet       0.80      1.00      0.89         8
  transfer-gelen       0.75      0.75      0.75         4
  transfer-giden       1.00      0.83      0.91         6
          ulasim       0.90      0.86      0.88        21
       vergi-sgk       1.00      1.00      1.00         1
       yeme-icme       0.93      0.93      0.93        30

       micro avg       0.90      0.89      0.89       279
       macro avg       0.92      0.92      0.91       279
    weighted avg       0.90      0.89      0.89       279
```

</details>

## Sızıntı denetimi

- Geliştirme seti ile eğitim verisinin birebir aynı açıklaması: 0
- Test seti ile eğitim verisinin birebir aynı açıklaması: 0
