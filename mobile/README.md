# mobile

Flutter mobil istemci.

## Kurulum

```bash
flutter pub get
dart run build_runner build --delete-conflicting-outputs
flutter run
```

## Teknolojiler

| Paket | Amaç |
|---|---|
| flutter_riverpod | State management |
| go_router | Navigasyon + deep link (GKD dönüşü) |
| dio | HTTP istemcisi |
| flutter_secure_storage | JWT, PIN güvenli depolama |
| freezed + json_serializable | Model sınıfları (code gen) |
| pin_code_fields | OTP ve PIN giriş alanları |
| local_auth | Biyometrik kilit açma |
| firebase_messaging | Push bildirimler |
| app_links | GKD deep link yakalama |

## Klasör yapısı

```
lib/
├── main.dart                       # Uygulama giriş noktası
├── core/
│   ├── api/                        # Dio client, auth interceptor, hata yönetimi
│   ├── constants/                  # API endpoint ve uygulama sabitleri
│   ├── storage/                    # Güvenli depolama servisi
│   ├── theme/                      # Renk paleti, Material 3 tema
│   ├── utils/                      # Result tipi, yardımcılar
│   └── widgets/                    # Paylaşılan widget'lar
├── features/
│   ├── splash/                     # Açılış ekranı, yönlendirme mantığı
│   ├── onboarding/                 # Tanıtım sayfaları (3 sayfa)
│   ├── auth/                       # Kayıt, OTP doğrulama, PIN
│   ├── consent/                    # Banka bağlama (rıza → GKD → callback)
│   ├── accounts/                   # Hesap ve kart listesi
│   ├── dashboard/                  # Ana sayfa, günlük limit, harcama özeti
│   └── chat/                       # AI sohbet ekranı
└── router/                         # GoRouter yapılandırması, bottom nav shell
```

## Ekranlar (Faz 2)

1. **Splash** — Token/PIN kontrolü → yönlendirme
2. **Onboarding** — 3 sayfalık tanıtım
3. **Login** — Telefon numarası girişi
4. **OTP** — SMS doğrulama (6 hane, geri sayım)
5. **PIN** — Oluşturma (2x giriş) ve kilit açma
6. **Home** — Günlük limit, bakiye, borç, yaklaşan ödemeler
7. **Accounts** — Bağlı hesap/kart listesi
8. **Bank Connect** — Banka seç → izinleri onayla → GKD'ye yönlendir
9. **Chat** — AI finans koçu sohbet ekranı

## Deep Link (GKD dönüşü)

```
fincopilot://callback?yetKod=...&drmKod=...&rizaNo=...
```

GKD onayından sonra banka bu URL'ye yönlendirir. `go_router` redirect'i yakalar ve consent callback'i tetikler.

## API Bağlantısı

- Base URL varsayılanı: `http://localhost:8080` (`/api` ön eki yok). Emülatörde bilgisayardaki Api'ye ulaşmak için:
  ```powershell
  adb reverse tcp:8080 tcp:8080
  adb reverse tcp:8090 tcp:8090
  ```
  Başka adres: `flutter run --dart-define=API_BASE_URL=http://192.168.1.20:8080`
- Uçlar: `lib/core/constants/api_constants.dart` — sadece backend'de var olanlar (`docs/durum-ve-plan.md` §6).
- JWT: `AuthInterceptor` korunan isteklere access token ekler; 401'de `/auth/refresh` ile yeniler ve isteği bir kez tekrarlar. Paralel 401'ler tek refresh paylaşır (backend refresh token rotation + tekrar kullanım tespiti yapıyor). Refresh 4xx dönerse token'lar silinir ve girişe dönülür; ağ hatasında oturum korunur.
- Hatalar: backend ProblemDetails döner; `ApiException.code` (ör. `otp_invalid`) ile dallan.
