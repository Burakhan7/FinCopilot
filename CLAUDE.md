# FinCopilot – Claude Code bağlamı

Bitirme projesi (Manisa Celal Bayar Üniv., teslim Haziran 2027). Geliştirici: Burakhan (GitHub: Burakhan7).
**Yapay zekâ destekli, bankadan bağımsız kişisel finans koçu.** TCMB ÖHVPS v2.0.0 Hesap Bilgisi Hizmeti
üzerinden birden çok bankadaki hesap/kart verisini toplar, anlamlandırır, proaktif öneri sunar.

> İlke: **LLM konuşur, backend hesaplar, kural motoru karar verir.** LLM sadece okuma yapan tool'ları çağırır.

## Çalışma kuralları
- **Teknoloji/mimari kararlarını kendin verme.** Seçenekleri (kısa artı/eksi + önerin) sun, Burakhan karar versin.
- Yanıtlar Türkçe, kısa ve doğrudan. Komutlar kopyala-yapıştır hazır (Windows cmd/PowerShell öncelikli).
- Her adım sonunda testleri çalıştır; geçmeden "bitti" deme.
- Spesifikasyondan doğrulanamayan şeyleri uydurma; README'deki "Doğrulanması gerekenler" listesine ekle.
- Dev DB'de elle SQL: `docker exec fincopilot-sql /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "FinCopilot_Dev_2026!" -C -I -d FinCopilot -Q "..."` (`-I` şart: filtered index'ler QUOTED_IDENTIFIER ister).
- Commit mesajları Türkçe, kısa.

