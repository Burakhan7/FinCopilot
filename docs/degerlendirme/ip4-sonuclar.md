# İP4 kategorizasyon sonuçları

`python -m eval.evaluate` üretir, elle düzenlenmez. Tarih: 21.12.2026. Eğitim verisi 9248 satır, karma `a6d29a4a7ea9`, model anahtarı `1f462f92c3ca`.

Sistem önce kesin .NET kurallarını ve işyeri listesini uygular, kalanı yerel model tahmin eder. Parantez içindeki aralık, farklı tohumlarla yapılan üç eğitimin en düşük ve en yüksek skorudur.

"Önceki model" satırları, önceki eğitimin (anahtar `d0792f05a425`) aynı setlerdeki tahminleridir; kurallar ikisinde de güncel kurallardır, fark yalnız modeldir.

## 1. Test seti (gerçek ekstreler)

Bağımsız set: işyeri listesi dondurulduktan sonra toplandı, etiketleri Burakhan verdi. Başarı kararı bu sete göredir.

234 satır, 13 kategori. Kurallar 102 satıra karar verdi, 61 tanesi doğru; kalan 132 satır modele gitti.

### (a) Bütün satırlar (katı)

| Sistem | Doğruluk | Macro-F1 |
|---|---|---|
| Yalnız kurallar (kalanı diğer) | 0,261 | 0,202 |
| Kurallar + BERTurk uncased (varsayılan) | 0,521 (0,513–0,534) | 0,326 (0,297–0,359) |
| Kurallar + BERTurk uncased (varsayılan), önceki model | 0,531 (0,521–0,538) | 0,354 (0,328–0,379) |
| Kurallar + TF-IDF + LogisticRegression | 0,440 | 0,351 |
| Kurallar + TF-IDF + LogisticRegression, önceki model | 0,427 | 0,331 |

### (a) D10 skoru

Kişi transferi tipindeki 42 satırda (kural motorunun hareket tipi) etiket ve tahmin yöne göre transfer-gelen/giden'e toplanır (D10: kişi transferinin amacı sorulmaz; kendi-hesaplari-arasi toplanmaz). 35 satırın etiketi değişti.

| Sistem | Doğruluk | Macro-F1 |
|---|---|---|
| Yalnız kurallar (kalanı diğer) | 0,406 | 0,364 |
| Kurallar + BERTurk uncased (varsayılan) | 0,667 (0,658–0,679) | 0,498 (0,467–0,534) |
| Kurallar + BERTurk uncased (varsayılan), önceki model | 0,677 (0,667–0,684) | 0,529 (0,501–0,556) |
| Kurallar + TF-IDF + LogisticRegression | 0,585 | 0,526 |
| Kurallar + TF-IDF + LogisticRegression, önceki model | 0,573 | 0,497 |

**D10'un bedeli** (D10 skoru − katı skor, tohum ortalaması):

| Sistem | Doğruluk farkı | Macro-F1 farkı |
|---|---|---|
| Yalnız kurallar (kalanı diğer) | +0,145 | +0,162 |
| Kurallar + BERTurk uncased (varsayılan) | +0,145 | +0,172 |
| Kurallar + BERTurk uncased (varsayılan), önceki model | +0,145 | +0,174 |
| Kurallar + TF-IDF + LogisticRegression | +0,145 | +0,175 |
| Kurallar + TF-IDF + LogisticRegression, önceki model | +0,145 | +0,167 |

BERTurk uncased (varsayılan), ilk tohum: macro-F1 0,359, %95 güven aralığı 0,308–0,429. Hedef (macro-F1 ≥ 0,900) **tutmadı**.

### (b) İşyeri listede olmayan harcamalar (81 satır)

| Sistem | Doğruluk | Macro-F1 |
|---|---|---|
| Kurallar + BERTurk uncased (varsayılan) | 0,556 (0,531–0,593) | 0,475 (0,393–0,560) |
| Kurallar + BERTurk uncased (varsayılan), önceki model | 0,551 (0,543–0,556) | 0,500 (0,475–0,533) |
| Kurallar + TF-IDF + LogisticRegression | 0,519 | 0,473 |
| Kurallar + TF-IDF + LogisticRegression, önceki model | 0,481 | 0,392 |

