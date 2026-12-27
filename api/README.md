# api

.NET 10 ana backend (Clean Architecture, CQRS/MediatR 12, EF Core 10, SQL Server 2022, Hangfire).

## Yapı
```
src/
  FinCopilot.Domain          Entity'ler, ÖHVPS kodları (paket bağımlılığı yok)
  FinCopilot.Application     MediatR komut/sorguları, FluentValidation, IAppDbContext, ISecretProtector
  FinCopilot.Infrastructure  EF Core (AppDbContext, Configurations, Migrations), Data Protection
  FinCopilot.Api             HTTP uçları, /health, OpenAPI (/openapi/v1.json, Development ve Testing; repoda api/openapi.json)
  FinCopilot.Worker          Hangfire sunucusu (zamanlı senkron vb.)
tests/
  FinCopilot.UnitTests        Docker gerektirmez
  FinCopilot.IntegrationTests Testcontainers ile gerçek SQL Server 2022, HHS sahte (FakeHhsClient)
  FinCopilot.E2ETests         Gerçek Mock HHS (mock-hhs/Dockerfile'dan container) + SQL Server + Api (Kestrel) + Hangfire
tools/
  brands/build_brands.py      OpenStreetMap dosyasından zincir işyeri listesi (osm_brands.csv; liste 14.12.2026'da donduruldu)
  FinCopilot.RuleEval         CSV'deki işlemlere gerçek kategori kurallarını uygular (seed'ler bellekte, DB yok);
                              ai-service/eval/evaluate.py çağırır. CI'da derlenir, çalıştırılmaz
```
Paket sürümleri tek yerde: `Directory.Packages.props`. Uyarılar hata sayılır (açıklı paketler dahil).

## Çalıştırma (PowerShell, repo kökünden)
```
docker compose up -d sqlserver
dotnet ef database update --project api/src/FinCopilot.Infrastructure --startup-project api/src/FinCopilot.Api
dotnet run --project api/src/FinCopilot.Api        # http://localhost:8080/health
dotnet run --project api/src/FinCopilot.Worker
```
Geliştirme SQL Server'ı host'ta **14333** portunda (`localhost,14333`); 1433 makinedeki başka projelere bırakıldı.

## Kimlik uçları
| Uç | Açıklama |
|---|---|
| `POST /auth/otp` `{phone}` | SMS kodu gönderir → `{challengeId, expiresAt}`. Development'ta kod hep `123456`, log'a `[SAHTE SMS]` olarak düşer |
| `POST /auth/otp/verify` `{phone, challengeId, code}` | Kodu PIN adımından önce doğrular → `{verificationToken, expiresAt, registered}`. Bilet 10 dk, tek kullanımlık, telefona bağlı; DB'de sadece özeti. İşlem başarısız olursa (yanlış PIN vb.) bilet harcanmaz |
| `POST /auth/register` | `{phone, verificationToken, fullName?, pin, deviceId, platform}` → token'lar (eski istemciler: `challengeId + code`) |
| `POST /auth/login` | `{phone, pin, deviceId, platform, verificationToken?}`; yeni cihazda biletsiz istek `403 device_verification_required` (eski: `challengeId? + code?`) |
| `POST /auth/unlock` `{refreshToken, pin, deviceId}` | Uygulama kilidi: cihazdaki oturum + PIN → oturum döndürülür (yeni oturum açılmaz). Yanlış PIN `401 invalid_pin` (kalan hak mesajda); token başka cihazdan gelirse oturum kapanır |
| `POST /auth/pin/reset` `{phone, verificationToken, newPin, deviceId, platform}` | PIN'imi unuttum: kilit kalkar, **bütün** oturumlar kapanır (`pin_reset`), bu cihazda yenisi açılır |
| `POST /auth/refresh` `{refreshToken}` | Token'ları döndürür; eski refresh tekrar kullanılırsa oturum kapanır |
| `POST /auth/logout` | JWT ile; oturumu kapatır |
| `GET /me` | JWT ile; profil |

Hatalı PIN sayacı `login` ve `unlock` için ortaktır (5 hata → 15 dk `423 account_locked`). Aynı SMS kodu / bilet / refresh token eşzamanlı iki istekte kullanılırsa ilki kazanır, ikincisi `409 concurrent_request` alır (EF eşzamanlılık belirteci).

