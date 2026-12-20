# İP4-3d-9b · Eski banka kartı hareketleri: MCC yayılımı, skor tabanlı karar ve baraj

> Tarih: 17 Aralık 2026. `docs/ip4-ip5-plan.md`'deki İP4-3d yol planına eklenir. İP4-3d-9'dan (banka kartı eşleştirmesi ve banka metni ayrıştırıcı) hemen sonra, İP4-3d-10'dan önce yapılır.
> İlke değişmez: **LLM konuşur, backend hesaplar, kural motoru karar verir.**

> **Teyit (Burakhan, 17.12.2026) — Bölüm 4.3'ün yerine geçer:** (1) kesin kaynaklar (K6, islAmc/islTur, `krsUnvan`, eşleştirmeler) birleştirmeye girmez, doğrudan kazanır; (2) ada dayanan kaynaklar (liste, bulanık yayılım, model) bir grup, kategori başına grubun en yükseği; (3) model yalnız en yüksek tahminiyle, skoru olasılık × 0,8 (kalibre edilir); (4) grup ile tam MCC aynı kategoride `1 − (1 − s_ad)(1 − s_mcc)`; (5) liste–MCC çelişkisinde liste kazanır, `lowConfidence`; (6) çarpanlı çelişki cezası yok: birleştirme **sonrası** ilk iki kategori farkı < 0,15 ise Kategorisiz; (7) tek çözücü bütün hareketlerde. Baraj şimdilik Mock'ta seçilen değerin **0,05 üstü**: "geçici, temkinli baraj; gerçek ÖHVPS/BKM verisiyle yeniden kalibre edilecek". Teşhis seti bulgusu: banka metninde terminal/işyeri no yok, `MUTABAKAT` işleme özgü (bkz. `docs/ip4-ip5-plan.md` İP4-3d).

## 1. Sorun

- ÖHVPS'te banka kartı kart hareketleri (09) yalnızca `donemDegeri` 0 ve -1 için gelir, yani yaklaşık son 2 ay. Kredi kartında ise 12 ekstre gelir.
- Hesap hareketleri 12 ay geriye gider. 2 aydan eski banka kartı harcamaları bu yüzden yalnızca bankanın ekstre metniyle gelir: `POS SATIŞ … İŞYERİ: X … PROV: …`. MCC ve temiz işyeri adı yoktur.
- İlk yüklemede banka kartı harcamalarının yaklaşık 10/12'si bu durumdadır. Bunları kategorize etmek ana iştir, yan iş değildir.

## 2. Alınan kararlar (CLAUDE.md karar tablosuna eklenecek)

| # | Karar |
|---|---|
| D2 (güncel) | 12 ay çekilir, **hiçbir hareket silinmez**. Son 2 aydaki banka kartı hareketleri 2b ile zenginleştirilir. Eski aylar MCC yayılımı ve skor tabanlı kararla kategorize edilir. |
| D10 | **Kullanıcıya kategori sorusu sorulmaz.** İP4-3d-11 (düzenli kişi transferi sorusu) plandan çıkarılır. Kişiden düzenli gelen ya da giden para "düzenli gelen transfer" / "düzenli giden transfer" olarak işaretlenir. Kullanıcı kendi isteğiyle bir kategoriyi değiştirirse K6 kuralı yine çalışır. |
| D11 | İşyeri sözlüğü (`merchant_mcc_dictionary`) **global** tutulur: yalnızca işyeri adı ve MCC içerir, kişisel veri içermez. Bir kullanıcının son 2 ayından öğrenilen eşleşme başka kullanıcıların eski aylarına da uygulanır. |
| D12 | Barajı geçemeyen satır **"Kategorisiz"** kalır (`category_id = null`). Silinmez; tutar toplamlarında, düzenli kalem tespitinde, tahminde ve KMH hesabında kullanılır. Her senkronda yeniden denenir. |
| D13 | Baraj, son 2 ayın verisiyle **kendi kendini doğrulama** yöntemiyle kalibre edilir. Hedef doğruluk **≥ %95**. |

