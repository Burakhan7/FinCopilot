# FinCopilot – Yol Planı (v1)

Varsayımlar: Ekim 2026 – Haziran 2027, bitirme teslimi Haziran 2027. Güz dönemi sonunda (Ocak) ara rapor ve demo var. Okul takvimine göre tarihler kaydırılır.

## Teknoloji önerisi
| Katman | Teknoloji |
|---|---|
| Mobil | Flutter + Riverpod |
| Ana API | .NET 10 LTS, Clean Architecture, CQRS/MediatR 12, EF Core 10 |
| Veri / AI servisi | Python FastAPI (kategorizasyon, tahmin, LLM orkestrasyonu) |
| Mock HHS | FastAPI (ÖHVPS v2.0.0 şemalarına birebir) |
| Veritabanı | Microsoft SQL Server 2022 |
| Arka plan işleri | Hangfire (.NET) |
| Bildirim | Firebase FCM |
| Yapay zekâ | Tamamen yerel: kategorizasyon modeli + ayrı sohbet modeli (tool çağırabilen yerel LLM) |
| Dağıtım | Docker Compose, Hetzner VPS, GitHub Actions |

## Alınan kararlar
| Konu | Karar | Tarih |
|---|---|---|
| Veritabanı | Microsoft SQL Server 2022 | 14.10.2026 |
| Mock HHS | Python FastAPI | 14.10.2026 |
| Arka plan işleri | Hangfire (SQL Server deposu) | 14.10.2026 |
| Ana LLM | ~~Gemini (karşılaştırma için yerel model Ollama)~~ → 14.12.2026'da kaldırıldı | 14.10.2026 |
| Flutter state management | Riverpod | 14.10.2026 |
| .NET sürümü | .NET 10 LTS (.NET 8 desteği 10.11.2026'da bitiyor) | 18.10.2026 |
| Mediator | MediatR 12.5.0 (son Apache-2.0 sürüm; 13+ ticari) | 18.10.2026 |
| Kullanıcı girişi | Kendi sistemimiz: telefon + SMS kodu + PIN + JWT | 18.10.2026 |
| Hassas veri şifreleme | ASP.NET Data Protection, anahtarlar SQL Server'da | 18.10.2026 |
| Mapping | Elle (kütüphane yok) | 18.10.2026 |
| Doğrulama | FluentValidation (MediatR pipeline) | 18.10.2026 |
| Test | xUnit + Testcontainers (SQL Server 2022) | 18.10.2026 |
| Geliştirme DB | Docker'da SQL Server 2022 (`docker-compose.yml`) | 18.10.2026 |
| PIN hash | ASP.NET PasswordHasher (PBKDF2) | 18.10.2026 |
| JWT | HS256, access 15 dk, refresh 30 gün (DB'de, rotation + tekrar kullanım tespiti) | 18.10.2026 |
| TCKN alma anı | İlk banka bağlamada (kayıtta değil) | 18.10.2026 |
| Yeni cihaz girişi | SMS + PIN; kayıtlı cihazda sadece PIN | 18.10.2026 |
| TCKN arama özeti | HMAC-SHA256, anahtar config'te (`Security__TcknHashKey`) | 18.10.2026 |
| HHS HTTP dayanıklılığı | Microsoft.Extensions.Http.Resilience; retry sadece GET | 18.10.2026 |
| Banka listesi | `Hhs:Banks` yapılandırması → açılışta `banks` tablosuna | 18.10.2026 |
| Ayrık GKD | Olay dinleme ile birlikte (Faz 2, 5. adım) | 18.10.2026 |
| İlk yükleme | Hangfire işi; Api kuyruğa atar, Worker yürütür | 18.10.2026 |
| Zamanlı senkron | Günde 4 sabit saat: 00/06/12/18 (TR) | 18.10.2026 |
| Senkron hataları | Sınıflandırılmış: ağ/5xx → 3 deneme; 401 → token yenile + 1 tekrar; kota/iptal/4xx → tekrar yok | 18.10.2026 |
| BAKIYE olayı | Sadece o hesabın bakiyesi (`/hesaplar/{ref}/bakiye`, ayrı kota); işlemler zamanlı senkronda | 18.10.2026 |
| Olay ucu güvenliği | Anonim + yosKod/hhsKod doğrulaması; içerik güvenilmez, veri HHS'den okunur (gerçekte JWS) | 18.10.2026 |
| Olay aboneliği | Worker açılışında + her gün 02:00 | 18.10.2026 |
| Rıza süre dolumu | Her gün 03:00: dolanlar S; 7 gün kala `consent_expiring` uyarısı | 18.10.2026 |
| Uçtan uca test | xUnit + Testcontainers (Mock HHS container), varsayılan test çalıştırmasında | 18.10.2026 |
| CI | GitHub Actions: push/PR'da Mock HHS pytest + .NET build ve testler | 18.10.2026 |
| Yapay zekâ | Tamamen yerel, bulut LLM yok. İki ayrı parça: kategorizasyon modeli (BERTurk uncased) ve sohbet modeli (İP6'da ölçümle seçilecek) | 14.12.2026 |

Not: Teknoloji ve mimari kararları Burakhan verir; yeni bir karar gerektiğinde seçenekler sunulur.

## Fazlar
| Faz | Tarih | Odak | Çıktı / Kilometre taşı |
|---|---|---|---|
| 0. Hazırlık | 14–31 Eki | Kapsamı dondurma, öneri formu, mimari, DB şeması, repo, CI | Hoca onayı, mimari diyagram, ER diyagramı, boş ama çalışan repo |
| 1. Mock HHS + sentetik veri | Kasım | Rıza, sahte banka GKD sayfası, token, hesap/bakiye/işlem/kart/kart-detay/kart-hareketleri, olay bildirimi; 3 banka × 3 persona × 12 ay veri üretici | Swagger'dan uçtan uca rıza → token → veri çekme |
| 2. Çekirdek backend + mobil iskelet | Aralık | Kullanıcı kaydı (SMS OTP, PIN/biyometrik), rıza modülü (durum makinesi), senkronizasyon (backfill, zamanlı, olay), Flutter: onboarding + banka bağla akışı | Telefonda "Banka bağla → bankada onay → hesaplar geldi" |
| 3. Zenginleştirme + ara demo | Ocak | Mağaza normalizasyonu, kategorizasyon (islAmc → Regex → ML), tekrar eden kalem tespiti + onay ekranı | **Güz ara raporu ve demo**, kategorizasyon doğruluk metriği |
| 4. Analitik + kural motoru | Şubat | Mali tablo, harcama dağılımı, kart döngüleri, kart önerisi, ödeme planı, nakit akışı tahmini, günlük limit, masraf simülasyonu; Flutter dashboard | Ana ekran tam çalışır, kural motoru birim testleri |
| 5. LLM katmanı | Mart | Tool tanımları, function calling, PII maskeleme, rakam doğrulama, 50–100 soruluk değerlendirme seti, yerel modellerin karşılaştırması | Sohbet ekranı, doğruluk/halüsinasyon/gecikme tablosu |
| 6. Bildirim + para kazandıranlar | Nisan | Uyarı kuralları, sabah brifingi, maaş günü planı, KMH kurtarıcı, masraf avcısı, kazanç sayacı, widget | Uygulama "proaktif" hale gelir |
| 7. Test + cilalama | Mayıs | Entegrasyon ve yük testleri, güvenlik kontrolleri, UI cilası, zaman kalırsa F2 özellikleri | Özellik dondurma (feature freeze) |
| 8. Teslim | Haziran başı | Final rapor, sunum, demo videosu | Jüri |

## Gerçekleşen (30.12.2026)

Faz 0–4'ün backend kısmı ve Faz 6'nın uyarı/KMH kısmı Aralık'ta bitti (İP4, İP5; ayrıntı CLAUDE.md "Durum"). Mobil
iskeletin yerine önce web istemcisi yazıldı (27.12.2026 kararı, plan [istemci-web-plani.md](istemci-web-plani.md)):

| Adım | Tarih | İçerik |
|---|---|---|
| W0 ✅ | 27.12 | Next.js iskeleti, tasarım değerleri, BFF (açık liste, tek uçuşlu yenileme), API tipleri, CI |
| W1 ✅ | 28.12 | Karşılama, telefon + SMS, kayıt, PIN ile giriş, kilit, PIN sıfırlama, çıkış |
| W2 ✅ | 28.12 | Banka bağlama (A ve Y onay), T.C. kimlik no, dönüş, ilk eşitleme |
| W3 ✅ | 29.12 | Bugün (günlük limit, para çizgisi, uyarılar), Uyarılar, eşitleme |
| W4 ✅ | 29.12 | Hareketler (sanallaştırılmış liste, filtreler, kategori düzeltme), dağılım |
| W5 ✅ | 29.12 | Kartlar, kart önerisi, ödeme planı |
| W6 ✅ | 29.12 | Plan (tahmin grafiği, aktarım önerisi, harcama denemesi), KMH |
| W7 ✅ | 30.12 | Takvim (ödemeler, taksitler, düzenli ödemeler) |
| W8 ✅ | 30.12 | Hesap (izin yenileme, bağlantı kaldırma, kategori kuralları) |
| W9 ✅ | 30.12 | Cila: koyu tema, klavye, ekran okuyucu (axe), hata hâlleri, baştan sona senaryo; etiket `v0.6-web` |

Sırada: mobil (Flutter, aynı uçlar; önce [sonraya-kalanlar.md](sonraya-kalanlar.md) "Mobilden önce" grubu), sonra İP6
sohbet modeli.

## Riskler
| Risk | Önlem |
|---|---|
| Kapsam şişmesi | Ocak'tan sonra yeni özellik yok, F2 listesi sadece Mayıs'ta |
| Kategorizasyon için etiketli veri yok | Sentetik veri + elle etiketlenmiş 500–1.000 gerçekçi işlem açıklaması |
| Yerel sohbet modelinin kalitesi / hızı (6 GB VRAM) | Küçük model, az ve net tool, kısa bağlam, rakam doğrulama; modeli değerlendirme setiyle seçmek |
| Kart detay / hareket alan adları belirsiz | Faz 1'de spesifikasyondan elle doğrulama |