## Alınan kararlar
| Konu | Karar |
|---|---|
| Mobil | Flutter + Riverpod |
| Ana API | .NET 10 LTS, Clean Architecture, CQRS/MediatR **12.5.0** (13+ ticari, yükseltme), EF Core 10 |
| Veritabanı | Microsoft SQL Server 2022 |
| Arka plan işleri | Hangfire (SQL Server deposu) |
| Mock HHS | Python FastAPI (`mock-hhs/`, durumu SQLite'ta) |
| AI servisi | Python FastAPI (`ai-service/`) |
| Yapay zekâ (14.12.2026) | **Tamamen yerel**, bulut LLM yok (Gemini kararı kaldırıldı, kodu silindi). İki ayrı parça: (1) **kategorizasyon modeli** = BERTurk uncased (Bilge-embedding-1B ve TF-IDF yalnız değerlendirmede karşılaştırma); (2) **sohbet modeli** – tool çağırabilen yerel LLM (İP6'da ölçümle seçilecek). Geliştirme donanımı: 6 GB VRAM |
| Banka kartı harcamaları (16.12.2026, 2b) | Hesap hareketi tek kayıt. Banka kartının 09 hareketleri de çekilir; aynı tutar, B yönü, ±1 gün ile hesaptaki `UYE_ISYERI_ISLEMLERI` satırına eşlenir, 09'un işyeri adı ve MCC'si ona eklenir, 09 satırı analizde sayılmaz. Eşleşmeyenler banka metni ayrıştırıcıya |
| Kategorizasyon akışı (16.12.2026, İP4-3d) | Eşleştirmeler (KK ödemesi ↔ kart A, iade ↔ alışveriş, taksit grubu, banka kartı) → hareket tipi yönlendirme → tipin aşama zinciri → kanıt birleştirme (kesin kaynak kazanır; liste + MCC uyumu güveni artırır, çelişkide liste + lowConfidence; model en son, girdi işyeri adı + MCC) → her harekete `category_reason`. MCC tablosu yalnız kesin kodlar. Düzenli kişi transferine bir kez soru, cevap K6 kuralı. Gerçek ekstre seti (234 satır) = teşhis seti, alt sınır; başarı kararı yeni test setiyle |
| D2 (güncel, 17.12.2026) Eski banka kartı hareketleri | 12 ay çekilir, hiçbir hareket silinmez. Son 2 aydaki banka kartı hareketleri 2b ile zenginleştirilir (09 banka kartında yalnız `donemDegeri` 0/-1); eski aylar MCC yayılımı + skor tabanlı kararla kategorize edilir (İP4-3d-9b, `docs/ip4-3d-9b-mcc-yayilimi.md`) |
| D10 (17.12.2026) Kategori sorusu | Kullanıcıya kategori sorusu sorulmaz; İP4-3d-11 (kişi transferi sorusu) çıkarıldı. Kişiden düzenli gelen/giden para "düzenli gelen/giden transfer" olarak işaretlenir. Kullanıcı kendisi değiştirirse K6 kuralı çalışır |
| D11 (17.12.2026) İşyeri sözlüğü | `merchant_mcc_dictionary` global: yalnız işyeri adı ve MCC, kişisel veri yok (`distinct_users` yalnız sayı). Bir kullanıcının son 2 ayından öğrenilen eşleşme başka kullanıcıların eski aylarına da uygulanır |
| D12 (17.12.2026) Kategorisiz | Barajı geçemeyen satır `category_id = null` kalır, silinmez; toplamlarda, düzenli kalemde, tahminde ve KMH'de kullanılır, her senkronda yeniden denenir |
| D4 (18.12.2026) Eşleştirme pencereleri | 2b ±1 takvim günü (TR saati), KK ödemesi ±2 gün, iade 90 gün; `Matching:*`. 2b: aynı banka + tutar + para birimi; en yakın (gün, sonra saat) bağlanır, eşitlikte eşleşme yok → ayrıştırıcı. Banka metni kalıpları Domain'de kod tablosu (`BankDescriptionParser`, banka kodu isteğe bağlı, önce bankanınki); ilk kalıp teşhis setinden. Mock: Marmara (9003) banka kartı harcamasının hesap satırı banka metniyle |
| D5 (18.12.2026) Güven değerleri | Sabit tablo, config'te (`Enrichment:Scores:*`): kullanıcı kuralı 1,00; islAmc/islTur/kurum/hareket tipi/eşleştirme 0,95; liste 0,85; kesin MCC 0,90 (PF adıyla 0,50); bulanık yayılım 0,75; model = olasılık × 0,8. Geçici baraj 0,60 (9b'de kalibre). lowConfidence ayrı sütun (`category_low_confidence`). Şubat'ta kalibrasyon |
| D15 (18.12.2026) Kişi transferinde amaç sözcüğü | islAmc'den sonra, yalnız kişi transferinde: açıklamada tam kelime amaç sözcüğü (kira/aidat/harçlık-burs/okul-yurt; `Enrichment:PurposeKeywords`) → fusion 0,85 (`Scores:PurposeKeyword`), gerekçe "amaç sözcüğü: kira"; kesin kaynak değil. Kategorinin yönü uymalı, karşı taraf adı sayılmaz. Sözcük yoksa transfer-giden/gelen (D10). Mock: kişiye kira %70 islAmc 01, kalanı 99 |
| D14 (18.12.2026) Hava yolu MCC | 4511 ve 3000–3299 → `ulasim` (Mock etiketleri ve işyeri listesiyle aynı); seyahat = konaklama, acente, araç kiralama |
| D13 (17.12.2026) Baraj | Son 2 ayın 2b verisiyle kendi kendini doğrulayarak kalibre edilir (sızıntısız: leave-one-out ya da zamana göre bölme); doğruluk ≥ %95 veren en düşük baraj, `Enrichment:FusionThreshold`. Mock'ta 2b verisi az olduğu için (Mehmet: yılda ~37 banka kartı alışverişi) kalibrasyon varsayılan veriyi değiştirmeyen ayrı bir yoğun banka kartı senaryosuyla yapılır |
| D1 (17.12.2026) Provizyon (99) | Kaydedilir: `is_provisional` + `status` (pending/settled/cancelled) + `settled_by_card_transaction_id`. Kesinleşme eşleştirmesi: (1) aynı `islemNo`; (2) yoksa aynı tutar + aynı normalize işyeri + ±3 gün, dövizlide `orijinalIslemTutari` aynıysa TL'de %3 tolerans; (3) birden çok aday → eşleştirme yok, pending kalır. Pencere/tolerans config'te. 99'da artık görünmeyen ve 10 gün içinde eşleşmeyen → cancelled (toplamlardan çıkar, silinmez). Pending: kullanılabilir limit, nakit akışı tahmini (sonraki ekstre) ve safe-to-spend'e dahil; harcama dağılımında "bekleyen" işaretli; düzenli kalem tespitine girmez. Kategori provizyonda da hesaplanır, kesinleşince kesin satıra taşınır (`category_source='user'` korunur). Mock: kesinleşmede `islemNo` koruyan/değiştiren iki davranış bayrakla + iptal edilen provizyon örneği. **Ek (ön provizyon):** `mcc_categories.is_preauth` (5542, 7011, 3501–3999, 7512, 3351–3441; doğrulanmalı) → kesin tutar ≤ provizyon, aynı işyeri, tek aday; pencere akaryakıt ±3, otel/araç ±7 gün |
| D6 (17.12.2026) Kart ucu kotası | Spesifikasyonda günde 4 sınırı yalnız hesap işlemleri ucunda (HBH 9.8, hesap bazında); kart uçlarında sınır yazmıyor. Yine de temkinli: sistem tetikli kart sorguları (08, 09) hesapla aynı günlük 4 senkronun içinde yapılır, kart için ek sistem sorgusu yok. Zamanlı senkron -1'i yalnız yeni kesimden sonraki ilk senkronda bir kez çeker (`cards.last_closed_period_end`) |
| D7 (17.12.2026) Pozitif dönemler | 1…18 dönemleri çekilmez (anlamı spesifikasyonda yazmıyor). Gelecek taksit tutarları 08'in `donemTaksitTutarBilgisi`'nden `card_installment_schedule`'a; satır ayrıntısı taksit grubundan türetilir |
| Kullanıcı girişi | Kendi sistemimiz: telefon + SMS kodu + PIN + JWT. PIN: ASP.NET PasswordHasher. JWT HS256 (15 dk) + DB'de refresh (30 gün, rotation). Yeni cihaz: SMS + PIN, kayıtlı cihaz: PIN. TCKN ilk banka bağlamada alınır |
| Hassas veri şifreleme | ASP.NET Data Protection (`ISecretProtector`), anahtar halkası SQL Server'da (`data_protection_keys`) |
| Mapping | Elle (kütüphane yok) |
| Doğrulama | FluentValidation, MediatR `ValidationBehavior` ile |
| Test | xUnit + Testcontainers (gerçek SQL Server 2022; Docker Desktop açık olmalı) |
| Senkron | İlk yükleme Hangfire işi (Api kuyruğa atar, Worker yürütür). Zamanlı 4 sabit saat 00/06/12/18 TR. Hatalar sınıflandırılmış (ağ/5xx → 3 deneme; 401 → token yenile + 1; kota/iptal/4xx → tekrar yok). 5. adım 5a (motor) + 5b (olaylar) |
| Uçtan uca test | xUnit + Testcontainers (Mock HHS imajı Dockerfile'dan), varsayılan `dotnet test` içinde; CI: GitHub Actions (push/PR, test projeleri sırayla) |
| Olaylar | BAKIYE olayı → sadece o hesabın bakiyesi (`/hesaplar/{ref}/bakiye`, ayrı kota). `/olay-dinleme` anonim + doğrulama. Abonelik Worker açılışında + günlük. Rıza bakımı: dolanlar S + 7 gün kala `consent_expiring` uyarısı |
| Rıza modülü | TCKN ilk banka bağlamada (`PUT /me/tckn`), arama özeti HMAC-SHA256 (`Security__TcknHashKey`). Banka listesi `Hhs:Banks` config → açılışta `banks`'e upsert. HHS HTTP: Microsoft.Extensions.Http.Resilience (retry sadece GET). İzinler 01–09 hepsi, süre 180 gün, geçmiş 365 gün. Ayrık GKD 5. adımda |
| TCKN düzeltme | Sadece onaylı banka bağlantısı yokken; SMS + PIN; bekleyen rızalar bankada iptal |
| PIN / oturum güvenliği | Kilit: `POST /auth/unlock` (oturum döndürülür). SMS kodu ayrı adımda doğrulanır (`/auth/otp/verify` → bilet). PIN'imi unuttum: SMS + yeni PIN, bütün oturumlar kapanır. Biyometri Android/iOS ile |
| İP4 kategoriler (K1) | Birleşik, iki seviyeli liste (Mock etiketleriyle birebir eşlenir): 21 gider (fatura altında elektrik/dogalgaz/su/telefon-internet), 6 gelir, kendi-hesaplari-arasi. Transfer niteliğindekiler harcama/gelir analizine girmez |
| İP4 kategorizasyon yeri (K2) | Kesin kurallar .NET'te (kendi hesapları arası → kullanıcı kuralı → islAmc → islTur → kurum adı (havale/EFT) → işyeri eşleştirme), yalnızca model `ai-service`'te |
| İP4 ML (K3) | BERTurk uncased, kendi verimizle eğitilir (ekran kartı ~3 dk), model dosyası git'e girmez, Docker imajına kopyalanır. Kategori her zaman modelin tahmini; güven < 0,60 → `lowConfidence` (kullanıcıdan onay) |
| İP4 LLM yedeği (K4) | Kaldırıldı (14.12.2026) |
| Tekrarlayan kalem (K5) | .NET Application, deterministik |
| Kategori düzeltme (K6) | Varsayılan sadece o işlem; "bu işyerinin hepsine uygula" → `user_category_rules`. Her düzeltme `category_corrections`'a yazılır; satır federe öğrenme (İP7) için modelin girdilerini (normalize açıklama, karşı taraf anahtarı, islTur, yön, kanal, tutar) ve o anki tahmini (model sürümü, eski kategori/kaynak/güven) taşır, kullanıcı bazında bölümlenir |
| Değerlendirme verisi (K7) | Eğitim: Mock etiketleri + çoğaltma. `dev_manual.csv` (279) = geliştirme seti, bağımsız kanıt değil. **Test seti:** gerçek ekstrelerden ≥ 100 anonim satır, Burakhan etiketler, git'e girmez. İşyeri listesi (OpenStreetMap, `api/tools/brands`) 14.12.2026'da **donduruldu**; test seti toplandıktan sonra listeye ekleme yapılmaz. Skorlar ayrı: (a) gerçek dağılım, hedef macro-F1 ≥ 0,90; (b) listede olmayan işyerleri |
| Finansal parametreler (K8, K9) | Yürürlük tarihli `financial_parameters` tablosu; **tüm oranlar aylık** ve kesir olarak (0,0425). Kullanıcı ayarı (`user_settings`) önceliklidir |
| KMH vergisi (K10) | Bireysel KMH faizine faiz tutarı üzerinden %15 BSMV + %15 KKDF (anaparaya değil): tutar × aylık oran × gün/30 × (1 + BSMV + KKDF). Bayrak yok; oranlar `kmh_bsmv`, `kmh_kkdf` parametreleri. Kaynak: Yapı Kredi ürün ücretleri, DenizBank Taksitli KMH bilgilendirme formu |
| Değişken harcama (K11) | Son 90 günün günlük ortalaması (düzenli kalem, transfer, kart ödemesi hariç) |
| Maaş günü (K12) | `salary` tipli düzenli kalemden otomatik; `user_settings.payday_day` girilmişse o geçerli |
| Uyarılar (K13) | Kesin: son ödeme yaklaşıyor + bakiye yetersiz, 7 gün içinde eksiye düşme, KMH kullanımı. Zaman kalırsa: abonelik fiyat artışı, beklenen maaş gelmedi |
| Güvenli tampon (K14) | Varsayılan 1.000 TL, `user_settings.safety_buffer` ile değiştirilebilir |
| Geliştirme DB | Docker'da SQL Server 2022 (`docker-compose.yml`, host portu **14333** — 1433 başka projelerle çakışır; sa şifresi `FinCopilot_Dev_2026!`) |

## Repo
```
docs/        mimari.md, veritabani.md (ER + tablolar), backend-fonksiyon-listesi.md,
             ohvps-hesap-bilgisi-referans.md, mock-veri-parametreleri.md, yol-plani.md
mock-hhs/    Sahte banka (bitti, 39 test)
api/         .NET backend (Faz 2 – iskelet + ilk migration hazır, bkz. api/README.md)
ai-service/  Yerel kategorizasyon modeli (BERTurk) + değerlendirme (bkz. ai-service/README.md)
mobile/      Flutter (Faz 2 sonu – boş)
```
Önce ilgili `docs/` dosyasını oku; tasarım orada.

## Durum (Ekim 2026)
**Faz 0 ✅** dokümanlar · **Faz 1 ✅** Mock HHS:
- Rıza (oluştur/sorgula/iptal), durum makinesi B→Y→K→S/I, iptal kodları (01,02,03,04,05,08,09,13)
- Yönlendirmeli GKD sahte banka sayfası (`/gkd/{rizaNo}`), ayrık GKD sahte banka mobil uygulaması (`/banka-uygulamasi`)
- Token (`/erisim-belirteci`, yet_kod + yenileme), veri uçları (hesaplar, bakiye, işlemler, kartlar, kart-detay, kart-hareketleri)
- İzin kontrolü 01–09, PSU-Initiated pencere kuralları (E: 1 ay, H: 24 saat), günde 4 sistem sorgusu
- Olay aboneliği + iletim (AYRIK_GKD_BASARILI/BASARISIZ, KAYNAK_GUNCELLENDI BAKIYE/HESAP_BILGISI_RIZASI), 3 deneme
- BDDK/TCMB parametreli 12 aylık sentetik veri, 3 persona (Ayşe öğrenci, Mehmet maaşlı, Zeynep serbest)
- Demo betikleri: `scripts/demo_akis.py`, `scripts/demo_ayrik_olay.py`

## Sıradaki: Faz 2 – .NET backend
1. ✅ Solution iskeleti (Domain/Application/Infrastructure/Api/Worker), SQL Server, ilk migration — 13 birim + 7 integration testi
2. ✅ Kullanıcı kaydı/giriş (`/auth/*`, `/me`) — toplam 36 birim + 22 integration testi
3. ✅ Rıza modülü (`/banks`, `/me/tckn`, `/consents/*`): drmKod, durum makinesi (Domain), token şifreleme, HHS'den durum tazeleme — toplam 66 birim + 40 integration; gerçek Mock HHS ile elle uçtan uca denendi
4. ✅ `IHhsClient` adapter (MockHhsClient): rıza/token + 6 veri ucu (hesaplar, bakiye, işlemler, kartlar, kart-detay, kart-hareketleri), PSU-Initiated, sayfalama (`HhsPage`), kota hatası (`IsRateExceeded`). Sözleşme testleri gerçek Mock HHS yanıtlarından alınmış fixture'larla (`tests/FinCopilot.UnitTests/Hhs/Fixtures/`) — toplam 75 birim + 40 integration. `FakeHhsClient` veri uçları 5. adımda doldurulacak
5a. ✅ Senkron motoru (`SyncService`, `BankDataWriter`, `SyncJobs`): ilk 12 ay yükleme (callback → Hangfire → Worker), zamanlı senkron 00/06/12/18 TR (günde ≤4, `sync_jobs`'tan), sınıflandırılmış hata/yeniden deneme, `GET /accounts`, `GET /cards`, `ConsentDto.lastSync` — toplam 86 birim + 51 integration; gerçek Mock HHS + Api + Worker ile uçtan uca denendi
5b. ✅ Olaylar: `POST /olay-dinleme` + `/sistem-olay-dinleme` (anonim, 202, `event_inbox` idempotent, işleme Worker'da), BAKIYE → tek hesap bakiyesi (ayrı kota), rıza olayları → durum tazeleme, ayrık GKD (`gkdYontem: "A"`, olay veya GET ile tamamlanır), abonelik (Worker açılışı + 02:00), rıza bakımı 03:00 (S, 7 gün kala uyarı, takılı B/Y) — toplam 89 birim + 67 integration; gerçek Mock HHS olaylarıyla uçtan uca denendi
6. ✅ Uçtan uca test (`FinCopilot.E2ETests`): Mock HHS container (Dockerfile) + SQL + Api Kestrel + Hangfire, 4 senaryo; GitHub Actions CI (`.github/workflows/ci.yml`) — toplam 89 birim + 67 integration + 4 E2E

**Faz 2 backend bitti.** Mobil (ekip arkadaşı mehmetusta03 iskeleti kurdu; Flutter 3.35 uyumlu paketler): web (Chrome) için giriş (telefon → SMS → PIN; kayıt yoksa register, kayıtlıysa login), banka bağlama (TCKN, `/consents` + `redirectUri`, banka sayfası, `/#/gkd-donus` dönüş ekranı, ilk yükleme takibi), hesaplar/kartlar ekranı ve ana sayfa (`GET /overview`: nakit, KMH, kart borcu, yaklaşan ödemeler, son işlemler; günlük limit Faz 4) backend'e bağlandı. Çalıştırma: `.\scripts\dev-baslat.ps1` + `cd mobile; flutter run -d chrome --web-port 5555`. Kalan mobil işler: Flutter iskeleti, onboarding (telefon + SMS + PIN), banka bağla akışı (TCKN, GKD yönlendirme/deep link, ayrık GKD bekleme ekranı), Android/iOS deep link (app_links, `fincopilot://gkd-donus`), ayrık GKD bekleme ekranı, biyometri (Android/iOS ile).

**2.1 PIN ve oturum güvenliği ✅:** `POST /auth/otp/verify` (SMS kodu PIN'den önce doğrulanır → 10 dk tek kullanımlık, telefona bağlı bilet; register/login/pin-reset bununla), `POST /auth/unlock` (refresh token + PIN, oturum döndürülür, yeni oturum açılmaz; cihaz uyuşmazsa oturum kapanır), `POST /auth/pin/reset` (SMS bileti + yeni PIN, kilit kalkar, bütün oturumlar kapanır). Hatalı PIN sayacı login/unlock ortak (`PinGuard`). Tek kullanımlık değerlere EF eşzamanlılık belirteci (→ 409 `concurrent_request`). Mobil: PIN cihazda tutulmaz (eski `pin_hash` silinir), PIN ekranı modları create/login/unlock/reset, "PIN'imi unuttum", korumalı ekranlar bu çalıştırmada PIN girilmeden açılmaz (kilit sonrası geldiği ekrana döner), 5 dk arka plan → kilit — toplam 95 birim + 90 integration, mobil 19 test.

**TCKN düzeltme ✅:** `PUT /me/tckn` değiştirirken SMS bileti + PIN, sadece onaylı (K) banka yokken; bekleyen rızalar bankada iptal. Mobil: banka dönüşünde iptal kodu 08 (kimlik uyuşmazlığı) → "Kimlik numaramı düzelt", banka bağla ekranında maskeli TCKN + Düzenle (`/tckn`) — toplam 95 birim + 95 integration + 4 E2E, mobil 23 test.

**İP4-1 ✅ Kategori altyapısı:** `CategoryCatalog` (32 sabit kimlikli kategori, `is_transfer`), `MerchantCatalog` seed (Mock şablonları + zincirler, kalıba özel kategori `merchant_aliases.category_id`), `user_category_rules`, `category_corrections` (federe öğrenme girdileri + tahmin anı), KVKK cascade — toplam 100 birim + 97 integration + 4 E2E. Plan: [docs/ip4-ip5-plan.md](docs/ip4-ip5-plan.md).

**İP5-1 ✅ Finansal parametreler:** `financial_parameters` (yürürlük tarihli, aylık kesir; seed 01.10.2026: kart akdi/gecikme kademeleri, KMH, asgari ödeme, BSMV/KKDF), `FinancialParameters` (kademe/asgari ödeme/vergi çarpanı), `IFinancialParameterProvider` (tarihte geçerli değer, yoksa en eski + "yaklaşık"; `user_settings` oranları öncelikli), `user_settings.safety_buffer` (1.000) — toplam 111 birim + 100 integration + 4 E2E.

**İP4-2 ✅ Kural tabanlı kategorizasyon** (`Application/Enrichment`): `DescriptionNormalizer` (büyük harf + TR katlama, rakam blokları/il-ilçe/TR eki silinir, ilk token korunur; ai-service aynısını uygulamalı), `MerchantMatcher` (exact/prefix/regex, en uzun kalıp), `CategoryRules` (kendi hesapları arası → kullanıcı kuralı → islAmc → islTur → işyeri; güven 1), `OwnTransferDetector` (±1 dk, aynı tutar, farklı hesap), `RuleCategorizer` (kategorisizleri işler, `user` ezilmez, pazar yerinde sadece `merchant_id`). Henüz tetikleyen iş yok (İP4-4) — toplam 213 birim + 103 integration + 4 E2E.

**İP5-2 ✅ Kart döngüsü:** `CardCycleCalculator` (Domain/Rules; sonraki kesim = +1 ay ay sonu kırpmalı, sonraki son ödeme = aynı gün farkı, asgari ödeme ekstreden ya da BDDK oranıyla, kalan limit, sadece asgari ödenirse faiz = kalan × akdi kademe × gün/30 + BSMV/KKDF, Türkçe açıklama), `GET /cards/cycles` (kullanıcı oranı öncelikli). Mock kademe sınırı backend'e uyduruldu (180.000 dahil 2. kademe) — toplam 230 birim + 106 integration + 4 E2E.

**İP4-3 ✅ ai-service iskeleti ve ML modeli:** FastAPI `GET /health`, `POST /categorize` (`X-Service-Key`, ≤500 kalem, ML ≥ 0,60 → `ml`, altı LLM açıksa `llm`, değilse `none` + yöne göre `diger`/`diger-gelir`; yanıtta `mlCategory`/`mlConfidence`), TF-IDF karakter+kelime + yapısal alanlar → LogisticRegression, model Docker imajında eğitilir (`requirements.lock`, Python ≥ 3.12; yerelde `py -3.13`), Gemini yedeği kapalı varsayılan + PII maskeleme, Python normalizer .NET test vakalarını okuyarak eşlik testi. Mock: üreteç gerçek kategoriyi iç alanda tutar (`_label`/`_group`, API'ye çıkmaz), `scripts/export_labels.py` → `ai-service/data/labels_synthetic.csv` (4120 satır, 110 şablon); `holdout_manual.csv` 279 şablon dışı açıklama (etiketleri Mehmet kontrol edecek). Değerlendirme (`eval/report.md`): şablon dışı ML doğruluğu sentetik 5 katlı 0,39, elle set 0,34 — eğitim verisi çeşitliliği yetersizdi — Mock 39, ai-service 38 test.

**İP4-3b ✅ Eğitim verisi çoğaltma ve kaskad değerlendirmesi:** sektör sözlüğü (`train/lexicon.py`, kategori bilgisinden; elle sete bakılmadan) + kişi transferleri (`train/augment.py`, deterministik), Gemini ile bir kerelik işyeri adları `train/generate_names.py` → `data/augment_names.csv` (1016 ad, `gemini-3.5-flash-lite`; geçici hatada tekrar dener, kaldığı yerden devam eder). Eğitim–elle set normalize kesişimi 0 (test). `api/tools/FinCopilot.RuleEval`: gerçek `CategoryRules.Decide` + MerchantCatalog seed'i bellekte, CSV girdi/çıktı; `eval/evaluate.py` `dotnet run` ile çağırır. Üç skor ayrı: yalnız ML / kurallar + ML / kurallar + ML + LLM (`--llm`); hedef tam kaskad ≥ 0,90. Şimdiki: elle set yalnız ML 0,78, kurallar + ML (eşik 0,60) 0,74, **kurallar + ML + LLM 0,943** (macro-F1 0,784; 62/62 LLM yanıtı; etiketler henüz Mehmet'ten geçmedi); sentetik kurallar + ML 0,957 (sentetikte LLM ölçümü Gemini 503 yüzünden alınamadı). LLM istemcisi geçici hatada tekrar dener (serviste 1+3 sn, değerlendirmede uzun) — toplam 233 birim, ai-service 52 test.

**İP4-3c ✅ Yerel model, kurum kuralı, işyeri listesi** (İP4-3/3b'deki Gemini, eşik → `none` ve sözleşme bilgisi bununla geçersiz): BERTurk uncased varsayılan (`train/train_bert.py`, `app/bert.py`), yanıt `{id, category, confidence, lowConfidence}`; `OrganizationRules` (islAmc gelmeyen havalede site yönetimi/vergi dairesi/SGK/belediye/şirket adı); `osm_brands.csv` (194 zincir, 144'ü yeni; mekanik seçim, migration `OsmBrands`), `CatalogTests.Catalog_is_frozen`; `MerchantMatcher` ödeme kuruluşu öneki ve tireyi atar; eğitime kurumsal havale satırları (9248 satır). Rapor: [docs/degerlendirme/ip4-sonuclar.md](docs/degerlendirme/ip4-sonuclar.md). Geliştirme setinde (bağımsız değil) kurallar + model, macro-F1: **BERTurk (a) 0,919 / (b) 0,878**, TF-IDF 0,920 / 0,856, Bilge 0,877 / 0,862. Artışın çoğu kural, liste ve eğitim verisinden; BERTurk'ün TF-IDF'e üstünlüğü küçük, kesin karşılaştırma test setinde. **Bekleyen:** Burakhan gerçek ekstre test setini toplar (`ai-service/README.md`), başarı kararı ona göre. `Microsoft.Bcl.Cryptography` 10.0.16'ya sabitlendi (CVE-2026-128145) — toplam 264 birim + 106 integration + 4 E2E, ai-service 58 test.

**Çıkış yap ✅:** ana sayfa hesap menüsü → onay → `POST /auth/logout` (ulaşılamazsa da yerel çıkış), cihazdan oturum + telefon + bekleyen rıza silinir, cihaz kimliği kalır → giriş ekranı — mobil 26 test.

**İP4-3d (devam, plan: [docs/ip4-3d-yol-plani.md](docs/ip4-3d-yol-plani.md)):** 3d-0 ✅ bekleyen işler commit'lendi · 3d-1 ✅ Mock 09 Tablo 24/25 (`donemDegeri`, MCC, taksit satırları, provizyon, maskeleme) · 3d-2 ✅ Mock 08 Tablo 23 (09 ile tutarlı) · 3d-3 ✅ Mock banka kartı 08/09 (0/-1, hesapla tutarlı, %4 eşleşmeyen, ayrı rng → etiketler aynı), `srlmYon` A azalan/Y artan (spesifikasyondan doğrulandı) · 3d-4 ✅ .NET kart DTO'ları (`HhsCardDetail`, `HhsCardTransaction`, `HhsCardPage`; borçlar pozitif), dönem bazlı senkron (`CardPeriods`; StatementNotCreated'da durur), banka kartı 09 saklanır ama ana sayfa/kategorizasyonda sayılmaz · 3d-5 ✅ migration `CardFieldsMccMatching` (kart hareketi: mcc, dönem, taksit dönemi, döviz sütunları, provizyon durumu, 2b bağı, category_reason; hesap hareketi: mcc, işyeri, match_source; 08 sonraki/kalan alanları; `card_installment_schedule`; `mcc_categories`; `fx_info`/`isl_turu`/`merchant_raw` veriyle taşınıp kaldırıldı) · 3d-5b ✅ provizyon (D1): yerinde kesinleşme, `ProvisionSettler` (numara değişince eşleştirme, döviz toleransı, çok aday → pending, 10 gün → cancelled, kategori taşıma), `Provision:*` ayarları; D6 -1 bir kez (`cards.last_closed_period_end`); Mock döviz farkı + iptal edilen provizyon örnekleri; ön provizyon (`is_preauth` MCC, kesin tutar ≤ provizyon, Mock'ta düşük kesin tutarla kesinleşme) · 3d-6 ✅ `CardCycleCalculator` önce 08 (`sonraki*` tarihler, asgari, `kalanEkstreBorcu`, `kalanAsgariOdemeTutari`), eksik ya da tutarsızsa hesaplar; kısmi ödemede kalan asgari ve faiz kalan borçtan, tamamı ödenmiş ekstrede yaklaşan son ödeme sonraki dönemin; `/cards/cycles` kaynakları (`bank`/`calculated`) ve Türkçe açıklama döndürür; tutarsız 08 tarihi loglanır ("bankanın değeri tutarsızdı, hesaplandı") · 3d-7 ✅ `MccCatalog` (593 ön provizyon + 370 kesin + 22 geniş, kaynak README), MCC aşaması liste → MCC → model (yalnız B ve `is_precise`; güven 0,90, PF adıyla 0,50, liste çelişkisinde liste + 0,50), `Enrichment:PaymentFacilitators`, ai-service sözleşmesinde isteğe bağlı `mcc` (model kullanmıyor), RuleEval MCC'li/MCC'siz rapor — hava yolu MCC → ulaşım (D14) · 3d-8 ✅ `MovementTypeClassifier` (14 tip, kartta `islemTuru` yok: yön, MCC, taksit, maskeli faiz/komisyon), tipin zinciri, `EvidenceResolver` (kesin kaynak kazanır; liste/MCC/model birleşir; çelişkide liste + `category_low_confidence`; belirsizlik < 0,15 ve baraj 0,60 → Kategorisiz + nedeni), kişi transferi → transfer-giden/gelen (D10), `FromCardIslTur` kalktı, RuleEval tip/gerekçe sütunları · D15 ✅ kişi transferinde amaç sözcüğü (fusion 0,85), Mock kişiye kira %70 islAmc 01 / %30 99, RuleEval tip başına doğruluk (Mock: transfer_person 118/118, tümü %99,4) — toplam 410 birim + 126 integration + 4 E2E, Mock 75, ai-service 59 · 3d-9 ✅ `DebitCardMatcher` (2b, D4; eşleşene 09'un MCC'si + işyeri adı, `match_source=card09`, kart satırına `matched_transaction_id`; eşleşmeyene `BankDescriptionParser`, `parser`; işyeri bilgisi değişince kullanıcınınki değilse kategori silinir), `SpendingScope` (toplamlara girenlerin tek tanımı; 09 yok), RuleCategorizer işyeri adını kullanır, ana sayfa son işlemlerde işyeri adı, teşhis setinin 85 POS satırının 85'i ayrışıyor, E2E'de Mock ile eşleşme + toplam değişmez — toplam 449 birim + 128 integration + 4 E2E, Mock 75, ai-service 59. Sıradaki: 3d-10 KK ödemesi, iade ve taksit eşleştirmeleri.

**Backend'i çalıştırma:** bkz. [api/README.md](api/README.md) (`docker compose up -d sqlserver` → `dotnet ef database update` → Api `http://localhost:8080`).

**Açık konular (sonra sorulacak):**
- Data Protection anahtarları DB'de düz XML; üretimde anahtarların sertifika/ortam anahtarıyla ayrıca şifrelenmesi (`ProtectKeysWith...`).
- Gerçek SMS sağlayıcısı (şimdilik `LoggingSmsSender` sadece loga yazar).
- Access token iptali: logout sadece refresh'i kapatır, access token en fazla 15 dk daha geçerli kalır.

## Mock HHS'yi çalıştırma
```
cd mock-hhs
.venv\Scripts\activate
pytest
uvicorn app.main:app --reload --port 8090      # Swagger: /docs · test kullanıcıları: /_mock/info
```
YÖS kodu `8001` · bankalar 9001 Anadolu, 9002 Ege, 9003 Marmara · şifre `Test1234` · SMS `123456`
Backend hazır olunca: `MOCK_HHS_YOS_EVENT_URL=http://localhost:<api-port>/olay-dinleme`

## ÖHVPS kritik kuralları (özet)
- Bir kullanıcının bir YÖS için bir bankada tek aktif rızası olur; yeni talep eskisini 01 ile iptal eder.
- Rıza bireyselde en fazla 6 ay. Access token `X-Access-Token` başlığıyla. Başlıklar: X-Request-ID, X-ASPSP-Code, X-TPP-Code, PSU-Initiated.
- Sistem tetikli sorgu günde 4, 24 saat penceresi → backend veriyi kendi DB'sinde tutar, olaylarla tazeler.
- Tutarlar string ("1234.50"). islAmc kodları: 01 konut kirası, 05 maaş, 11 aidat… (bkz. docs).
