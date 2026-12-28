# FinCopilot web istemcisi

Next.js 16 (App Router) + TypeScript strict + TanStack Query. Plan ve kararlar: [docs/istemci-web-plani.md](../docs/istemci-web-plani.md),
tasarım: [docs/tasarim/mock.html](../docs/tasarim/mock.html). Mobil (Flutter) web bitene kadar dondurulmuş durumda.

## Çalıştırma

```powershell
.\scripts\dev-baslat.ps1          # repo kökünde: SQL, Mock HHS, ai-service, Api (8080), Worker
cd web
npm ci                            # ilk kez
npm run dev                       # http://localhost:3000 · bileşen vitrini: /stil
```

Banka dönüş adresi `http://localhost:3000/gkd-donus` (`appsettings.Development.json` → `Hhs:AllowedRedirectUris`). Port 3000 bu yüzden sabit.

| Komut | Ne yapar |
|---|---|
| `npm run lint` | ESLint (Next + TypeScript kuralları; Prettier yok) |
| `npm run tip` | `tsc --noEmit` |
| `npm test` | Birim testleri (Vitest): BFF, istemci, biçimlendirme, hata, bileşenler |
| `npm run build` | Üretim derlemesi |
| `npm run test:sunucu` | **Önce `npm run build`.** `next start` + sahte backend: route paketleri arasında tek uçuşlu yenileme, kilit açma, çıkış. `$env:SUNUCU_KIP="dev"` ile `next dev` üzerinde |
| `npm run ekran` | Playwright: 360/390/768/1440 px'te yatay taşma, Archivo genişlik ekseni, ekran görüntüleri (`tests/ekran/cikti/`, git'e girmez). Kendi `next dev`'ini açar ya da açık olanı kullanır. İlk kez: `npx playwright install chromium` |
| `npm run api:tipler` | `src/lib/api/sema.d.ts`'yi repodaki `api/openapi.json`'dan üretir (backend açık olmak zorunda değil). Üretilen dosya commit'lenir, elle düzenlenmez |

