# mock-hhs

TCMB ÖHVPS v2.0.0 **Hesap Bilgisi Hizmeti** uçlarını taklit eden sahte banka (HHS) sunucusu. Bankalar ve kullanıcılar kurgusaldır.

## Çalıştırma

```bash
cd mock-hhs
python -m venv .venv
# Windows: .venv\Scripts\activate   |   Mac/Linux: source .venv/bin/activate
pip install -r requirements.lock   # kilitli sürümler; doğrudan bağımlılıklar requirements.txt'te
uvicorn app.main:app --reload --port 8090
```

- Swagger: http://localhost:8090/docs
- Test kullanıcıları ve kodlar: http://localhost:8090/_mock/info

Docker ile:

```bash
docker build -t fincopilot-mock-hhs .
docker run -p 8090:8090 -v mockhhs:/data fincopilot-mock-hhs
```

Testler:

```bash
pytest
```

## Uçtan uca demo

Sunucu çalışırken ikinci bir terminalde:

```bash
python scripts/demo_akis.py                                # Mehmet · Anadolu Bank
python scripts/demo_akis.py --tckn 10000000146             # Ayşe · Anadolu Bank
python scripts/demo_akis.py --tckn 10000000382 --banka 9002  # Zeynep · Ege Bank
```

Betik rızayı oluşturur, sahte banka sayfasını tarayıcıda açar, onayı bekler
(`/_mock/callback` sayfası uygulamanın yerini tutar), token alır, hesap/bakiye/işlem/kart verisini yazdırır
ve kuralları (1 ay sınırı, günde 4 sistem sorgusu, rıza iptali) dener.

### Etiketli eğitim verisi (ai-service)

```bash
python scripts/export_labels.py      # → ../ai-service/data/labels_synthetic.csv (+ labels_bankformat.csv)
```