## 3. MCC'den bağımsız olarak 12 ay boyunca tam gelen veriler

Bunlar zaten tam geliyor; bu adım onları etkilemez.

- **Düzenli kalemler ve abonelikler:** gruplama işyeri anahtarı, tutar ve periyotla yapılır, kategoriye ihtiyaç duymaz.
- **Maaş, kira, aidat, fatura, KK ödemesi, ATM, havale/EFT/FAST:** `islTur`, `islAmc` ve `krsUnvan` ile gelir.
- **Kredi kartı harcamaları:** 12 ekstre boyunca MCC'li.
- **Bakiye geçmişi ve KMH:** tam.

## 4. Çözüm

### 4.1 İşyeri sözlüğünün öğrenilmesi
- **Kaynak:** 2b ile eşleşmiş banka kartı çiftleri. Hesap hareketindeki banka metni ile 09'daki temiz ad ve MCC yan yana gelir.
- **Anahtar (`merchant_key`):** `BankDescriptionParser`'ın çıkardığı işyeri adı, normalize edilmiş haliyle (büyük harf, Türkçe karakter katlama, ilçe/il adları, rakam blokları ve `TR` son eki atılır). Örnek: `İŞYERİ: XXX KAFE KADIKOY` → `XXX KAFE`.
- **Tablo `merchant_mcc_dictionary`:** id, merchant_key (UK), clean_name, mcc, seen_count, distinct_users, first_seen_at, last_seen_at, conflict (bit).
  - Aynı anahtar farklı MCC'lerle görülürse `conflict = true` olur ve anahtar yayılımda kullanılmaz.
  - `distinct_users` yalnızca bir sayıdır; kullanıcı kimliği saklanmaz.
- Banka metninde işyeri ya da terminal numarası varsa en güçlü anahtar odur. Gerçek metinlerde bulunup bulunmadığı **doğrulanmalı**. Bulunmuyorsa kullanılmaz.

### 4.2 Kanıt kaynakları (2 aydan eski banka kartı satırları)

| Kaynak | Ne önerir | Başlangıç skoru |
|---|---|---|
| Kullanıcı kuralı (K6) | Kategori | 1,00 (doğrudan karar) |
| MCC yayılımı, tam anahtar | MCC → kategori (yalnızca kesin kodlar) | 0,90 |
| MCC yayılımı, bulanık (Jaro-Winkler ≥ 0,92 ve aynı ilk token) | MCC → kategori | ~~0,75~~ **0,55** (20.12.2026: barajın altında, tek başına karar vermez; `Enrichment:Scores:FuzzyPropagation`) |
| İşyeri listesi (OSM, dondurulmuş) | İşyerinin varsayılan kategorisi | 0,85 |
| `islTur` / `islAmc` / `krsUnvan` | Kategori ya da hareket tipi | 0,95 |
| Model (BERTurk) | Kategori olasılıkları | Model olasılığı |

Başlangıç skorları config'te tutulur ve 4.4'teki kalibrasyonla güncellenebilir.

### 4.3 Skor tabanlı karar (`EvidenceResolver`)
1. Her kaynak `(kategori, skor, kaynak)` önerir.
2. **Birleştirme:** her kategori için birleşik skor `1 − Π(1 − skorᵢ)` ile hesaplanır. Böylece aynı kategoriyi söyleyen kaynaklar skoru yükseltir.
3. **Çelişki cezası:** en yüksek ve ikinci kategori arasındaki fark 0,15'ten küçükse birleşik skor 0,8 ile çarpılır.
4. **Baraj:**
   - En yüksek birleşik skor ≥ baraj ise kategori yazılır. `category_source = 'fusion'`, `category_confidence` = birleşik skor. `category_reason` katkı veren kaynakları gösterir, örneğin "MCC yayılımı (tam) 5814 + model 0,81".
   - Altındaysa `category_id = null`, `category_reason` "baraj altı: en iyi aday yeme-icme 0,62" olur.