Hatalar ProblemDetails; istemci `code` alanına göre dallanır (`otp_invalid`, `otp_cooldown`, `otp_rate_limited`, `verification_invalid`, `phone_already_registered`, `invalid_credentials`, `invalid_pin`, `account_locked`, `device_verification_required`, `invalid_refresh_token`, `user_not_found`, `concurrent_request`).

## Banka bağlama uçları (JWT)
| Uç | Açıklama |
|---|---|
| `GET /banks` | Bağlanabilir bankalar (`Hhs:Banks` yapılandırmasından) |
| `PUT /me/tckn` `{tckn, pin?, verificationToken?}` | İlk girişte sadece `tckn`; checksum kontrolü, şifreli saklama, HMAC ile tekillik. **Değiştirmek** (bankada kimlik uyuşmazlığı, iptal kodu 08): SMS bileti + PIN gerekir (yoksa `409 tckn_already_set`, yanlış PIN `403 invalid_pin`), onaylı (K) banka varken `409 tckn_change_blocked`; bekleyen B/Y rızalar bankada 03 ile iptal edilir. `GET /me` → `tcknMasked` (100******14) |
| `POST /consents` `{hhsKod, gkdYontem?, redirectUri?}` | HHS'de rıza açar → `201 {consentId, gkdUrl}`. Mobil `gkdUrl`'yi açar (tek kullanımlık `drmKod` içinde). `redirectUri` boşsa `Hhs:RedirectUri`; verilirse `Hhs:AllowedRedirectUris` listesinde olmalı (değilse `400 redirect_uri_not_allowed`): web istemcisi kendi `/#/gkd-donus` adresini verir |
| `POST /consents/{id}/callback` | `{rizaNo, drmKod, yetKod?}`: bankanın deep link ile döndürdüğü parametreler. yetKod → token → durum `K` |
| `GET /consents` | Bağlantılar (yerel veri) |
| `GET /consents/{id}` | Tek bağlantı; aktifse durum HHS'den tazelenir (bankadan iptal, süre aşımı) |
| `DELETE /consents/{id}` | HHS'de iptal (kod 03), token'lar silinir, hesap/kartlar pasifleşir |

Hata kodları: `tckn_already_set`, `tckn_in_use`, `tckn_required`, `bank_not_found`, `consent_already_active`, `consent_not_found`, `consent_not_pending`, `drm_kod_invalid`, `consent_not_active`, `bank_error` (502, `bankErrorCode` = ÖHVPS hata kodu).

Mobil olmadan denemek için: `$env:Hhs__RedirectUri="http://localhost:8090/_mock/callback"` ile Api'yi başlat; banka dönüşü Mock HHS'nin test sayfasına düşer, parametreler `GET /_mock/callback/{rizaNo}` ile okunur.