Üreteç her hareketin gerçek kategorisini (backend K1 slug'ı) ve açıklamanın üretildiği şablonu iç alanlarda
(`_label`, `_group`) tutar; bunlar API yanıtlarına çıkmaz (`tests/test_labels.py`). Persona'daki düzenli
kalemlerin etiketi `personas.py`'deki `label` alanıdır. Şablon/persona değişince betiği tekrar çalıştır.

Dışa aktarım eski tohumu kullanır (tckn + bitiş günü, sabit `--ends`, geçmiş denetimi yok): API'nin sabit geçmişinden
(aşağıda, D17) bağımsızdır, eğitim dosyaları aynı kalır.

### Ayrık GKD ve olay bildirimi demosu

```bash
python scripts/demo_ayrik_olay.py                     # Zeynep · Ege Bank
```

Betik olay aboneliği açar, ayrık rıza oluşturur ve sahte banka mobil uygulamasını
(`/banka-uygulamasi`) açar. Kullanıcı orada onaylayınca `AYRIK_GKD_BASARILI` olayı gelir.
Ardından hesaba havale gelmiş gibi yapar (`BAKIYE` olayı) ve rızayı banka tarafında iptal eder.

Olaylar varsayılan olarak mock içindeki test dinleyicisine gider (`POST /_mock/yos/olay-dinleme`,
görüntüleme: `GET /_mock/yos/olaylar`). FinCopilot backend'i hazır olunca `MOCK_HHS_YOS_EVENT_URL` ile
onun `/olay-dinleme` adresine yönlendirilir.

Demo yardımcıları:

| Uç | İşlev |
|---|---|
| `POST /_mock/simulasyon/islem` | Şu an gerçekleşmiş gibi hesap hareketi ekler (örn. maaş yattı) |
| `POST /_mock/simulasyon/riza-iptal/{rizaNo}` | Kullanıcı rızayı banka kanalından iptal etmiş gibi (kod 02) |
| `POST /_mock/simulasyon/olay-tick` | Olay döngüsünü beklemeden bir tur çalıştırır |

## Durum

| Parça | Durum |
|---|---|
| `POST/GET/DELETE /hesap-bilgisi-rizasi` | ✅ |
| Sahte banka GKD sayfası (yönlendirmeli) | ✅ |
| `POST /erisim-belirteci` (yet_kod + yenileme_belirteci) | ✅ |
| Rıza durum makinesi, süre aşımları, iptal kodları 01/03/04/05/08/09/13 | ✅ |
| Hesap, bakiye, işlem, kart, kart detay, kart hareketleri uçları | ✅ |
| İzin kontrolü (01–09), seçili hesap/kart filtresi, PSU-Initiated pencere kuralları, günde 4 sistem sorgusu | ✅ |
| Sentetik veri üretici (3 persona × 12 ay, BDDK/TCMB parametreleriyle) | ✅ |
| Ayrık GKD (sahte banka mobil uygulaması: `/banka-uygulamasi`) | ✅ |
| Olay abonelik servisleri (`/olay-abonelik`, iletilemeyen olaylar) | ✅ |
| Olay iletimi: AYRIK_GKD_BASARILI/BASARISIZ, KAYNAK_GUNCELLENDI (BAKIYE, HESAP_BILGISI_RIZASI), 3 deneme | ✅ |

## Sentetik veri

Veri `app/generator/` altında günlük simülasyonla üretilir.

**Sabit geçmiş (D17): geçmiş sabittir, her gün yalnız yeni gün eklenir** (`app/generator/history.py`).
- Veritabanı ilk oluştuğunda o gün **doğum günü** olarak `mock_state` tablosuna yazılır. Simülasyon doğum gününden 365 gün
  önce başlar, bugüne kadar sürer. Tohum = tckn + doğum günü + deneme no, bugünü içermez; dün görülen hareket bugün de
  aynıdır (islNo, tutar, açıklama, bakiye). Kur yolu 365 günlük paydayla sabit, doğum gününden sonra aynı eğimle sürer.
- Doğum gününde her kişi için **deneme no** seçilir: doğum gününe kadarki geçmişte hiçbir düzenli gider (kira, Bağ-Kur,
  fatura, kendi hesapları arası…) bakiye yetmediği için atlanmamış olmalı (hesabın ilk gelirinden önceki gün hariç),
  Zeynep'in Marmara esnek hesabında en az 3 KMH faiz tahakkuku olmalı (`min_kmh_accruals`). Geçmeyen tohumda deneme no
  artar, en çok 50 (`MOCK_HHS_HISTORY_MAX_ATTEMPTS`); aşılırsa açılış hata verir. Doğum günü ve deneme no'ları tek
  işlemde yazılır, açılışta yeniden seçilmez: denetim kuralı sonradan değişse de var olan geçmiş değişmez.
- Doğum günü kaydı olmayan eski bir `mock_hhs.db` açılınca bugün doğum günü olur (rızalar, tokenlar korunur) ve bir uyarı
  loglanır: backend'deki eski senkron verisi her gün değişen eski geçmişten, `.\scripts\dev-baslat.ps1 -Sifirla` önerilir.
- **Olaylar ay numarasıyla tanımlı** (zam, taksitli alışveriş, burs ayları, yıllık ücret: başlangıçtan kaçıncı ay).
  Zaman geçtikçe bunlar geçmişte kalır, son aylarda olay olmaz; bir yıldan sonra ay listesine bağlı kalemler
  (`months_active`, ör. Zeynep'in geçici vergisi) de durur.
  **Demodan birkaç gün önce `-Sifirla`** ile yeni doğum günü al: senaryolar yeniden son 12 aya yayılır.
- Doğal olarak değişenler (şimdiye göre hesaplanır): kesim günü bugünse ekstre gün bitince kesilir (ertesi gün ekstre
  satırları), banka kartı 09 satırı hesap satırından 1 ya da 3 gün önce tarihlidir (hesap satırı gelince geçmiş tarihli
  09 satırı eklenir), 99 provizyon kesinleşir/iptal olur, 08 kart detayı ve 09 `donemDegeri` etiketi kayar
  (`tests/test_history.py`).
- Yalnız test (E2E): `MOCK_HHS_TEST_CLOCK=1` ile `PUT/DELETE /_mock/test/saat/{tckn}` kişinin veri saatini sabitler,
  `GET /_mock/test/islemler/{tckn}?bas=&bts=` Mock'un kendi hareket listesini verir. Veri saati yalnız veri uçlarını
  etkiler; rıza, token, GKD ve kota gerçek saatle çalışır. Ayar kapalıyken uçlar 404, `/docs`'ta hiç görünmez.
Faiz, asgari ödeme, limit tavanı ve vergiler BDDK/TCMB parametrelerinden gelir
(bkz. [docs/mock-veri-parametreleri.md](../docs/mock-veri-parametreleri.md)).

| Persona | Profil | Gösterdiği senaryolar |
|---|---|---|
| Ayşe Yılmaz (10000000146) | 22, öğrenci, Manisa. Kafe maaşı + aile harçlığı + burs, yurt | Taksitli yenilenmiş telefon (6 taksit), 3 gün gecikmeli ödeme, sadece asgari ödeme → faiz, abonelik zammı, ay sonu sıkışıklığı |
| Mehmet Kaya (10000000214) | 34, yazılımcı, İstanbul. Maaş (ayın 15'i, `islAmc=05`), kira (`01`), aidat (`11`) | İki kart arasında 15 gün kesim farkı, KMH kullanırken diğer bankada atıl para, 12 taksitli TV, EFT ücreti, hesap işletim ücreti, %40 asgari ödeme (limit > 100.000) |
| Zeynep Demir (10000000382) | 29, serbest tasarımcı, İzmir. Düzensiz müşteri ödemeleri, Bağ-Kur, geçici vergi | Kodsuz kira (örüntüyle bulunmalı), USD abonelikler + Adobe zammı, Amsterdam'da EUR harcama, mükerrer çekim, aylarca atıl kalan yüksek bakiye, KMH |
| Deniz Arslan (10000000528) — *senaryo* | İade senaryosu (İP4-3d-10); eğitim dışa aktarımına girmez. Hesap Anadolu, kredi kartı Ege | Aynı ay tam iade, iki parça kısmi iade, sonraki aya düşen iade, 6 taksitlinin 2. ayında tam iade (kalan taksitler iptal), alışverişi olmayan iade, kart başka bankadan FAST ile ödenir |
| Ece Kurt (10000000696) — *senaryo* | Yoğun banka kartı senaryosu (İP4-3d-9b baraj kalibrasyonu); eğitim dışa aktarımına girmez. Yalnız Marmara hesabı + banka kartı (banka metni, 09 son 2 ay) | Ayda ~80 banka kartı alışverişi, %45'i listede olmayan yerel işyeri (`LOCAL_TEMPLATES`: seyrek ad varyantları, yanıltıcı benzer ad, geniş MCC); satırlar `labels_debit_dense.csv`'ye |

Tüm profil, hesap, kart, limit ve hesap kesim günleri: `GET /_mock/info`

## Test verisi

| hhsKod | Banka |
|---|---|
| 9001 | Anadolu Bank |
| 9002 | Ege Bank |
| 9003 | Marmara Bank |

| TCKN | Ad | Şifre |
|---|---|---|
| 10000000146 | Ayşe Yılmaz | Test1234 |
| 10000000214 | Mehmet Kaya | Test1234 |
| 10000000382 | Zeynep Demir | Test1234 |

YÖS kodu (FinCopilot): `8001` · SMS kodu: `123456`

## Akış

1. YÖS → `POST /hesap-bilgisi-rizasi` (başlıklar: `X-Request-ID`, `X-ASPSP-Code`, `X-TPP-Code`). Yanıt: `rizaNo`, `rizaDrm=B`, `gkd.hhsYonAdr`.
2. Kullanıcı `hhsYonAdr?drmKod=<YÖS'ün ürettiği değer>` adresine yönlendirilir.
3. Sahte banka: TCKN + şifre → SMS kodu → hesap/kart seçimi → Onayla.
4. Banka `yonAdr?rizaNo=...&yetKod=...&drmKod=...` adresine döner (`rizaDrm=Y`).
   Hata/vazgeçme durumunda: `yonAdr?rizaNo=...&rizaDrm=I&rizaIptDtyKod=..&drmKod=...`
5. YÖS → `POST /erisim-belirteci` `{rizaNo, rizaTip:"H", yetTip:"yet_kod", yetKod}` → `rizaDrm=K`.

## Spesifikasyondan doğrulanması gerekenler

- **Kart detayı (08)** Tablo 23'e göre (17.12.2026, kredi kartı): `toplamLimit`, `kullanilabilirLimit`, `donemIciHareketToplami`, `ekstreBorcu`, `kalan*`, `sonraki*` tarihler, nakit limitleri, `kalanToplamTaksitTutari`, `donemTaksitTutarBilgisi[]`; borçlar eksi, 09 ile tutarlı (testli). Sentetik varsayım: nakit çekim limiti = kart limiti × `MOCK_HHS_CASH_ADVANCE_LIMIT_RATIO` (0,4); `puanBilgisi` üretilmiyor. Tarihler saatli ISO biçiminde (`2026-12-05T00:00:00+03:00`); ISODate'in düz tarih mi olduğu doğrulanmalı.
- **Banka kartı 08/09** (17.12.2026): 09 yalnız `donemDegeri` 0 (bu ay) ve -1 (önceki ay). Her `UYE_ISYERI_ISLEMLERI` hesap satırına bir kart hareketi: aynı tutar, B, tarih 0 ya da 1 gün önce, açıklama işyeri adı, MCC'li. `MOCK_HHS_DEBIT_UNMATCHED_RATE` (0,04) oranında eşleşmez: yarısı yalnız hesapta, yarısı 3 gün kayık. Ayrı, satıra özgü rastgele üreteç kullanılır; mevcut sentetik veri ve etiketler değişmez. Kartın bağlı hesabı API'de yok (spesifikasyonda alan yok). 08 yalnız banka kartına ait alanlar. Mehmet banka kartını az kullanıyor (yılda ~37 alışveriş).
- **Provizyon (99, D1)**: `MOCK_HHS_PROVISION_SAME_ISLEMNO` (1) kesinleşmede numarayı korur, 0 ise 99'da `P` önekli ayrı numara verir. Dövizli provizyonun TL tutarı 99'da `MOCK_HHS_PROVISION_FX_DRIFT` (0,015) kadar farklı (kur değişimi). İptal edilen ön provizyon örnekleri (otel, akaryakıt, araç kiralama): kart başına günlük `MOCK_HHS_PROVISION_VOID_RATE` (0,25) olasılıkla yalnız 99'da görünür, hiçbir döneme ve bakiyeye girmez (ayrı rng, sentetik veri değişmez). Kesin tutarı farklı gelen ön provizyon (akaryakıt 5542, otel 7011, araç kiralama 7512): kart başına günlük `MOCK_HHS_PROVISION_PREAUTH_RATE` (0,15) olasılıkla; 99'da provizyon tutarı, kesinleşince (akaryakıt 1–2, otel/araç 3–6 gün sonra) dönem içinde provizyonun %50–95'i kadar kesin tutar. Yalnız açık dönemde üretilir, kapanmış ekstreye girmez; kullanılabilir limitten düşülür (ayrı rng, sentetik veri değişmez).
- `srlmYon` spesifikasyona uyduruldu: A azalan, Y artan, varsayılan azalan; `srlmKrtr` yalnız `islGrckZaman`.
- İşlem detayı (`islDty`) ve kart listesi alan adları. Hepsi `app/generator/store.py` içindeki dönüştürücülerde tek yerde.
- **Kart hareketleri (09)** ÖHVPS v2.0.0 Tablo 24/25'e göre (16–17.12.2026): `donemDegeri` zorunlu (kredi kartı -12…18, 99), tarih aralığı yok, zarf + `hareketBilgileri`, tutar `{tutar, paraBirimi}`, alışverişte açıklama yalnız işyeri adı ve `saticiKategoriKodu` (MCC, `merchants.py`'de temsili atama), taksitli alışverişte her dönem ayrı satır, `srlmYon` A azalan / Y artan (varsayılan A), sayfa 100. Doğrulanmamış varsayımlar (ayarlanabilir):
  - 1…18 dönemleri = ileriki dönemlere yansıyacak taksitler (`islemNo` öngörü numarası).
  - 99 = son `MOCK_HHS_PROVISION_DAYS` (2) gündeki kesinleşmemiş alışverişler; kesinleşince aynı `islemNo` mu gelir: `MOCK_HHS_PROVISION_SAME_ISLEMNO` (1 = aynı, 0 = provizyonda `P` önekli).
  - Maskeleme biçimi `MOCK_HHS_MASK_STYLE`: `ilk3` (FAIZI → ***ZI) ya da `tam`; maskelenen kelimeler FAIZ, KOMISYON. Hesap hareketlerinde (`islAcklm`) henüz maskeleme yok.
  - Hata kodları: geçersiz dönem `TR.OHVPS.Field.Invalid`, ekstresi oluşmamış dönem `TR.OHVPS.Business.StatementNotCreated` (önek ve HTTP kodu doğrulanmalı), yalnız TRY ekstresi.
  - Kart uçlarında da günde 4 sistem sorgusu sayılıyor (spesifikasyonda kart için kural yok; karar D6).
- Sayfalama ve sıralama parametrelerinin değerleri (`srlmYon`), toplam kayıt bilgisinin nasıl döndüğü (mock: `X-Total-Count` başlığı).
- `kanal` kod değerleri.
- Uçların gerçek base path'i (ÖHVPS sürümlü bir ön ek kullanıyor olabilir). Mock şimdilik kökten sunuyor; YÖS tarafında base URL ayardan geliyor.
- Hata yanıtı gövdesinin alan adları (`errors.py`).
- GKD geri dönüşündeki parametre adları ve `drmKod`'un taşınma şekli.
- JWS imzası (`X-JWS-Signature`) mock'ta doğrulanmıyor.
- Olay gövdesinin alan adları (`app/events.py → payload`) ve ayrık GKD'de YÖS'ün `yetKod`'u nasıl aldığı (mock: rıza sorgusunda `gkd.yetKod`).
