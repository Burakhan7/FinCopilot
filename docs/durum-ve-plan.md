# FinCopilot – Durum ve Devam Planı

> **Claude Code için:** Bu dosya projenin güncel durumunu, kalan işleri ve takip listesini tutar.
> Her oturumun başında bu dosyayı ve `CLAUDE.md`'yi oku. Bir görevi bitirip testleri geçtiğinde
> ilgili kutuyu `[x]` yap, "Durum özeti" tablosunu ve en alttaki "Güncelleme günlüğü"nü güncelle.
> Tasarım ayrıntıları `docs/` altındaki dokümanlarda; bu dosya onların yerine geçmez, onlara yönlendirir.

Son güncelleme: **3 Aralık 2026**

---

## 0. Burakhan için özet (3 Aralık) — önce burayı oku

Memo (Claude Code ile) 2–3 Aralık'ta mobilin **karara bağlı olmayan tüm işlerini** bitirdi ve **backend'in Hafta 2–5 analitik işlerini** yazdı.

**Mobil — `main`'de, 97 test geçiyor, CI'da:** kimlik akışı + biyometrik kilit, banka bağlama (Y/A, GKD dönüşü), hesaplar/kartlar, işlemler (filtre, sayfalama, kategori düzeltme), ana ekran (günlük limit, mali tablo, yaklaşan ödemeler, harcama dağılımı), kart ödemeleri/önerisi, abonelikler, simülasyon, bildirimler. Backend ucu olmayan yerlerde "yakında" gösterir; uçlar gelince kendiliğinden bağlanır (§12 şekli).