## Senkronizasyon
- Banka bağlanınca (`callback` → `K`) Api ilk yüklemeyi Hangfire'a atar; **Worker** çalışıyor olmalı. İlerleme: `GET /consents/{id}` → `lastSync {kind, status}` (`lastSync` boşsa iş henüz başlamadı).
- İlk yükleme: `PSU-Initiated=E`, rızanın işlem aralığı (≤12 ay), 30 günlük pencereler, tüm sayfalar.
- Zamanlı: Hangfire tekrarlayan işi `scheduled-sync`, her gün 00/06/12/18 (TR), rıza başına ayrı iş; `PSU-Initiated=H`, son 24 saat; rıza başına günde en fazla 4 (`sync_jobs`'tan sayılır).
- Hatalar: ağ/5xx → `failed` + Hangfire 3 deneme; 401 → token yenilenip 1 kez tekrar; 429 → `quota`; ConsentRevoked → rıza HHS'den tazelenir, `revoked`; diğer 4xx → `failed`, tekrar yok.
- Kart hareketleri (09) tarih aralığıyla değil `donemDegeri` ile, artan sırada (`srlmYon=Y`), sayfa başına 100 (`CardPeriods`):
  kredi kartı ilk yüklemede 0, 99, -1…-12 (ekstresi olmayan döneme gelince durur: `StatementNotCreated`), zamanlı senkronda
  0, 99, -1, kullanıcı yenilemesinde boşluğu kapsayacak kadar geçmiş dönem; banka kartı her zaman 0 ve -1. 1…18 çekilmez
  (D7). Kart sorguları aynı senkronun içinde, ayrıca sistem sorgusu yok (D6).
- Kategori kararı (İP4-3d-8, `CategoryRules` → `MovementTypeClassifier` → tipin zinciri → `EvidenceResolver`): 14 hareket
  tipi; kartta `islemTuru` kullanılmaz (yön, MCC, taksit, açıklama, maskeli faiz/komisyon). Kesin kaynaklar (kendi hesabı,
  kullanıcı kuralı 1,00, islAmc/islTur/kurum/tip 0,95) doğrudan kazanır; liste (0,85), kesin MCC (0,90; açıklamada
  `Enrichment:PaymentFacilitators` adı varsa 0,50) ve model (olasılık × 0,8) birleştirilir (`fusion`, D5 skorları
  `Enrichment:Scores:*`). Liste–MCC çelişkisinde liste kazanır ve `category_low_confidence`; en iyi iki aday farkı < 0,15
  ya da skor < `Enrichment:FusionThreshold` (geçici 0,60) → Kategorisiz, nedeni `category_reason`'da (D12). Kişiye/kişiden
  transfer `transfer-giden`/`transfer-gelen` (D10); islAmc kategori vermediyse önce açıklamadaki amaç sözcüğü (tam kelime,
  yönü uyan kategori, karşı taraf adı hariç; `Enrichment:PurposeKeywords`, skor `Enrichment:Scores:PurposeKeyword` 0,85,
  fusion, gerekçe "amaç sözcüğü: kira"). RuleEval: girdide `mcc` ve `label` varsa MCC'li/MCC'siz skoru ve tip başına doğruluğu yazar
  (`python scripts/export_labels.py --mcc --out labels_mcc.csv` → `dotnet run --project api/tools/FinCopilot.RuleEval -- labels_mcc.csv out.csv`).
- Banka kartı (İP4-3d-9, `DebitCardMatcher`): hesaptaki `UYE_ISYERI_ISLEMLERI` (B) ↔ banka kartı 09 (B), aynı banka,
  tutar ve para birimi, ±`Matching:DebitCardWindowDays` (1) takvim günü (TR); en yakın bağlanır, eşitlikte eşleşme yok.
  Eşleşene MCC + işyeri adı (`card09`), eşleşmeyene banka metni ayrıştırıcı (`BankDescriptionParser`, `parser`). Kayıt
  hesap hareketidir; toplamlara girenlerin tanımı `SpendingScope` (banka kartı 09 satırı yok). Henüz tetikleyen iş yok
  (İP4-4: eşleştirmeler → kategorizasyon).
- KK ödemesi, iade, taksit (İP4-3d-10; sıra `MatchingPipeline`: 2b → `InstallmentLinker` → `RefundMatcher` →
  `CardPaymentMatcher`, ardından `RuleCategorizer`):
  - KK ödemesi: hesaptaki ödeme ↔ kartın MCC'siz alacak satırı, bankalar arası, aynı tutar, ±`Matching:CardPaymentWindowDays`
    (2) gün; FAST/EFT/HAVALE yalnız karşı taraf kartın bankasıysa ya da açıklamada kart sözcüğü/son 4 hane varsa
    (`CardPaymentRules`). İki taraf `kredi-karti-odemesi`, kaynak `match`.
  - İade: aynı kart + normalize işyeri, tutar ≤ kalan, ≤ `Matching:RefundWindowDays` (90) gün önce; en yakın alışveriş,
    eşitlikte yok. Kategori orijinalinki; `SpendingScope.Expenses`'te eksi tutarla orijinalin tarihinde (`spending_at`).
    Eşleşmeyen `iade` gelir toplamına girmez (`SpendingScope.UnmatchedRefunds`).
  - Taksit: aynı kart + taksit sayısı + toplam + işyeri satırları ilk satıra bağlanır, kategori ondan; plan `installments`'ta
    (taksitliye tam iade → kalan taksitler `is_cancelled`).
- D6: zamanlı senkron -1'i (kredi kartında son kesilen ekstre, banka kartında önceki ay) yalnız yeni kesimden sonraki ilk
  senkronda bir kez çeker; hangi kesimin çekildiği `cards.last_closed_period_end`'de.
- Provizyon (D1, `ProvisionSettler`): 99 satırları `pending`. Aynı `islemNo` kesin dönemde gelirse yerinde `posted`; numara
  değişirse aynı yön + normalize işyeri + tutar + ±`Provision:MatchWindowDays` (3) gün (dövizde orijinal tutar aynıysa TL'de
  `Provision:FxTolerance` %3) tek aday → `settled` (kategori kesin satıra taşınır, kullanıcınınki korunur); birden çok aday →
  `pending`. Ön provizyon MCC'lerinde (`mcc_categories.is_preauth`: akaryakıt, otel, araç kiralama) tutar şartı yerine
  kesin tutar ≤ provizyon; pencere akaryakıtta `Provision:PreauthFuelWindowDays` (3), otel/araçta
  `Provision:PreauthLodgingWindowDays` (7). Tek aday iki yönlü: kesin satır birden çok provizyonun adayıysa eşleşme yok.
  99'da görünmeyen ve son görülmesinden `Provision:CancelAfterDays` (10) gün geçen → `cancelled` (silinmez).
  Toplamlara `posted` + `pending` girer.
- Kart detayı (08) yalnız kredi kartında; borçlar uygulamada pozitif (bankada eksi). Banka kartı 09 satırları 2b girdisi:
  saklanır ama ana sayfada ve kategorizasyonda sayılmaz (harcamanın kaydı hesap hareketi). MCC, dönem ve taksit dönemi
  İP4-3d-5 migration'ıyla saklanacak.
- **Senkron sonrası kategorizasyon (İP4-4):** her senkron bitince (yarım kalan dahil) `EnrichmentJobs.RunAsync(userId)`
  istenir: eşleştirmeler → kurallar + kanıt birleştirme → kuralların kategorisiz bıraktığı satırlara model
  (ai-service, `IAiCategorizer`). Birleştirme `enrichment_runs`'ta: kuyrukta iş varsa yenisi eklenmez, iş çalışırken
  gelen istek "tekrar" bayrağı koyar (iş bitince bir tur daha; en fazla 5 tur, sonra kuyruğa geri). Kullanıcı başına
  `sp_getapplock` (bekleme yok; alınamazsa bayrak bırakılıp çıkılır). 30 dk güncellenmeyen satır devralınır.
  Hangfire otomatik tekrarı kapalı. ai-service ulaşılamazsa iş başarıyla biter: kural sonuçları yazılır, model bekleyen
  satırlar kategorisiz kalır ve sonraki çalıştırmada denenir. Model kararlarında `category_model_version` tutulur (K6).
- Dashboard (Development): `http://localhost:8080/hangfire`

| Uç (JWT) | Açıklama |
|---|---|
| `GET /accounts` | Aktif hesaplar, maskeli IBAN ve son bakiye |
| `GET /cards` | Aktif kartlar; kredi kartında son ekstre |
| `POST /cards/recommend` | Kart önerisi `{amount, date?, installments?}`: en uzun faizsiz süre (harcamanın gireceği ekstrenin son ödemesi − harcama günü; kesim günü ayara göre bu döneme), eşitlikte büyük kalan limit; gecikmedeki, limiti yetmeyen (taksitlide toplam), sanal kart elenir; harcamadan sonra kullanım > %90 sona; kalan limit 08'den (`bank`) ya da yedek hesapla (`calculated`); kesim günü notu, bekleme ipucu |
| `GET /cards/{id}/payment-plan` | Kart ödeme planı: bakiye (KMH hariç) − son ödemeye kadar o hesaptan çıkacak düzenli giderler ve diğer kart ödemeleri − tampon (bir kez); en az hesapla tam ödeme (başka bankadan FAST adımı) → yoksa gelecek maaş senaryosu (≥ 2 gün önce) → yoksa kısmi ödeme + kalan faizi → asgari de yoksa eksik + gecikme faizi; KMH ve nakit avans önerilmez |
| `GET /kmh` | KMH kullanımı (TRY vadesiz; şu an eksi, `kulKrdTtr` > 0 ya da son 12 ayda eksi gün/tahakkuk): bankanın son tahakkukundan bugüne tahmini faiz (gün sonu eksi × aylık oran / 30 + BSMV/KKDF), aylık tahmin ↔ bankanın tahakkuk satırı yan yana, kontrol noktası uyuşmazlığında `approximate`; kurtarma önerisi (sonraki gelire ya da 30 güne kadar, başka hesaptan aktarım, FAST adımı; kazanç < `Kmh:MinGain` gizli). Yanıtta `inKmh` (şu an KMH'de) ve `pastUse` (son 12 ayda kullanılmış) ayrı; hesap başına ve toplam son 12 ayda ödenen faiz (`paid`: bankanın faiz satırları, yoksa `estimate`). Gösterilen aktarım önerisi `kmh_recommendations`'a yazılır; tekrar gösterimde borç ya da kaynak bakiye > %10 (`Kmh:RecommendationUpdateThreshold`) değiştiyse aynı kimlikle güncellenir (öneriye uyan aktarım geldiyse değişmez), pencere ilk gösterimden |
| `GET /forecast?days=30\|60\|90` | Günlük beklenen bakiye: toplam + TL vadesiz hesap başına + dağıtılmamış (hesabı bilinmeyen; hesaplar + dağıtılmamış = toplam). Düzenli kalemler (suggested dahil, overdue gider bugün bir kez), kart son ödemeleri (kesinleşmiş ekstre kalan borcu; açık dönem bilinen + kesime kadar gün × günlük tahmin; sonraki dönemler taksit + aylık medyan; kartı son ödeyen hesaptan), değişken harcama (son 90 gün günlük ortalaması, K11). Riskler: `kmh_risk` (tarih + tahmini faiz), `payment_failure` (KMH yok); toplam artıdayken önleyici aktarım (tampon bir kez, önce aynı banka, başka bankadan FAST) |
| `GET /safe-to-spend` | Maaş gününe kadar günlük limit: (gün başı nakit − maaştan önce son ödemesi gelen kartların bilinen tutarı − düzenli giderler − tampon) ÷ kalan gün; bugün harcanan ve kalan; negatifse 0 + bütçe açığı. Maaş günü: `payday_day` → active maaş → aylık active transfer_in (en büyük) → ay sonu. `/overview`'da `dailyLimit` |
| `POST /simulate/expense` | `{amount, type: one_off\|monthly\|installment, installments?, startDate?, cardId?, accountId?}`; kaydetmez. Kartla ödenen harcama o dönemin son ödemesinde nakitten düşer; taksitte kart verilmezse İP5-3 önerisi (gerekçeyle), uygun kart yoksa `card_limit_insufficient`. Önce ↔ sonra: en düşük bakiye, günlük limit, eksiye düşme; aylık özet (ilk 3 ay `estimate`, sonra `rough`, en çok 12 ay), riskli aylar (en düşük < tampon) |
| `GET /installments/schedule?months=1–24` | Taksit takvimi (İP5-6, varsayılan 12 ay): ay = dönemin son ödeme ayı; dönem toplamı 08 (`bank`), yoksa alışverişlerden türetilen (`calculated`); alışveriş kırılımı (işyeri, 3/6, kalan taksit/tutar; iptaller yok); 08 ile türetilen > 1 TL farklıysa `unexplained` + not (iptal edilmiş taksit varsa "iade edilmiş olabilir"), `unexplainedCount`, loglanır |
| `GET /obligations?days=7–90&includeEstimates=` | Gelecek yükümlülükler (varsayılan 30 gün), İP5-5 ile tek tanım: kart son ödemeleri (bilinen; `includeEstimates=true` ile tahmini ayrı alan) + düzenli giderler (suggested dahil, inactive/rejected yok, overdue bugün, değişkende tahmin tutarı). Satırda kaynak, hesap, kart, karşılama: `covered`, `covered_after_income`, `kmh` (tahmini faizle), `short` (eksik tutar), `unknown_account`; toplam bilinen/tahmini, en yüksek yük günü, genel toplamın en düşüğü |
| `GET /alerts?unread=&include=resolved` | Uyarılar (İP5-7): varsayılan açık olanlar, en yeni/yükselen önce. Tipler `card_due_insufficient`, `negative_forecast` (total / kmh_risk / payment_failure / trend), `kmh_in_use`, `subscription_price_increase`, `salary_missing`, `consent_expiring`. Kategorizasyon işinin sonunda ve her gün 08:00 TR değerlendirilir (HHS sorgusu yok); `user_settings.disabled_alert_types` |
| `PUT /alerts/{id}/read` | Okundu (204; başkasının uyarısı 404). Yükselen uyarı yeniden okunmamış olur |
| `GET /cards/cycles` | Kredi kartı döngüleri (son ekstresi olan kartlar, en yakın son ödeme önce): sonraki kesim ve son ödeme, asgari ödeme (ekstreden ya da BDDK oranıyla), kalan limit, sadece asgari ödenirse tahmini faiz + BSMV/KKDF ve Türkçe açıklama. Oranlar `financial_parameters`, kullanıcının oranı varsa o |
| `GET /categories` | K1 kategorileri, iki seviye (`sort_order`) |
| `GET /transactions` | Hesap + kredi kartı hareketleri birleşik (toplamlarla aynı satırlar: banka kartı 09, kesinleşmiş/iptal provizyon yok), en yeni önce, opak imleç (`cursor`, `limit` 50, en çok 200). Filtre: `from`, `to` (TR günü), `category` (üst kategori altlarını kapsar), `accountId`, `cardId`, `lowConfidence`, `uncategorized`, `q`. Satırda kategori + gerekçe + güven, `lowConfidence`, `mcc`, temiz işyeri adı, `isTransfer`, `spendingAmount` (harcamaya giren tutar; iade eksi), provizyon, taksit ("3/6"), iade ve orijinali |
| `PUT /transactions/{kind}/{id}/category` | `{categoryId, applyToMerchant}`: satır `user`, `category_corrections`'a yazılır; `applyToMerchant` → kişisel kural + geçmiş satırlar (tek tek verilen kategoriler korunur), bağlı taksit/iade izler, kategorizasyon işi istenir. Yanıt `{updated, ruleId}` |
| `GET /category-rules` · `DELETE /category-rules/{id}` | Kullanıcı kuralları (anahtar tipi, ad, yön, satır sayısı); silince kuralın değiştirdiği satırlar yeniden kategorize edilir (`{reset}`) |
| `GET /spending/breakdown` | `from`, `to` (varsayılan bu ay), `groupBy=category\|merchant\|bank`: tutar, yüzde, adet, bekleyen, iade, tahmini pay; kategoride üst + alt kırılım, kategorisizler ayrı grup; toplam, bekleyen toplam, önceki dönem ve değişim %. TL; TL olmayan hesaplar `otherCurrencies`'de (kur dönüşümü yok) |
| `GET /recurring` · `PUT /recurring/{id}` · `POST /recurring` · `DELETE /recurring/{id}` | Düzenli kalemler (`includeRejected`, `includeInactive`); `autoDetected` (onay beklemeden tahminde), `inForecast`. PUT: `action` confirm/reject, `expectedAmount`, `name`, `type` (kullanıcı değeri, tespit ezmez). POST: elle kalem (ad, tip, tutar, periyot, sonraki tarih). DELETE yalnız elle eklenen |
| `GET /overview` | Ana sayfa özeti: para birimi bazında net nakit (döviz TL'ye çevrilmez), KMH kullanımı, kart borcu (kullanılan limit), yaklaşan kart ödemeleri (son ödeme tarihi geçmemiş ekstreler), son 10 hesap + kredi kartı hareketi. `get_financial_overview`'ın ilk alt kümesi |

## Olaylar ve ayrık GKD
| Uç (anonim, HHS çağırır) | Açıklama |
|---|---|
| `POST /olay-dinleme` | `yosKod`/`hhsKod` doğrulanır, `event_inbox`'a `olayNo` ile tekil yazılır, **202**; işleme Worker'da |
| `POST /sistem-olay-dinleme` | Kaydedilir, 202 (işlenmez) |

- `KAYNAK_GUNCELLENDI/BAKIYE` (kaynakNo = hspRef) → sadece o hesabın bakiyesi (`GET /hesaplar/{ref}/bakiye`, `source=event`), rıza başına günde ≤4; işlemler sıradaki zamanlı senkronda.
- `KAYNAK_GUNCELLENDI/HESAP_BILGISI_RIZASI`, `AYRIK_GKD_BASARISIZ` → rıza durumu HHS'den tazelenir.
- `AYRIK_GKD_BASARILI` → rıza sorgusundan yetKod → token → `K` → ilk yükleme.
- Ayrık GKD: `POST /consents {hhsKod, gkdYontem: "A"}` → `gkdUrl` yok; kullanıcı bankanın uygulamasında onaylar. Olay kaçarsa `GET /consents/{id}` aynı tamamlamayı yapar. Banka `SupportsDecoupled` değilse `400 decoupled_not_supported`.
- Olay abonelikleri: Worker açılışında ve her gün 02:00 (banka başına GET → POST/PUT).
- Rıza bakımı her gün 03:00: süresi geçen → `S`; 1 saattir B/Y'de kalan → HHS'den tazelenir; 7 gün içinde bitecek → `alerts` (`consent_expiring`, tekil).

Mock HHS'nin olayları Api'ye göndermesi için: `$env:MOCK_HHS_YOS_EVENT_URL="http://localhost:8080/olay-dinleme"` ile başlat.

## Yapılandırma
Development'ta CORS sadece `localhost` kökenlerine açık (Flutter web). Web dönüş adresi izin listesinde: `http://localhost:5555/#/gkd-donus` → mobil web `--web-port 5555` ile çalışmalı.

ai-service (Worker): `AiService__BaseUrl` (ör. `http://localhost:8070/`) ve `AiService__Key` (ai-service'teki
`AI_SERVICE_KEY` ile aynı; yalnız ortam değişkeniyle). Boşsa model adımı atlanır. Parti `AiService:BatchSize` (100),
deneme zaman aşımı `AiService:AttemptTimeout` (60 sn), 2 tekrar (`POST /categorize` idempotent). `scripts/dev-baslat.ps1`
ai-service'i Docker'da açar (BERTurk eğitilmişse o, yoksa TF-IDF) ve anahtarı her çalıştırmada yeniden üretir.

Worker da `Hhs` bölümüne (YÖS kodu + banka adresleri) ihtiyaç duyar; Api ile aynı olmalı (`src/FinCopilot.Worker/appsettings.Development.json`).

Üretimde zorunlu ortam değişkenleri: `Jwt__SigningKey`, `Security__TcknHashKey` (ikisi de ≥32 bayt). `Auth:OtpFixedCode` Development/Testing dışında verilirse Api açılmaz. Banka listesi ve YÖS kodu: `Hhs` bölümü (bkz. `appsettings.Development.json`).

## Test
```
dotnet test api/FinCopilot.sln
```
Docker Desktop açık olmalı (entegrasyon ve uçtan uca testler). İlk çalıştırmada Mock HHS imajı build edilir (~1 dk).

Uçtan uca senaryolar (`FinCopilot.E2ETests`): mobilin yaptığını yapar, banka sayfalarını HTML formlarıyla doldurur, deep link'i `Location` başlığından okur.
- Yönlendirmeli GKD → 12 aylık ilk yükleme (KMH, taksit, banka kartı kuralı) → zamanlı senkron → uygulamadan iptal (bankada 03)
- Ayrık GKD → olayla bağlanma (polling yok) → maaş yattı → BAKIYE olayı → bankadan iptal olayı (02)
- Bankada vazgeçme (13), bankaya başka kimlikle giriş (08)

CI: `.github/workflows/ci.yml`. Her push/PR'da Mock HHS pytest + .NET build ve üç test projesi sırayla.

**OpenAPI belgesi:** `api/openapi.json` repoda; `OpenApiDocumentTests` gerçek çıktının bu dosyayla aynı olduğunu denetler (web istemcisinin
tipleri ondan üretilir, bkz. `web/README.md`). Uç ya da DTO değişince:
```
$env:OPENAPI_GUNCELLE="1"; dotnet test api/tests/FinCopilot.IntegrationTests --filter OpenApiDocumentTests; Remove-Item Env:OPENAPI_GUNCELLE
cd web; npm run api:tipler
```
Enum benzeri string alan: DTO'da `[property: ValuesFrom(typeof(SabitSinifi))]` (yalnız belge; `OpenApiDocumentation.cs`).

## Yeni migration
```
dotnet ef migrations add <Ad> --project api/src/FinCopilot.Infrastructure --startup-project api/src/FinCopilot.Api --output-dir Persistence/Migrations
```

Fonksiyonlar: [docs/backend-fonksiyon-listesi.md](../docs/backend-fonksiyon-listesi.md) · Şema: [docs/veritabani.md](../docs/veritabani.md)