### Güven (BERTurk uncased (varsayılan), ilk tohum, modele giden satırlar)

| Güven ≥ | Satır payı | Bu satırlarda doğruluk |
|---|---|---|
| 0,50 | %87 | 0,557 |
| 0,60 | %79 | 0,596 |
| 0,70 | %60 | 0,759 |
| 0,80 | %58 | 0,779 |
| 0,90 | %56 | 0,770 |
| 0,95 | %53 | 0,814 |

### En sık hatalar (gerçek → tahmin)

- kredi-karti-odemesi → banka-masrafi: 28
- burs-harclik → transfer-gelen: 18
- diger → transfer-giden: 11
- yeme-icme → nakit-cekim: 10
- kendi-hesaplari-arasi → transfer-gelen: 6
- yeme-icme → ulasim: 6
- kendi-hesaplari-arasi → telefon-internet: 5
- market → ulasim: 4
- market → nakit-cekim: 3
- market → yeme-icme: 3
- eglence → transfer-giden: 2
- yeme-icme → market: 2

5'ten az örneği olan kategoriler macro-F1'i çok oynatır: aidat, eglence, saglik-kozmetik.

<details><summary>Kategori bazında</summary>

```
                       precision    recall  f1-score   support

             abonelik       1.00      0.71      0.83         7
                aidat       0.00      0.00      0.00         2
        banka-masrafi       0.68      0.98      0.81        61
         burs-harclik       1.00      0.05      0.10        19
                diger       0.00      0.00      0.00        11
              eglence       0.00      0.00      0.00         3
kendi-hesaplari-arasi       1.00      0.29      0.45        17
  kredi-karti-odemesi       0.00      0.00      0.00        28
               market       0.91      0.68      0.78        31
          nakit-cekim       0.30      1.00      0.47         7
      saglik-kozmetik       0.00      0.00      0.00         2
               ulasim       0.47      0.90      0.62        10
            yeme-icme       0.85      0.47      0.61        36

            micro avg       0.68      0.53      0.60       234
            macro avg       0.48      0.39      0.36       234
         weighted avg       0.64      0.53      0.51       234
```

</details>

## 2. Geliştirme seti

Elle yazılmış açıklamalar. Hataları incelenip sistem iyileştirildiği için **bağımsız kanıt değildir**; satırların dağılımı da gerçek harcama dağılımı değildir. Etiketler taslaktır.

279 satır, 28 kategori. Kurallar 112 satıra karar verdi, 109 tanesi doğru; kalan 167 satır modele gitti.

### (a) Bütün satırlar (katı)

| Sistem | Doğruluk | Macro-F1 |
|---|---|---|
| Yalnız kurallar (kalanı diğer) | 0,434 | 0,617 |
| Kurallar + BERTurk uncased (varsayılan) | 0,900 (0,896–0,903) | 0,933 (0,930–0,935) |
| Kurallar + BERTurk uncased (varsayılan), önceki model | 0,910 (0,896–0,921) | 0,943 (0,937–0,955) |
| Kurallar + TF-IDF + LogisticRegression | 0,896 | 0,937 |
| Kurallar + TF-IDF + LogisticRegression, önceki model | 0,896 | 0,937 |

### (a) D10 skoru

Kişi transferi tipindeki 12 satırda (kural motorunun hareket tipi) etiket ve tahmin yöne göre transfer-gelen/giden'e toplanır (D10: kişi transferinin amacı sorulmaz; kendi-hesaplari-arasi toplanmaz). 2 satırın etiketi değişti.

| Sistem | Doğruluk | Macro-F1 |
|---|---|---|
| Yalnız kurallar (kalanı diğer) | 0,434 | 0,587 |
| Kurallar + BERTurk uncased (varsayılan) | 0,900 (0,896–0,903) | 0,928 (0,925–0,930) |
| Kurallar + BERTurk uncased (varsayılan), önceki model | 0,910 (0,896–0,921) | 0,939 (0,932–0,952) |
| Kurallar + TF-IDF + LogisticRegression | 0,896 | 0,932 |
| Kurallar + TF-IDF + LogisticRegression, önceki model | 0,896 | 0,932 |

**D10'un bedeli** (D10 skoru − katı skor, tohum ortalaması):