CI (`.github/workflows/ci.yml`, `web` işi): API tipleri güncel mi (`api:tipler` + `git diff --exit-code`), lint, tip, test, build,
test:sunucu, ekran (backend olmadan; `/stil`'de sağlık satırı 502 gösterir).

### Ortam değişkenleri (`.env.example`)

| Değişken | Varsayılan | Not |
|---|---|---|
| `API_BASE_URL` | `http://localhost:8080` | Yalnız Next sunucusu kullanır |
| `WEB_ORIGIN` | `http://localhost:3000` | Virgülle birden çok; durum değiştiren isteklerde `Origin` bunlardan biri olmalı |
| `WEB_SESSION_SECRET` | geliştirmede süreç başına rastgele | Üretimde zorunlu, ≥ 32 karakter; kilit çerezini imzalar |
| `WEB_LOCK_MINUTES` | 5 | İşlem yapılmazsa kilit |

## Klasörler

```
src/app/            sayfalar; (uygulama)/ üst menülü kabuk; stil/ vitrin (üretimde 404)
src/app/api/        BFF route'ları: auth/[...islem] (giriş, kilit, çıkış), [...yol] (vekil)
src/bff/            yalnız sunucu (server-only): ayarlar, çerezler, kilit, açık liste, oturum (tek uçuş), vekil, log
src/components/     temel bileşenler (CSS Modules), Kabuk/
src/lib/            bicim (tutar/tarih/yüzde), hata (ApiHatasi), tema, api/ (openapi-fetch istemcisi + üretilen şema)
src/fonts/          Archivo değişken woff2 (wght 100–900, wdth 62–125; Türkçe + ₺ alt kümesi), OFL lisansı
tests/birim/        Vitest · tests/sunucu/ next start testleri · tests/ekran/ Playwright · tests/destek/ sahte backend, çerez kavanozu
```

## BFF (tarayıcı yalnız `/api/*` ile konuşur)

- **Çerezler** (httpOnly, `SameSite=Lax`, üretimde `Secure`): `fc_at` erişim (bitişinden 10 sn önce düşer), `fc_rt` yenileme,
  `fc_cihaz` cihaz kimliği (1 yıl, çıkışta kalır), `fc_etkin` imzalı son etkinlik zamanı (oturum çerezi), `fc_bilet` SMS doğrulama
  bileti (≤ 10 dk). Tema çerezi `fc_tema` httpOnly değildir (token yok). Token, bilet ve çerez değerleri tarayıcı JS'ine ve loglara
  inmez (yanıt gövdesinde `{ ok: true }`, `{ expiresAt, registered }`; log `maskele` ile).
- **Açık liste** (`src/bff/yollar.ts`): yöntem + yol kalıbı (`{id}` GUID, `{kind}` account|card). Listede olmayan → 404.
  `%` içeren (`%2e%2e`, `%2f`), ters eğik çizgili, sonu `/` olan, harf/rakam/`-`/`_` dışı segmentli yollar reddedilir.
  `/olay-dinleme`, `/sistem-olay-dinleme`, `/hangfire`, `/openapi` listede yok. **Çift eğik çizgi** (`/api//me`): Next isteği route'a
  ulaştırmadan 308 ile `/api/me`'ye yönlendirir; yönlendirilen istek yine listeden geçer (`/api//olay-dinleme` → `/api/olay-dinleme` → 404).
- **Origin**: GET dışındaki her istekte `Origin` zorunlu ve `WEB_ORIGIN` listesinde (→ 403 `origin_rejected`).
- **Yenileme**: 401 yalnız gövdede `code` yoksa (JWT süresi dolmuş/eksik) token hatası sayılır → bir kez yenile, bir kez tekrar dene.
  `code` varsa (`invalid_pin`, `user_not_found`…) yenileme ve tekrar yok, hata olduğu gibi istemciye; `invalid_refresh_token` → çerezler
  silinir, 401 `session_expired`, istemci bir kez `/giris`'e gider.
- **Tek uçuş** (`src/bff/oturum.ts`, durum `globalThis.__fincopilotOturum`; iki route ayrı paketlendiği için modül değişkeni yetmez,
  `test:sunucu` bunu `next start`'ta doğrular): yenileme token'ı başına tek istek, eşzamanlı istekler aynı sonucu bekler; eski
  token → yeni token kaydı 30 sn tutulur (eski çerezle gelen geç istekler tekrar yenilemez; backend eski token'ı `reuse_detected`
  ile oturumu kapatarak cezalandırır). `/auth/unlock` da token döndürdüğü için aynı kuyrukta: önce süren işlem beklenir, sonra zincirin
  en güncel token'ıyla backend'e gider. Kilit açma kayıttan cevaplanmaz; PIN'i her zaman backend doğrular.
- **Çıkış / PIN sıfırlama / yeni giriş**: zincir hemen iptal edilir, 30 sn kaydı silinir; o anda süren bir isteğin yanıtı çerez geri yazamaz.
- **Kilit**: istemci her istekte son kullanıcı etkileşiminden (tıklama, tuş, tekerlek, dokunma) **beri geçen süreyi** (ms)
  `x-fc-etkinlik-once` başlığıyla gönderir; süre `performance.now()` ile ölçülür, bilgisayar saati geri ya da ileri olsa da doğrudur.
  BFF kendi saatinden çıkarıp `fc_etkin`'e yazar; eksi, geçersiz ya da kilit süresinden uzun değer yok sayılır. İstek gitmeden okuyan
  etkin kullanıcı için istemci en çok dakikada bir `POST /api/auth/etkin` gönderir (backend'e gitmez). Kilit önce çerezden denetlenir;
  süresi geçmiş kilit başlıkla ya da bildirimle açılmaz. Arka planda kendiliğinden giden istekler süreyi uzatmaz. `WEB_LOCK_MINUTES` geçtiyse veri istekleri 423 `locked`, `fc_at` silinir, yenileme yapılmaz; istemci bir kez `/kilit`'e gider.
  Kilit yalnız vekil (`/api/*` veri uçları) için geçerli; `/api/auth/*` (unlock, logout, giriş akışı) kilitten etkilenmez.
- **BFF hata kodları** (ProblemDetails `code`): `session_expired` 401, `locked` 423, `backend_unavailable` 502, `not_found` 404,
  `origin_rejected` 403, `invalid_body` 400, `verification_required` 400. İstemcide hepsi `ApiHatasi`'na çevrilir (`src/lib/hata.ts`);
  doğrulama hatasında `kod = "validation"`, alan mesajları `alanlar`'da.

### Sınırlar

- Tek uçuş durumu Next sürecinin belleğinde: **tek süreç** varsayımı. Birden çok örnek/sunucusuz dağıtımda paylaşılan bir depo gerekir.
- Tarayıcı kapanınca kilitlenme garanti değil: bazı tarayıcılar "kaldığım yerden devam et" ile oturum çerezlerini geri yükler.
  **Asıl kural 5 dakikalık hareketsizlik**; `fc_etkin` imzalı zamanı bunu tarayıcıdan bağımsız uygular.
- W0'da sayfalar korumasız (giriş gerekmez); koruma W1'in ilk işi.

## API tipleri

Zincir: backend → `api/openapi.json` (repoda) → `src/lib/api/sema.d.ts` (repoda). Backend uçları ya da DTO'ları değişince:

```powershell
cd api;  $env:OPENAPI_GUNCELLE="1"; dotnet test tests/FinCopilot.IntegrationTests --filter OpenApiDocumentTests; Remove-Item Env:OPENAPI_GUNCELLE
cd ../web; npm run api:tipler
```

`OpenApiDocumentTests` gerçek `/openapi/v1.json` çıktısı ile `api/openapi.json` farklıysa düşer; web CI işi `sema.d.ts`'yi yeniden üretip
farkı yakalar. Belge düzeltmeleri `api/src/FinCopilot.Api/Infrastructure/OpenApiDocumentation.cs`'te; yalnız belge değişir:

- Sayılar `number`/`integer` (sorgu parametreleri dahil). API sayıyı string olarak da okumaya devam eder (`"1250.50"` kabul), ama istemci sayı gönderir.
- Enum: DTO alanındaki `[property: ValuesFrom(typeof(AlertSeverity))]` değerleri sabit sınıfının `const string` alanlarından okur; ikinci liste yok.
  Nullable alanda `null` da değerlerden biri.
- 204 (`PUT /alerts/{id}/read`, `POST /auth/logout`, `DELETE /consents/{id}`, `PUT /me/tckn`, `DELETE /recurring/{id}`),
  201 (`POST /consents`, `POST /recurring`), 202 (`POST /sync`, olay uçları).
- Hata yanıtları: her uçta `4XX`/`5XX` → `ProblemDetails` (`title`, `status` zorunlu; `code`, `detail`, `bankErrorCode`, `traceId`);
  girdi alan uçta `400` → `ValidationProblemDetails` (`errors`) | `ProblemDetails`. `ApiHatasi` bu tiplerden okur.
- `servers` yazılmaz (isteğe göre değişiyordu). `/health` belgede yok (BFF açık listesinde elle).

**String kalan alanlar** (değerleri bir sabit sınıfında değil, kodda düz metin ya da bankadan geliyor; enum yapmak için önce sabit sınıfı gerekir):

| Neden | Alanlar |
|---|---|
| Kodda düz metin | `AlertDto.subtype`; `CashEventDto.kind`, `AccountRiskDto.kind`, `ObligationDto.kind`; `TransactionDto.kind`, `TransactionRefDto.kind`, `RecentTransactionDto.source`, yol parametresi `kind` (account/card); `CardCycleDto.minPaymentSource`/`nextDatesSource`/`remainingMinPaymentSource`, `CardChoiceDto.limitSource`, `InstallmentPeriodDto.source`, `KmhPaidDto.source` (bank/calculated/estimate); `SafeToSpendDto.paydaySource`; `SimulationDto.status`, `SimulationMonthDto.reliability`; `CategoryRuleDto.keyType`; `RecurringBody.action` (confirm/reject); `gkdYontem` (Y/A; `ConsentDto`, `CreateConsentRequest`, `CreateConsentResult`); `platform` (android/ios/web; login, register, pin/reset); `SpendingBreakdownDto.groupBy` + sorgu `groupBy`; sorgu `include` (resolved); `direction` (B/A; `TransactionDto`, `RecentTransactionDto`, `RecurringItemDto`, `CategoryRuleDto`, `NewRecurringBody`) |
| Sabit sınıfı eksik | `ConsentDto.rizaIptDtyKod` (`RizaIptalKodu`'nda yalnız 01–03 sabit; 04–13 açıklama metninde) |
| Bankadan / ÖHVPS'den | `AccountDto.hspTip`, `CardDto.kartTipi`, para birimi alanları, `GkdCallbackRequest.drmKod`, olay uçlarındaki `olayTipi`/`kaynakTipi` |
| Kapalı liste değil | `ProblemDetails.code` (iş kuralı kodları Application'da düz metin), adlar, açıklamalar |

Notlar: `PaymentPlanDto.severity` `AlertSeverity`'den yazıldı (planlayıcı aynı üç değeri düz metinle yazıyor). `TransactionDto.categorySource`
`CategorySource`'un hepsini içerir, kaldırılmış LLM aşamasının `llm` değeri dahil. `decimal` alanlar `format: double`; `date` ve
`date-time` string.

## Doğrulanması gerekenler

- `PUT /me/tckn` yanlış PIN'de 403 `invalid_pin` döndürüyor (unlock'ta 401). BFF ikisinde de yenilemez; tutarlılık backend kararı.
- Archivo alt kümesi: yalnız Latin + Türkçe + ₺ ve tipografi işaretleri. Başka dil gerekirse yeniden kesilmeli.