5. `category_source = 'user'` olan satırlara hiçbir aşamada dokunulmaz.

Birleştirme formülü, çelişki cezası ve sabitler bir başlangıç önerisidir; Claude Code bunları uygulamadan önce Burakhan'a teyit ettirir.

### 4.4 Baraj kalibrasyonu (kendi kendini doğrulama)
- **Fikir:** Son 2 ayın 2b ile eşleşmiş satırlarında doğru cevap elimizde, çünkü MCC'li kategori var. Bu satırları eski ay gibi davranmaya zorlarız ve eski ay akışının ne kadar doğru çalıştığını ölçeriz.
- **Yöntem:**
  1. Son 2 ayın eşleşmiş satırlarından MCC'yi ve 09 bilgisini gizle.
  2. Sözlüğü, test edilen satırın kendi eşleşmesi olmadan kur (leave-one-out ya da zamana göre bölme). Böylece satır kendi cevabını görmez.
  3. Eski ay akışını çalıştır.
  4. Sonucu MCC'li gerçek kategoriyle karşılaştır.
- **Ölçüm:** baraj 0,50–0,95 aralığında 0,05 adımla taranır. Her değer için doğruluk (barajı geçenlerde) ve kapsam (barajı geçen satırların oranı) hesaplanır.
- **Seçim:** doğruluğu ≥ %95 sağlayan **en düşük** baraj. Değer config'e yazılır (`Enrichment:FusionThreshold`).
- **Veri:** önce Mock (MCC'li sentetik), sonra yeni test seti. Ayrı ayrı raporlanır.

### 4.5 Yeniden uygulama
- Her senkrondan sonra: sözlük güncellenir; "Kategorisiz" ve `fusion` kaynaklı eski satırlar yeniden değerlendirilir.
- Bir satırın kategorisi yalnızca birleşik skoru yükselirse değişir; skor düşerse eski kategori korunur.

## 5. Değişen parçalar

| Katman | Değişiklik |
|---|---|
| Domain | `MerchantKeyNormalizer`, `EvidenceResolver` (birleştirme, çelişki cezası, baraj), saf fonksiyonlar |
| Application | `MerchantDictionaryLearner` (2b çiftlerinden öğrenme), `MccPropagator` (eski satırlara uygulama), `FusionCalibrationQuery` |
| Infrastructure | `merchant_mcc_dictionary` tablosu ve EF yapılandırması |
| Worker | Senkron sonrası iş zincirine şu sıra eklenir: eşleştirme → sözlük öğrenme → yayılım → çözücü |
| Api | İşlem yanıtlarında `categoryReason`, `categorySource = fusion`, `lowConfidence`; kategorisiz satırlar için `category = null` |
| tools/RuleEval | `--calibrate-threshold` modu: doğruluk ve kapsam tablosu, CSV ve PNG |
| docs | CLAUDE.md karar tablosu (D2, D10–D13), `docs/ip4-ip5-plan.md` (İP4-3d-9b eklendi, İP4-3d-11 çıkarıldı), `docs/degerlendirme/ip4-sonuclar.md` |

**Migration:** `merchant_mcc_dictionary` tablosu; `transactions.category_source` değer kümesine `fusion` eklenir.

## 6. Testler ve kabul ölçütü

**Birim testleri:**
- Normalizer: `KADIKOY` / `BESIKTAS` ilçe farkı aynı anahtarı verir; rakam ve `TR` atılır (15+ tablo testi).
- Sözlük: aynı anahtar iki farklı MCC ile görülünce `conflict` olur ve kullanılmaz.
- Yayılım: tam eşleşme, bulanık eşleşme (eşik üstü/altı), ilk token farklı olduğunda eşleşme yapılmaması.
- Çözücü: tek kaynak, iki kaynağın uyuşması, iki kaynağın çelişmesi, baraj üstü ve altı, kullanıcı satırının korunması.

**Integration testleri:**
- Yeni bir eşleşme öğrenilince eski "Kategorisiz" satırın kategorize olması.
- İki kullanıcı arasında sözlük paylaşımı; sözlükte kullanıcı kimliği ya da kişi adı bulunmaması.
- Toplam harcamanın yayılımdan önce ve sonra değişmemesi (yalnızca kategoriler değişir).

**Kalibrasyon testi:** Mock verisinde `--calibrate-threshold` çalışır ve doğruluk/kapsam tablosu üretir.

**Kabul:**
- Tüm testler yeşil.
- Mock'ta seçilen barajda eski aylar doğruluğu ≥ %95; kapsam raporlanmış.
- CLAUDE.md ve plan güncellenmiş.

## 7. Süre ve commit'ler
- **Süre:** yaklaşık 1 gün (İP4-3d-11'in çıkarılmasıyla açılan ½ gün dahil).
- **Commit'ler:**
  - `api: işyeri sözlüğü ve eski banka kartı hareketlerine MCC yayılımı`
  - `api: skor tabanlı kategori birleştirme ve baraj`
  - `api: baraj kalibrasyonu için RuleEval modu`
  - `docs: eski aylar kategorizasyon kararları ve kalibrasyon sonucu`

## 7b. Uygulama notları (20.12.2026)
- Anahtar ayrı bir normalizer değil, `DescriptionNormalizer` (`MerchantKey.Of`): .NET ve ai-service aynı kuralı
  kullanıyor, ikinci bir kural seti eklenmedi. `MerchantKeyNormalizer`/`MccPropagator`/`FusionCalibrationQuery` ayrı
  sınıf olmadı: öğrenme `MerchantDictionaryLearner` (`MatchingPipeline`'da 2b'den hemen sonra), yayılım `CategoryRules`
  içinde bir kanıt (`SpreadMcc`: tam → `Mcc` grubu 0,90, bulanık → ad grubu 0,55 (barajın altında); ödeme kuruluşu adı varsa 0,50),
  sözlük `RuleCategorizer`'da yüklenir (yalnız aranan anahtarlar ve aynı ilk sözcüklüler, çakışanlar hariç).
- 4.5: `RuleCategorizer` kategorisizlerle birlikte `fusion` kaynaklı MCC'siz banka kartı satırlarını da yeniden
  değerlendirir. Kategori yalnız güven yükselirse değişir. Bir satır sözlüğe bir kez katılır (`transactions.dictionary_learned`).
- Kalibrasyon grafiği PNG değil SVG: RuleEval bağımlılıksız yazıyor, GitHub'da görüntüleniyor.
- Kalibrasyon sonucu: [degerlendirme/ip4-3d-9b-kalibrasyon.md](degerlendirme/ip4-3d-9b-kalibrasyon.md).

## 8. Doğrulanması gerekenler
- Banka metninde işyeri ya da terminal numarası bulunuyor mu, bankadan bankaya değişiyor mu?
- Aynı işyerinin hesap hareketinde ve 09'da farklı yazılması ne sıklıkla oluyor (kısaltma, şube eki)?
- Bir işyerinin MCC'si zaman içinde değişebilir mi (nadir, ama sözlükteki `conflict` bayrağı bunu yakalar)?

## 9. Riskler

| Risk | Azaltma |
|---|---|
| Bulanık eşleşmenin farklı işyerlerini birleştirmesi (ör. iki farklı "ÖZ KAFE") | Yüksek eşik, aynı ilk token şartı, çakışmada kullanmama; kalibrasyonda bulanık eşleşme ayrı raporlanır. |
| Sözlüğün az veriyle (tek kullanıcı) zayıf kalması | Satırlar barajı geçemezse "Kategorisiz" kalır, yanlış kategoriye düşmez. Sözlük kullanıcı sayısıyla güçlenir. |
| Kalibrasyonda sızıntı (satırın kendi cevabını görmesi) | Leave-one-out ya da zamana göre bölme zorunlu. |
| Kategorisiz satırların çok olması | Kapsam raporlanır. Barajın altındaki satırlar toplamlarda ve düzenli kalemde yine kullanılır. |