| Sistem | Doğruluk farkı | Macro-F1 farkı |
|---|---|---|
| Yalnız kurallar (kalanı diğer) | +0,000 | −0,029 |
| Kurallar + BERTurk uncased (varsayılan) | +0,000 | −0,005 |
| Kurallar + BERTurk uncased (varsayılan), önceki model | +0,000 | −0,004 |
| Kurallar + TF-IDF + LogisticRegression | +0,000 | −0,005 |
| Kurallar + TF-IDF + LogisticRegression, önceki model | +0,000 | −0,005 |

BERTurk uncased (varsayılan), ilk tohum: macro-F1 0,935, %95 güven aralığı 0,894–0,951.

### (b) İşyeri listede olmayan harcamalar (162 satır)

| Sistem | Doğruluk | Macro-F1 |
|---|---|---|
| Kurallar + BERTurk uncased (varsayılan) | 0,856 (0,846–0,864) | 0,854 (0,841–0,870) |
| Kurallar + BERTurk uncased (varsayılan), önceki model | 0,872 (0,846–0,895) | 0,878 (0,843–0,906) |
| Kurallar + TF-IDF + LogisticRegression | 0,846 | 0,852 |
| Kurallar + TF-IDF + LogisticRegression, önceki model | 0,846 | 0,856 |

### Güven (BERTurk uncased (varsayılan), ilk tohum, modele giden satırlar)

| Güven ≥ | Satır payı | Bu satırlarda doğruluk |
|---|---|---|
| 0,50 | %97 | 0,864 |
| 0,60 | %95 | 0,886 |
| 0,70 | %91 | 0,908 |
| 0,80 | %89 | 0,912 |
| 0,90 | %86 | 0,937 |
| 0,95 | %81 | 0,963 |

### En sık hatalar (gerçek → tahmin)

- elektronik → ev-yasam: 2
- abonelik → telefon-internet: 2
- diger → kredi-karti-odemesi: 2
- market → diger: 1
- market → yeme-icme: 1
- market → elektronik: 1
- ulasim → abonelik: 1
- ulasim → seyahat: 1
- giyim → saglik-kozmetik: 1
- giyim → abonelik: 1
- giyim → eglence: 1
- giyim → diger: 1

5'ten az örneği olan kategoriler macro-F1'i çok oynatır: aidat, banka-masrafi, burs-harclik, iade, kira, maas, nakit-cekim, serbest-gelir, su, transfer-gelen, vergi-sgk.

<details><summary>Kategori bazında</summary>

```
                  precision    recall  f1-score   support

        abonelik       0.80      0.89      0.84        18
           aidat       1.00      1.00      1.00         1
       akaryakit       0.92      1.00      0.96        12
   banka-masrafi       1.00      1.00      1.00         2
    burs-harclik       1.00      1.00      1.00         1
           diger       0.77      0.83      0.80        12
        dogalgaz       1.00      0.80      0.89         5
          egitim       1.00      0.92      0.96        12
         eglence       0.79      0.88      0.83        17
        elektrik       1.00      1.00      1.00         5
      elektronik       0.83      0.67      0.74        15
        ev-yasam       0.88      0.88      0.88        16
           giyim       1.00      0.81      0.89        21
            iade       1.00      1.00      1.00         4
            kira       1.00      1.00      1.00         1
            maas       1.00      1.00      1.00         1
          market       1.00      0.88      0.94        25
     nakit-cekim       1.00      1.00      1.00         2
 saglik-kozmetik       0.82      1.00      0.90        18
   serbest-gelir       1.00      1.00      1.00         1
         seyahat       0.93      0.81      0.87        16
              su       1.00      1.00      1.00         4
telefon-internet       0.73      1.00      0.84         8
  transfer-gelen       1.00      1.00      1.00         4
  transfer-giden       1.00      1.00      1.00         6
          ulasim       0.90      0.86      0.88        21
       vergi-sgk       1.00      1.00      1.00         1
       yeme-icme       0.97      0.97      0.97        30

       micro avg       0.90      0.90      0.90       279
       macro avg       0.94      0.94      0.94       279
    weighted avg       0.91      0.90      0.90       279
```

</details>

## Sızıntı denetimi

- Geliştirme seti ile eğitim verisinin birebir aynı açıklaması: 0
- Test seti ile eğitim verisinin birebir aynı açıklaması: 0