**Backend — henüz commit edilmedi (Memo'nun makinesinde):** §12'deki tüm uçlar + senkron sonrası motorlar yazıldı; derleniyor, **120 birim testi geçiyor**, 18 yeni entegrasyon testi yazıldı ama **Docker sorunu yüzünden henüz koşmadı**. Testler geçince `main`'e girecek. Ayrıntı: `api/README.md` → "İşlemler ve analitik".

**Senin kodunda değişenler (gözden geçir):**
- `SyncService`: başarılı senkronun sonunda `EnrichmentRunner` çağrılıyor (taksit çıkarma → tekrarlayan ödeme tespiti → uyarı kuralları). Hata verirse senkron başarılı kalır, sadece loglanır.
- Domain: `Transaction` ve `CardTransaction` ortak `ICategorizable` arayüzünü uyguluyor (alan değişikliği yok).
- Yeni: `Application/Transactions`, `Application/Analytics`, `Application/Enrichment`, `Application/Alerts`, `Application/Common/LocalCalendar`; `Api/Controllers/TransactionsController`, `AnalyticsController`; `Analytics` ayar bölümü.
- **Migration yok** — mevcut tablolar (`installments`, `recurring_items`, `alerts`, `user_settings`) kullanıldı.

**Senden karar beklenenler** (ayrıntı §13; parantez içi şu anki varsayılan):
1. **§12 sözleşmeleri** — backend artık bu şekle göre; değişiklik istersen ikisini birlikte değiştiririz.
2. **Mobil paket adı / org** (⚖ #2) — Android/iOS klasörleri, deep link, biyometri ayarı ve emülatörde ilk uçtan uca deneme buna bağlı.
3. **Firebase projesi** (⚖ #5) — push bildirimi (şimdilik sadece uygulama içi liste).
4. **Kategorizasyon nerede** (⚖ #3: .NET mi ai-service mi) — şu an hiçbir işlem kategorize edilmiyor; harcama dağılımında her şey "Kategorisiz".
5. **Faiz oranları** (boş → faiz tahmini 0), **döviz hesapları** (toplama katılmıyor), **kendi hesaplar arası transfer** (harcama sayılıyor), **taksitli alışveriş harcamada** (alındığı ay tam tutar), **günlük limit "dar" eşiği** (%20).
6. Küçük backend önerileri: `GET /banks`'e `supportsDecoupled`, ekstreye `currency`, kilit ekranında PIN girişinin her seferinde yeni oturum açması, SMS kodunu kayıttan önce doğrulama ucu.

**Ortam notu:** Memo'nun makinesine .NET 10 SDK ve Docker Desktop yeni kuruldu; Docker motoru ilk açılışta "Resource Saver" küçültmesinde çöktü, yeniden başlatılması bekleniyor.

---

## 1. Proje kimliği

| | |
|---|---|
| Ad | **FinCopilot: Çoklu Finansal Hareketlerin Yapay Zeka Destekli Konsolidasyonu ve Karar Destek Sistemi** |
| TÜBİTAK 2209-A başlığı | Çoklu Banka Hesap ve Kart Hareketlerinin Hibrit Yapay Zekâ Yaklaşımıyla Konsolidasyonu, Sınıflandırılması ve Doğrulanabilir Kişisel Finans Karar Desteği |
| Tür | Bitirme projesi — Manisa Celal Bayar Üniversitesi, Bilgisayar Mühendisliği |
| Ekip | **Burakhan Gültoplar** (GitHub: `Burakhan7`) — backend, mimari, dağıtım · **Mehmet Usta "Memo"** (GitHub: `mehmetusta03`) — Flutter mobil |
| Danışman | Volkan Altıntaş |
| Repo | https://github.com/Burakhan7/FinCopilot (public, tek dal: `main`, sahibi Burakhan; Memo collaborator) |
| Hedef | **Uygulamanın çekirdeği Ocak 2027 ortasına kadar bitecek** (güz ara rapor + demo). Final teslim Haziran 2027 |
| İlke | **LLM konuşur, backend hesaplar, kural motoru karar verir.** LLM sadece okuma yapan tool'ları çağırır, rakam üretmez |

Ne yapar: TCMB ÖHVPS v2.0.0 Hesap Bilgisi Hizmeti üzerinden birden çok bankadaki hesap/kart verisini
toplar, kategorize eder, nakit akışını tahmin eder ve proaktif öneri sunar (kart önerisi, KMH uyarısı,
son ödeme hatırlatması, günlük harcama limiti…). Kullanıcı sorunları ve fonksiyon eşlemesi:
`docs/fincopilot-fonksiyon-tablosu.pdf`, fonksiyonların girdi/çıktı tanımları: `docs/backend-fonksiyon-listesi.md`.

## 2. Çalışma kuralları (CLAUDE.md'den, değişmez)

- **Teknoloji/mimari kararlarını kendin verme.** Seçenekleri kısa artı/eksi + önerinle sun, Burakhan karar versin. Bu dosyada "⚖ Karar gerekli" ile işaretli maddelerde dur ve sor.
- Yanıtlar Türkçe, kısa ve doğrudan. Komutlar kopyala-yapıştır hazır, **Windows cmd/PowerShell öncelikli**.
- Her adım sonunda testleri çalıştır; geçmeden "bitti" deme.
- Spesifikasyondan doğrulanamayan şeyi uydurma; kök `README.md` → "Doğrulanması gerekenler" listesine ekle.
- Commit mesajları Türkçe, kısa. Önek kalıbı: `api: …`, `mobile: …`, `ai-service: …`, `mock-hhs: …`, `docs: …`.
- Her hafta sonunda `main`'e çalışır durumda bir şey girsin (Ekim 21 – Aralık 2 arası 6 hafta commit yok; tekrarlanmasın).

## 3. Teknoloji yığını (alınmış kararlar)

| Katman | Teknoloji |
|---|---|
| Mobil | Flutter ≥3.35 (Dart ≥3.9) + Riverpod 3, go_router, Dio, flutter_secure_storage, app_links, local_auth, firebase_messaging, freezed/json_serializable |
| Ana API | .NET 10 LTS, Clean Architecture, CQRS/MediatR **12.5.0** (13+ ticari, yükseltme), EF Core 10, FluentValidation, elle mapping |
| Arka plan | Hangfire (SQL Server deposu), ayrı `FinCopilot.Worker` süreci |
| Veritabanı | Microsoft SQL Server 2022 (dev: Docker) |
| Mock HHS | Python FastAPI (`mock-hhs/`, durum SQLite'ta) |
| AI servisi | Python FastAPI (`ai-service/`) — **henüz boş** |
| LLM | Gemini (function calling); karşılaştırma için Ollama yerel model. **Bu dönem eklenip eklenmeyeceği açık (bkz. §7)** |
| Bildirim | Firebase FCM |
| Test | xUnit + Testcontainers (gerçek SQL Server + Mock HHS container), pytest |
| CI | GitHub Actions (`.github/workflows/ci.yml`): push/PR'da Mock HHS pytest + .NET build + birim/integration/E2E |
| Dağıtım | Docker Compose, Hetzner VPS |

Kimlik: kendi sistemimiz — telefon + SMS kodu + PIN + JWT (HS256, access 15 dk, refresh 30 gün DB'de, rotation + tekrar kullanım tespiti). Yeni cihaz: SMS + PIN, kayıtlı cihaz: sadece PIN. PIN **sunucuda** PBKDF2 ile hash'lenir. TCKN ilk banka bağlamada alınır.

## 4. Repo haritası

```
CLAUDE.md                  Claude Code ana bağlamı (kararlar, kurallar, Faz 1–2 ayrıntıları)
README.md                  Genel bakış + "Doğrulanması gerekenler" listesi
docker-compose.yml         Şimdilik sadece sqlserver (fincopilot-sql, 1433)
.github/workflows/ci.yml   CI: Mock HHS + .NET + mobil (Flutter 3.35.x ve stable)
docs/
  mimari.md                Mimari
  veritabani.md            ER diyagramı + tüm tablolar + seed kategorileri
  backend-fonksiyon-listesi.md   Tüm analitik/LLM tool fonksiyonları (girdi, tablo, çıktı, MVP/F2)
  fincopilot-fonksiyon-tablosu.pdf  15 kullanıcı sorunu → veri kaynağı → fonksiyon → ekranda görünen
  ohvps-hesap-bilgisi-referans.md   ÖHVPS uç ve alan referansı
  mock-veri-parametreleri.md        Sentetik veri parametreleri (BDDK/TCMB)
  yol-plani.md             Orijinal 8 fazlı plan (Haziran teslimine göre) + karar tablosu
  durum-ve-plan.md         ← BU DOSYA (sıkıştırılmış Ocak planı + takip)
mock-hhs/                  Sahte banka — BİTTİ (36 test)
api/                       .NET backend — Faz 2 BİTTİ (89 birim + 67 integration + 4 E2E); analitik/motorlar yazıldı, commit bekliyor (120 birim test)
  src/FinCopilot.Domain | Application | Infrastructure | Api | Worker
  tests/FinCopilot.UnitTests | IntegrationTests | E2ETests
ai-service/                Sadece README — BAŞLANMADI
mobile/                    Flutter — Hafta 1–5 ekranları bitti (97 test); §12 uçlarına bağlı, uç yoksa "yakında"
```

## 5. Ortamı çalıştırma (PowerShell, repo kökünden)

```powershell
# 1) Veritabanı
docker compose up -d sqlserver
dotnet ef database update --project api/src/FinCopilot.Infrastructure --startup-project api/src/FinCopilot.Api

# 2) Mock HHS (ayrı terminal) — Swagger: http://localhost:8090/docs · test kullanıcıları: /_mock/info
cd mock-hhs; .venv\Scripts\activate
$env:MOCK_HHS_YOS_EVENT_URL="http://localhost:8080/olay-dinleme"
uvicorn app.main:app --reload --port 8090

# 3) Api (ayrı terminal) — http://localhost:8080/health · OpenAPI: /openapi/v1.json · Hangfire: /hangfire
dotnet run --project api/src/FinCopilot.Api

# 4) Worker (ayrı terminal) — ilk yükleme ve zamanlı senkron için ŞART
dotnet run --project api/src/FinCopilot.Worker

# 5) Testler
dotnet test api/FinCopilot.sln          # Docker Desktop açık olmalı
cd mock-hhs; pytest
cd mobile; flutter analyze; flutter test
```

Sabit dev değerleri:
- SQL Server: `localhost:1433`, `sa` / `FinCopilot_Dev_2026!`, DB `FinCopilot`. Elle SQL: `docker exec fincopilot-sql /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "FinCopilot_Dev_2026!" -C -I -d FinCopilot -Q "..."` (`-I` şart)
- Api SMS kodu (Development): her zaman `123456`, log'a `[SAHTE SMS]` düşer
- Mock HHS: YÖS kodu `8001` · bankalar `9001` Anadolu, `9002` Ege, `9003` Marmara (hepsi ayrık GKD destekli) · banka şifresi `Test1234` · banka SMS `123456`
- Personalar (12 ay sentetik veri): Ayşe (öğrenci), Mehmet (maaşlı), Zeynep (serbest)
- GKD dönüş deep link'i: `Hhs:RedirectUri` = **`fincopilot://gkd-donus`** (mobil bu şemayı yakalamalı)

Android emülatöründen bağlanma: `10.0.2.2` yerine en kolayı
`adb reverse tcp:8080 tcp:8080` ve `adb reverse tcp:8090 tcp:8090` — böylece mobil `http://localhost:8080`'e,
Api'nin döndürdüğü `gkdUrl` (Mock HHS, `localhost:8090`) de emülatörde açılır. Dev'de HTTP için Android'de cleartext izni gerekir (sadece debug manifest'inde).

## 6. Mevcut backend API sözleşmesi (mobilin kullanacağı)

Base URL dev: `http://localhost:8080` (**`/api` ön eki yok**). Hatalar ProblemDetails; istemci `code` alanına göre dallanır.

**Kimlik**
| Uç | Gövde → Yanıt |
|---|---|
| `POST /auth/otp` | `{phone}` → `{challengeId, expiresAt}` |
| `POST /auth/register` | `{phone, challengeId, code, fullName, pin, deviceId, platform}` → token'lar |
| `POST /auth/login` | `{phone, pin, deviceId, platform, challengeId?, code?}` → token'lar; yeni cihazda kodsuz istek `403 device_verification_required` |
| `POST /auth/refresh` | `{refreshToken}` → yeni token'lar (eski refresh tekrar kullanılırsa oturum kapanır) |
| `POST /auth/logout` | JWT |
| `GET /me` | JWT → profil |

Hata kodları: `otp_invalid`, `otp_cooldown`, `otp_rate_limited`, `phone_already_registered`, `invalid_credentials`, `account_locked`, `device_verification_required`, `invalid_refresh_token`.

**Banka bağlama (JWT)**
| Uç | Açıklama |
|---|---|
| `GET /banks` | Bağlanabilir bankalar |
| `PUT /me/tckn` `{tckn}` | Bir kez; ilk banka bağlamadan önce |
| `POST /consents` `{hhsKod, gkdYontem?}` | → `201 {consentId, gkdUrl}`. `gkdYontem:"A"` = ayrık GKD (gkdUrl yok, kullanıcı banka uygulamasında onaylar) |
| `POST /consents/{id}/callback` | `{rizaNo, drmKod, yetKod?}` — deep link'ten gelen parametreler → durum `K`, ilk yükleme başlar |
| `GET /consents` / `GET /consents/{id}` | Bağlantılar; tekilde durum HHS'den tazelenir, ayrık GKD burada da tamamlanır. İlerleme: `lastSync {kind, status}` |
| `DELETE /consents/{id}` | Bağlantıyı kaldırır |

Hata kodları: `tckn_already_set`, `tckn_in_use`, `tckn_required`, `bank_not_found`, `consent_already_active`, `consent_not_found`, `consent_not_pending`, `drm_kod_invalid`, `consent_not_active`, `decoupled_not_supported`, `bank_error` (502).

**Veri (JWT)**: `GET /accounts` (aktif hesaplar, maskeli IBAN, son bakiye) · `GET /cards` (kredi kartında son ekstre).

**Henüz YOK** (mobilde sabit olarak tanımlı ama backend'de yazılmadı): işlem listesi, `/dashboard/*`, `/subscriptions`, `/alerts`, `/chat`, `/cards/{id}/…`, `/accounts/balances`. Bunlar §8'deki planla yazılacak.

## 7. Açık karar: LLM bu dönem eklenecek mi?

Henüz karar verilmedi. Plan:
- Analitik fonksiyonlar baştan **salt-okuma, JSON girdi/çıktılı servisler** olarak yazılır (`docs/backend-fonksiyon-listesi.md`'deki adlar ve imzalarla). Mobil bunları REST ile kullanır; LLM eklenirse aynı fonksiyonlar tool olur — ek mimari iş yok.
- **⚖ 5 Ocak 2027 karar noktası:** Hafta 1–5 tamamsa LLM'in *minimum sürümü* eklenir (≈1 kişi-hafta): Gemini function calling + mevcut ~10 tool + basit PII maskeleme + cevaptaki rakamların sadece tool çıktısından gelmesi (`validate_llm_numbers`). Ollama karşılaştırması ve 50–100 soruluk değerlendirme seti bahar dönemine.
- Tamamlanmadıysa LLM bahara ertelenir; sohbet ekranı "yakında" olarak kalır.

## 8. Kapsam (Ocak ortasına kadar)

PDF'deki numaralarla:
- **Girer:** #1 mali tablo · #2 gelecek ödemeler/taksit takvimi · #3 harcama dağılımı · #4 abonelikler · #5 kart önerisi · #6 son ödeme + ödeme planı · #7 nakit akışı tahmini · #8 günlük limit · #9 masraf simülasyonu (**form tabanlı**) · #10 KMH kurtarıcı · #11 banka masrafları · #12 otomatik senkron (✅ bitti) · #13 sabah brifingi (sadeleştirilmiş: sadece push metni)
- **Opsiyonel:** #15 LLM sohbet (bkz. §7)
- **Bahara kalır:** #14 kazanç sayacı, ana ekran widget'ı, F2 (enflasyon, sağlık skoru, aylık karne), `simulate_goal`, `detect_idle_cash`, `detect_duplicate_charges`
- **Kayma olursa kesilecek sıra:** LLM → #11 → #10 → #9. Çekirdek #1–#8 korunur.

## 9. Durum özeti

| Bileşen | Durum | Not |
|---|---|---|
| Faz 0 – Dokümanlar | ✅ | |
| Faz 1 – Mock HHS | ✅ | 36 test |
| Faz 2 – .NET backend | ✅ | Auth, rıza, senkron, olaylar, E2E, CI |
| Faz 2 – Mobil | 🟡 | Hafta 1–5'in karara bağlı olmayan tüm ekranları bitti (97 test, CI'da). Kalan: Android/iOS platform klasörleri (⚖ #2), FCM (⚖ #5), sohbet (§7) |
| Faz 3 – Zenginleştirme (ai-service) | ⬜ | Başlanmadı |
| Faz 4 – Analitik + kural motoru | 🟡 | §12 uçları + taksit/tekrarlayan ödeme/uyarı motorları yazıldı (120 birim test geçiyor); entegrasyon testleri Docker bekliyor, commit yok. Kategorizasyon yok (⚖ #3) |
| Faz 5 – LLM | ⏸ | 5 Ocak kararı |
| Faz 6 – Bildirimler | ⬜ | |
| Ara demo + rapor | ⬜ | Hedef: Ocak ortası |

## 10. Bilinen sorunlar ve borçlar

**Mobil (`mobile/`)**
- [ ] **Android/iOS platform klasörleri yok** (sadece `web/`). `flutter create --platforms=android,ios --org <org> .` ile oluşturulmalı. ⚖ Karar gerekli: paket adı / org (ör. `com.fincopilot`). Oluşturulunca biyometri için: Android `MainActivity` → `FlutterFragmentActivity` + `USE_BIOMETRIC` izni; iOS `Info.plist` → `NSFaceIDUsageDescription`. (Bunlar yoksa biyometri sessizce "yok" sayılır, PIN'e düşülür.)
- [x] `lib/core/constants/api_constants.dart` backend'le uyuşmuyor: `baseUrl` `http://10.0.2.2:5000/api` → `http://localhost:8080` (adb reverse ile) ve `--dart-define=API_BASE_URL=...` ile değiştirilebilir olmalı; `/auth/verify-otp` diye uç yok (doğrusu `/auth/otp` + `register`/`login`); var olmayan uçlar (bkz. §6) kaldırılmalı veya ilgili özellik yazılınca eklenmeli.
- [x] `flutter analyze` 25 info veriyor (`withOpacity` deprecated, `sort_constructors_first`); CI'a eklemeden önce temizlenmeli ya da `--no-fatal-infos` kullanılmalı. — `dart fix` ile temizlendi, "No issues found".
- [x] `pin_screen.dart`: PIN cihazda düz metin saklanıyor ve kilit açma lokal karşılaştırma. **Yanlış** — PIN backend'e gider (`register`/`login`), cihazda PIN tutulmaz. Cihazda sadece refresh token + `deviceId`; uygulama kilidi için biyometrik (`local_auth`) veya PIN ile `login`.
- [ ] Kilit ekranında her PIN girişi yeni bir `login` = yeni sunucu oturumu; eski oturum 30 gün açık kalıyor. Biyometriyle açılışta `login` yapılmıyor (mevcut oturum sürüyor), sorun sadece PIN yolunda kaldı. Çözüm seçenekleri: backend'e oturumu değiştirmeyen PIN doğrulama ucu ya da `login`'de aynı cihazın eski oturumunu kapatmak — ⚖ Burakhan.
- [ ] Kayıtta SMS kodu ancak `register` anında doğrulanıyor (ayrı doğrulama ucu yok); kod yanlışsa kullanıcı ad + PIN girdikten sonra öğreniyor ve OTP ekranına dönüyor. İstenirse backend'e `POST /auth/otp/verify` eklenebilir (⚖ Burakhan).
- [ ] Ekranlarda mock veri: ~~`bank_connect_screen.dart` (`_mockBanks`)~~ (backend'e bağlandı), `chat_screen.dart` (sahte cevap), ~~`home_screen.dart` (sabit kartlar)~~ (§12 taslağına bağlandı; günlük limit #8 ve ödeme takvimi #2 Hafta 4).
- [x] `deviceId` üretimi ve saklama yok (ilk açılışta UUID, secure storage).
- [ ] Deep link `fincopilot://gkd-donus` Android intent-filter / iOS URL scheme tanımı yok (platform klasörleri gelince). Dart tarafı hazır (`app_links` + router); eksik olan sadece manifest/Info.plist kaydı.
- [ ] Uygulama banka dönüşüyle soğuk açılırsa (tarayıcıdayken kapanmışsa) callback gönderilir ama ilerleme ekranı yerine kilit ekranına gidilir; sonuç Hesaplar sekmesinde görünür. Kilidi atlamamak için bilinçli.
- [x] CI'da Flutter adımı yok.

**Backend (`api/`)**
- [ ] `installments` tablosu senkronda doldurulmuyor; `card_transactions.installment_count` var. `extract_installments` yazılmalı (#2 ve #7 buna bağlı).
- [ ] İşlemler `category_id` / `merchant_id` / `recurring_item_id` boş geliyor — zenginleştirme (Hafta 1–2) dolduracak. Kategoriler `EnrichmentConfigurations.cs` içinde `HasData` ile seed'li (`docs/veritabani.md`).
- [ ] `docker-compose.yml` sadece SQL Server içeriyor; Api, Worker, Mock HHS, ai-service servisleri eklenmeli (demo ve Hetzner için).
- [ ] Açık konular (CLAUDE.md): Data Protection anahtarlarının üretimde ayrıca şifrelenmesi, gerçek SMS sağlayıcısı (şimdi `LoggingSmsSender`), logout sonrası access token 15 dk geçerli.

**Repo**
- [x] Kökteki `mimari.md`, `veritabani.md`, `yol-plani.md` eski kopyalar (biri ".NET 8" diyor) → silinmeli; tek kaynak `docs/`.
- [ ] ÖHVPS doğrulanacaklar: kök `README.md` §"Doğrulanması gerekenler" ve `mock-hhs/README.md` sonu (08/09 alan adları, `isller`, sayfalama başlıkları, kota kapsamı, ayrık GKD yetKod, olay gövdesi, v2.0.1 farkları).

## 11. Haftalık plan ve görev takibi

Sahip: **B** = Burakhan, **M** = Memo. İşaretler: `[x]` bitti ve testli · `[~]` kodu yazıldı, entegrasyon testi/commit bekliyor · `[ ]` yapılmadı. Bir görev başlamadan önce gereken uç sözleşmesi (yol + JSON şekli) iki taraf arasında yazılı olarak (bu dosyada §12'ye) netleşir; mobil, backend hazır olana kadar aynı şekilde mock'la çalışır.

### Hafta 1 · 2–8 Aralık
- [ ] **M** Android/iOS platform klasörleri (⚖ org adı), cleartext debug izni, `fincopilot://gkd-donus` deep link tanımı
- [x] **M** `api_constants` düzeltmesi + `--dart-define` base URL; Dio `AuthInterceptor`: access token ekleme, 401'de `/auth/refresh` + tek tekrar, refresh başarısızsa çıkış — paralel 401'ler tek refresh paylaşır; `ApiException.code` ProblemDetails'ten okunur; 7 birim testi (`test/core/api/auth_interceptor_test.dart`)
- [x] **M** `deviceId` üretimi; onboarding akışı: telefon → `POST /auth/otp` → kod → (yeni kullanıcı) ad + PIN → `register` / (kayıtlı) `login`; `device_verification_required` dalı; ProblemDetails `code` → kullanıcı mesajı eşlemesi — backend kayıtlı/kayıtsız ayrımını sızdırmadığı için girişte "Giriş Yap" / "Hesap Oluştur" seçimi var; kayıtlı cihazda giriş SMS'siz (sadece PIN). Sahte backend'le birim + widget testleri var; **gerçek backend'le henüz denenmedi**
- [x] **M** Lokal PIN saklamayı kaldır; kilit ekranı = biyometrik veya PIN ile `login` — girişten sonra biyometri bir kez öneriliyor; açıksa kilit ekranı önce biyometri (login'siz), başarısızsa PIN ile `login`; hesap değişince tercih sıfırlanıyor. Cihazda denenmedi (platform klasörü + Android/iOS ayarı gerekiyor, bkz. §10)
- [x] **M** CI'a Flutter işi: `flutter pub get`, `dart run build_runner build`, `flutter analyze`, `flutter test` — matris: Flutter 3.35.x (pubspec alt sınırı) ve stable
- [x] **M** Kökteki eski doküman kopyalarını sil
- [ ] **B** `ai-service` iskeleti (FastAPI, Dockerfile, pytest, CI'a ekle); .NET ↔ ai-service iletişimi ⚖ (HTTP çağrısı mı, Worker'dan toplu iş mi)
- [ ] **B** Kategorizasyon katman 1–3: islAmc/islTur → regex temizliği → merchant sözlüğü + fuzzy match → keyword kuralları; senkron sonrası işlemlere `category_id`/`merchant_id` yazılması

### Hafta 2 · 9–15 Aralık
- [x] **M** Banka bağlama: `GET /banks` → (gerekirse) TCKN ekranı `PUT /me/tckn` → `POST /consents` → `gkdUrl`'yi tarayıcıda aç → `app_links` ile `fincopilot://gkd-donus?...` yakala → `POST /consents/{id}/callback` — TCKN `tckn_required` gelince soruluyor; dönüş hem `app_links` hem router'dan gelebildiği için `drmKod` başına tek callback. Sahte backend'le testli; **cihazda denenmedi** (deep link platform kaydı ⚖ org adını bekliyor)
- [x] **M** Ayrık GKD seçeneği + bekleme ekranı (`GET /consents/{id}` poll, `lastSync` ilerlemesi) — 3 sn'de bir; aşamalar: onay bekleniyor → veriler geliyor → hazır / gecikmeli / kurulamadı (iptal nedeniyle)
- [x] **M** Bağlantılar ekranı: `GET /consents`, bağlantı kaldırma (`DELETE`) — şimdilik Hesaplar sekmesinde; hesap/kart listesi Hafta 3'te üstüne eklenecek
- [ ] **B** ML katmanı: TF-IDF + LogisticRegression; 500–1.000 elle etiketli işlem açıklamasından test seti; doğruluk/F1 raporu (ara rapor metriği)
- [~] **B** `detect_recurring_items` (abonelik, kira, aidat, maaş) → `recurring_items` — Memo yazdı (kural katmanı: islAmc + periyot/tutar örüntüsü), entegrasyon testi bekliyor
- [~] **B** `extract_installments` → `installments` — Memo yazdı, entegrasyon testi bekliyor
- [~] **B** İşlem listesi ucu (sayfalı, filtreli: hesap/kart, tarih, kategori) + kategori düzeltme ucu (kullanıcı geri bildirimi) — Memo yazdı (cursor sayfalama), entegrasyon testi bekliyor

### Hafta 3 · 16–22 Aralık
- [~] **B** #1 `get_financial_overview`, `get_account_balances`, `get_debt_summary` — `overview` Memo yazdı; `get_account_balances` = mevcut `GET /accounts`; `get_debt_summary` ayrı uç yok
- [~] **B** #2 `get_future_obligations`, `get_installment_schedule` — `obligations` Memo yazdı; 12 aylık taksit takvimi ucu yok
- [~] **B** #3 `get_spending_breakdown`, `get_spending`, `compare_periods` — `spending` (kategori) Memo yazdı; diğer ikisi yok
- [x] **M** Hesaplar/kartlar ekranı (`GET /accounts`, `GET /cards`, son senkron zamanı) — Hesaplar sekmesi: hesaplar (bakiye, bakiye zamanı, kullanılabilir KMH, eksi bakiye kırmızı), kartlar (kredi kartında dönem borcu, asgari, son ödeme + kalan gün, limit doluluğu), banka bağlantıları (son güncelleme). Toplam/özet hesaplanmıyor — #1 `get_financial_overview`'den gelecek. Sahte backend'le testli
- [x] **M** İşlem listesi (sonsuz kaydırma, filtre, kategori düzeltme) — **§12 TASLAK sözleşmeye göre**, sahte backend'le testli. Yeni "İşlemler" sekmesi: arama (400 ms gecikmeli), dönem/kategori/hesap-kart filtresi, güne göre gruplama, cursor ile sayfalama, ayrıntı + kategori düzeltme ("bu işyerinin hepsine uygula"). Hesap/karta dokununca o kaynağın işlemleri açılır. Backend ucu yokken "yakında" gösterir
- [x] **M** Ana ekran iskeleti: mali tablo kartı (#1) — **§12 TASLAK** `GET /dashboard/overview`: net durum, toplam nakit, kart borcu, KMH, kullanılabilir limit; altında son 5 işlem. Banka yoksa sadece "Banka bağla". Sabit "₺ --" kartları kaldırıldı

### Hafta 4 · 23–29 Aralık
- [~] **B** #5 `get_card_cycles`, `recommend_card` · #6 `plan_card_payment` — Memo yazdı, entegrasyon testi bekliyor
- [~] **B** #7 `forecast_cashflow` (çekirdek motor — birim testleri kapsamlı olmalı) · #8 `get_safe_to_spend` — Memo yazdı (`CashflowMath` birim testli), entegrasyon testi bekliyor
- [x] **M** Dashboard: harcama dağılımı grafiği (#3, `fl_chart` ⚖), ödeme takvimi (#2), günlük limit (#8), kart döngüleri (#5/#6) — hepsi **§12 taslak** uçlara göre, uç yokken "yakında". Ana ekran: #8 günlük limit, araç kısayolları, #1 mali tablo, #2 önümüzdeki 30 günün ödemeleri, #3 bu ayın dağılımı, son işlemler. #3 **paketsiz yatay çubuklarla** (dokununca o kategorinin bu ayki işlemleri); grafik paketi seçilirse halka grafiğe çevrilir. #5/#6 "Kart Ödemeleri" ekranı: son ödeme sayacı, borç/asgari/kalan limit, ödeme planı (tarih, tutar, kaynak hesap, bakiye yetmezliği, "sadece asgari" faizi)

### Hafta 5 · 30 Aralık – 5 Ocak
- [~] **B** #4 `list_subscriptions` · #9 `simulate_new_expense` · #10 `detect_kmh_usage` · #11 `get_bank_fees` — #4, #9 Memo yazdı; #10 sadece KMH uyarısı (faiz hesabı yok); #11 yok
- [~] **B** `evaluate_alert_rules` + `alerts` uçları + FCM gönderimi (⚖ Firebase projesi kimde) — kurallar + uçlar Memo yazdı; FCM ⚖ #5
- [ ] **M** Abonelik ekranı (onay/ret), kart önerisi ekranı, simülasyon formu, bildirim listesi + FCM token kaydı — **FCM token kaydı hariç hepsi bitti** (§12 taslaklarına göre, uç yokken "yakında"): abonelikler (onay bekleyen/onaylı, aylık toplam, fiyat artışı), "Hangi kartla ödesem?" (#5), masraf simülasyonu formu (#9: tek sefer/aylık/taksitli), bildirim listesi + zilde okunmamış rozeti. FCM ⚖ #5 Firebase projesini bekliyor
- [ ] **B+M** ⚖ **LLM kararı** (bkz. §7)

### Hafta 6 · 6–12 Ocak
- LLM **evet** ise:
  - [ ] **B** Gemini function calling, tool tanımları (mevcut fonksiyonlar), `mask_pii`, `validate_llm_numbers`, `POST /chat`
  - [ ] **M** Sohbet ekranını `/chat`'e bağla (yükleniyor durumu, hata, örnek sorular)
- LLM **hayır** ise:
  - [ ] **B** #13 `build_daily_brief` (08:00 push), `build_payday_plan`
  - [ ] **M** UI cilası, boş/hata/yükleniyor durumları
- [ ] **B** `docker-compose.yml`'e Api, Worker, Mock HHS, ai-service

### Hafta 7 · 13–19 Ocak
- [ ] **B+M** Hata düzeltme, demo verisi (3 persona ile uçtan uca senaryo)
- [ ] **B+M** Ara rapor: mimari, kategorizasyon metrikleri, ekran görüntüleri
- [ ] **M** Demo videosu / sunum

## 12. Uç sözleşmeleri (yeni uçlar netleştikçe buraya)

Format: `METOT /yol` — sorgu parametreleri — yanıt JSON örneği — sorumlu — durum.
Fonksiyon adları ve alanlar `docs/backend-fonksiyon-listesi.md` ile tutarlı olmalı. Tutarlar string değil **decimal/number** mı olacak ⚖ (ÖHVPS'te string; kendi API'mizde karar verilmeli).

**Öneri (⚖ Burakhan) — `GET /banks` yanıtına `supportsDecoupled` eklensin.** `BankDto` şu an `{hhsKod, name, logoUrl}`; `banks.supports_decoupled` sütunu var ama dönmüyor. Mobil "Banka uygulaması (ayrık GKD)" seçeneğini her bankada gösteriyor; desteklemeyen bankada `decoupled_not_supported` hatası mesajla gösteriliyor. Alan eklenirse seçenek sadece destekleyen bankalarda çıkar.

**Öneri (⚖ Burakhan) — `GET /cards` `lastStatement` içine `currency` eklensin.** `card_statements.currency` sütunu var ama `StatementDto` döndürmüyor; mobil ekstre tutarlarını şimdilik TL gösteriyor. Döviz kartı/ekstresi gelirse yanlış sembol çıkar.

### TASLAK — Burakhan onayı bekliyor (mobil bu şekle göre hazır; backend bu şekilde yazıldı, commit bekliyor)

Memo (Claude) tarafından şemaya (`transactions`, `card_transactions`, `categories`) ve fonksiyon listesine göre önerildi. Alan adı / yapı değişirse mobilde sadece `features/transactions/domain` ve `data` dosyaları değişir. Backend'de uç yokken mobil 404'ü "yakında" olarak gösterir.

**`GET /transactions`** — hesap ve kart hareketleri tek listede, en yeni önce — B (Hafta 2) — ⬜
- Sorgu: `source` (`account`|`card`, ops.), `sourceId` (guid, ops.; `source` ile birlikte), `from`, `to` (`yyyy-MM-dd`, ops., kapalı aralık), `categoryId` (int, ops.), `q` (açıklama/işyeri araması, ops.), `cursor` (ops.), `limit` (vars. 50, en çok 100)
- Sayfalama **cursor** ile (keyset: `occurredAt desc, id desc`): senkron yeni işlem ekledikçe sayfa numarası kayar, tekrar/atlama olur. Mobil `cursor`'ı opak kabul eder.
```json
{
  "items": [{
    "id": "guid", "source": "card", "sourceId": "guid",
    "bankName": "Anadolu Bank", "sourceName": "Bonus Kart •••• 4321",
    "occurredAt": "2026-12-01T14:05:00+03:00",
    "amount": 125.40, "currency": "TRY",
    "direction": "out",
    "description": "MIGROS 4521 KADIKOY", "merchantName": "Migros",
    "category": { "id": 1, "slug": "market", "name": "Market" },
    "categorySource": "rule",
    "installmentCount": 3
  }],
  "nextCursor": "opak-dize-veya-null"
}
```
- `amount` her zaman pozitif; yön `direction`: `out` (hesapta B borç / kartta B harcama) · `in` (A). `category` henüz atanmadıysa `null`. `categorySource`: `rule` | `ml` | `user` | `null`. `installmentCount` sadece kartta ve >1 ise.

**`GET /categories`** — B — ⬜ · `[{ "id": 1, "slug": "market", "name": "Market", "isIncome": false }]` (seed sırasıyla)

**`PUT /transactions/{id}/category`** — kullanıcı düzeltmesi — B — ⬜
- Gövde: `{ "categoryId": 2, "applyToMerchant": true }` → güncel işlem (yukarıdaki öğe şekli), `categorySource: "user"`. `applyToMerchant`: aynı işyerinin geçmiş + gelecek işlemleri de bu kategoriye (ML için etiket).
- Hatalar: `transaction_not_found` (404), `category_not_found` (400).

**`GET /dashboard/overview`** — #1 `get_financial_overview` — B (Hafta 3) — ⬜
```json
{
  "asOf": "2026-12-03T09:30:00+03:00", "currency": "TRY",
  "totalCash": 12345.67, "cardDebt": 8420.50, "overdraftUsed": 250.00,
  "availableCredit": 11580.00, "netWorth": 3675.17,
  "excludedCurrencies": ["USD"]
}
```
- `netWorth = totalCash − cardDebt − overdraftUsed` (backend hesaplar). Döviz hesapları ⚖: kurla çevrilsin mi, hariç mi? Taslakta hariç ve `excludedCurrencies` ile bildiriliyor.

**`GET /dashboard/safe-to-spend`** — #8 `get_safe_to_spend` (`forecast_cashflow` çıktısından) — B (Hafta 4) — ⬜
```json
{
  "date": "2026-12-03", "currency": "TRY",
  "dailyLimit": 450.00, "spentToday": 120.50, "remainingToday": 329.50,
  "until": "2026-12-15", "untilReason": "payday", "daysLeft": 12,
  "status": "ok",
  "projectedNegativeDate": null
}
```
- `until`: bir sonraki maaş günü (`recurring_items` gelir / `user_settings`); bilinmiyorsa ay sonu ve `untilReason: "month_end"`.
- `remainingToday = dailyLimit − spentToday` (aşılmışsa negatif). `spentToday`: bugünkü `out` işlemler (transfer hariç ⚖).
- `status`: `ok` | `tight` (limit düşük/aşılıyor) | `negative` (maaş gününe kadar bakiye yetmiyor; `dailyLimit` 0, `projectedNegativeDate` dolu). Eşikler backend'de (kural motoru).

**`GET /dashboard/obligations?days=30`** — #2 `get_future_obligations` — B (Hafta 3) — ⬜
```json
{ "currency": "TRY", "days": 30, "total": 9070.49,
  "items": [
    { "date": "2026-12-05", "type": "card_payment", "title": "Bonus Kart son ödeme", "amount": 8420.50 },
    { "date": "2026-12-12", "type": "subscription", "title": "Netflix", "amount": 229.99 },
    { "date": "2026-12-15", "type": "installment", "title": "Bonus Kart · Telefon 3/12", "amount": 420.00 } ] }
```
- `type`: `card_payment` | `installment` | `subscription` | `rent` | `bill` | `loan` | `other`. Tarihe göre artan. Kart ödemesinde tutar dönem borcu (asgari değil).

**`GET /dashboard/spending?period=this_month`** — #3 `get_spending_breakdown` (group_by=category) — B (Hafta 3) — ⬜
```json
{ "currency": "TRY", "from": "2026-12-01", "to": "2026-12-31", "total": 9876.50,
  "groups": [
    { "categoryId": 1, "slug": "market", "name": "Market", "amount": 3200.10, "percent": 32.4, "count": 18 },
    { "categoryId": null, "slug": null, "name": "Kategorisiz", "amount": 120.00, "percent": 1.2, "count": 2 } ] }
```
- `period`: `this_month` | `last_month`. Sadece `out` işlemler; tutara göre azalan. Transferler hariç ⚖.

**`GET /cards/cycles`** — #5 `get_card_cycles` + #6 `plan_card_payment` — B (Hafta 4) — ⬜
```json
[{ "cardId": "guid", "cardName": "Bonus Kart", "bankName": "Anadolu Bank", "lastDigits": "4321",
   "statementDate": "2026-11-25", "dueDate": "2026-12-05", "daysLeft": 2,
   "nextStatementDate": "2026-12-25", "periodDebt": 8420.50, "minPayment": 2526.15, "availableLimit": 11580.00,
   "paymentPlan": { "payOn": "2026-12-04", "amount": 8420.50, "fromAccountName": "Maaş Hesabı",
                    "minimumOnlyInterest": 312.40, "sufficientBalance": true } }]
```
- Sadece kredi kartları, `daysLeft`'e göre artan. `paymentPlan` borç yoksa `null`. `minimumOnlyInterest`: sadece asgari ödenirse tahmini faiz (TCMB azami akdi faiz, `user_settings` ile değişebilir).

**`GET /cards/recommendation?amount=1500`** — #5 `recommend_card` (bugünkü harcama) — B (Hafta 4) — ⬜
```json
{ "currency": "TRY",
  "best": { "cardId": "guid", "cardName": "Bonus Kart", "bankName": "Anadolu Bank", "lastDigits": "4321",
            "interestFreeDays": 41, "paymentDate": "2027-01-14", "limitSufficient": true },
  "reason": "Kesim 25 Aralık'ta; bugünkü harcamanın ödemesi 14 Ocak'ta.",
  "alternatives": [ { "...": "aynı kart şekli" } ] }
```
- Limiti yetmeyen kart `best` olamaz; hiçbiri yetmiyorsa `best: null`. `reason` şablon metin (LLM değil).

**`GET /subscriptions`** · **`PUT /subscriptions/{id}`** — #4 `list_subscriptions` — B (Hafta 5) — ⬜
```json
{ "currency": "TRY", "monthlyTotal": 649.97,
  "items": [{ "id": "guid", "name": "Netflix", "amount": 229.99, "periodDays": 30,
              "nextChargeDate": "2026-12-12", "status": "suggested",
              "priceIncrease": { "from": 189.99, "to": 229.99 } }] }
```
- `status`: `suggested` (tespit edildi, onay bekliyor) | `confirmed` | `rejected` (listede dönmez). `monthlyTotal` sadece `confirmed`. PUT gövdesi `{ "status": "confirmed" | "rejected" }` → güncel öğe.

**`POST /simulations/expense`** — #9 `simulate_new_expense` (form tabanlı) — B (Hafta 5) — ⬜
- Gövde: `{ "amount": 6000, "frequency": "installment", "installments": 6, "startDate": "2026-12-10" }`; `frequency`: `once` | `monthly` | `installment`.
```json
{ "currency": "TRY", "monthlyImpact": 1000.00,
  "currentDailyLimit": 450.00, "newDailyLimit": 380.00,
  "goesNegative": false, "negativeDate": null, "riskyMonths": ["2027-01"] }
```

**`GET /alerts`** · **`POST /alerts/{id}/read`** — `evaluate_alert_rules` çıktısı — B (Hafta 5) — ⬜
```json
{ "unreadCount": 2,
  "items": [{ "id": "guid", "type": "card_due", "severity": "warning", "title": "Bonus Kart son ödeme 2 gün sonra",
              "body": "Dönem borcu 8.420,50 ₺", "createdAt": "2026-12-03T08:00:00+03:00", "readAt": null }] }
```
- En yeni 50; `severity`: `info` | `warning` | `critical`. FCM token kaydı ucu Firebase kararına (⚖ #5) bağlı, taslakta yok.

## 13. Bekleyen kararlar (⚖)

| # | Konu | Seçenekler | Kim |
|---|---|---|---|
| 1 | LLM bu dönem | Evet (minimum) / bahara | 5 Ocak, ekip |
| 2 | Mobil paket adı / org | `com.fincopilot.app` vb. | Burakhan |
| 3 | .NET ↔ ai-service | Senkron HTTP / Worker'dan toplu iş / kuyruk | Burakhan |
| 4 | Grafik paketi | `fl_chart` / `syncfusion_flutter_charts` (lisans) | Burakhan |
| 5 | Firebase projesi | Kimin hesabında, `google-services.json` repoya girecek mi | Burakhan |
| 6 | API'de tutar tipi | number / string (şu an: number) | Burakhan |
| 7 | §12 sözleşmeleri | Olduğu gibi / değişiklik | Burakhan |
| 8 | Faiz oranları kaynağı | Config'te TCMB azami (kim doğrular) / sadece kullanıcı girer (şu an: ikisi de boş → faiz tahmini 0) | Burakhan |
| 9 | Döviz hesapları | Kurla TL'ye çevir / hariç tut (şu an: hariç, `excludedCurrencies`) | Burakhan |
| 10 | Kendi hesaplar arası transfer | IBAN eşleştirerek ayıkla / harcama say (şu an: sayılıyor) | Burakhan |
| 11 | Taksitli alışveriş harcamada | Alındığı ay tam tutar / ay ay taksit (şu an: tam tutar) | Burakhan |
| 12 | Günlük limit "dar" eşiği | Oran (şu an %20) | Burakhan |

## 14. Güncelleme günlüğü

| Tarih | Kim | Değişiklik |
|---|---|---|
| 02.12.2026 | Memo (Claude) | Dosya oluşturuldu: repo durumu incelendi, Ocak ortasına sıkıştırılmış 7 haftalık plan, LLM karar noktası, bilinen sorunlar |
| 02.12.2026 | Memo (Claude) | Mobil: `api_constants` backend'e hizalandı (`API_BASE_URL` dart-define), `AuthInterceptor` yeniden yazıldı (tek refresh, tek tekrar, oturum bitince girişe dönüş), `ApiException.code`; 8 test geçiyor |
| 02.12.2026 | Memo (Claude) | Mobil: kayıt/giriş akışı backend'e bağlandı (`AuthRepository`, `AuthFlow`, ad ekranı, PIN modları create/login/unlock), `deviceId`, lokal PIN kaldırıldı, hata kodu → Türkçe mesaj. `pin_code_fields` çift dispose ve hata mesajının anında silinmesi düzeltildi. 35 test geçiyor; gerçek backend'le denenmedi (makinede Docker yok) |
| 02.12.2026 | Memo (Claude) | Burakhan'ın 21.10 commit'i (`b83a0d5`, Flutter 3.35 paket sürümleri) üzerine rebase. Tek fark: `intl: 0.20.2` → `^0.20.2` — Flutter 3.47 `flutter_localizations` 0.20.3 istiyor, sabit sürümle `pub get` çözülmüyordu; 3.35'te yine 0.20.2 seçilir. Toplam 38 test geçiyor |
| 03.12.2026 | Memo (Claude) | Hafta 1 mobil kapanışı: biyometrik kilit (`BiometricAuth`, `enterApp`), CI'a Flutter işi (3.35.x + stable), `dart fix` ile analiz temizliği, kökteki eski doküman kopyaları silindi. 45 test geçiyor. Hafta 1'de M için sadece platform klasörleri (⚖ org adı) kaldı |
| 03.12.2026 | Memo (Claude) | Hafta 2 mobil: banka bağlama (banka listesi, TCKN, Y/A yöntemi, GKD dönüşü `fincopilot://gkd-donus`, ilerleme ekranı, bağlantı listesi + kaldırma). Deep link sabiti `callback` → `gkd-donus` düzeltildi. 60 test geçiyor; cihazda denenmedi. §12'ye `supportsDecoupled` önerisi |
| 03.12.2026 | Memo (Claude) | Hafta 3 mobil: Hesaplar sekmesi — hesaplar (bakiye, KMH), kartlar (son ekstre, son ödeme), bağlantılar. 68 test geçiyor. §12'ye `StatementDto.currency` önerisi |
| 03.12.2026 | Memo (Claude) | Hafta 3 mobil tamam: işlem listesi + kategori düzeltme ve ana ekran mali tablo kartı, §12'deki **taslak** sözleşmeye göre (`/transactions`, `/categories`, `PUT /transactions/{id}/category`, `/dashboard/overview` — ⚖ Burakhan onayı). Uçlar yokken uygulama "yakında" gösterir. 81 test geçiyor |
| 03.12.2026 | Memo (Claude) | Hafta 4 mobil: #8 günlük harcama limiti kartı (ana ekran), §12'ye `GET /dashboard/safe-to-spend` taslağı. 86 test geçiyor |
| 03.12.2026 | Memo (Claude) | Hafta 4–5 mobil: #2 ödemeler, #3 harcama dağılımı (paketsiz çubuk), #5/#6 kart ödemeleri + plan, #5 kart önerisi, #4 abonelikler, #9 simülasyon, bildirimler — hepsi §12 **taslak** uçlara göre, uç yokken "yakında". 97 test geçiyor. Kalan mobil işler karara bağlı: platform klasörleri (⚖ #2), FCM (⚖ #5), sohbet (§7 LLM kararı) |
| 03.12.2026 | Memo (Claude) | Backend: §12'deki tüm uçlar (işlemler, kategoriler, mali tablo, günlük limit, ödemeler, harcama dağılımı, nakit akışı, kart döngüsü/önerisi, simülasyon, abonelikler, uyarılar) + senkron sonrası motorlar (taksit, tekrarlayan ödeme, uyarı kuralları). 120 birim test geçiyor; 18 entegrasyon testi Docker bekliyor; **commit yok**. Başa "Burakhan için özet" (§0), §13'e 6 yeni karar |
