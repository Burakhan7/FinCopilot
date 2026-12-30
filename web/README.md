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
| `npm run test:sunucu` | **Önce `npm run build`.** `next start` + sahte backend: route paketleri arasında tek uçuşlu yenileme, kilit açma, çıkış; sayfa kapısı (proxy yönlendirmeleri, `no-store`, dış dönüş adresi, yönlendirme döngüsü). `$env:SUNUCU_KIP="dev"` ile `next dev` üzerinde |
| `npm run ekran` | Playwright, sahte backend'le: kendi `next dev`'ini **3100**'de açar (`.next-ekran` klasörü, kilit 30 sn; 3000'deki geliştirme sunucusuna dokunmaz), sahte backend test sürecinde 18181'de. Yatay taşma, Archivo, giriş akışı ve hata kodları, iki sekme, kilit, geri tuşu, uyku; ekran görüntüleri `tests/ekran/cikti/` (git'e girmez). İlk kez: `npx playwright install chromium` |
| `npm run ekran:gercek` | Playwright, **gerçek geliştirme ortamıyla** (3000 → Api 8080 → Mock HHS 8090; `dev-baslat.ps1` açık olmalı), CI'da yok. `gercek.spec.ts`: kayıt → çıkış → giriş → kilit → açma → PIN sıfırlama; her çalıştırmada yeni numara, adı "Test Otomatik E2E"; 3 SMS kodu, aralarında backend'in 60 sn beklemesi gerçekten beklenir (~2,5 dk); kilit 5 dk beklenmez, imzalı etkinlik çerezi bozulur; test kullanıcıları dev DB'de kalır. `banka.gercek.spec.ts`: yalnız Mock'un Deniz Arslan'ı (10000000528), sabit hesap `0500 000 05 28` "Deniz Arslan Test" (ilk çalıştırma kaydolur, sonrakiler PIN'le girer, kimlik no sorulmaz); 9001 Mock banka uygulamasından (A), 9002 Mock banka sayfasından (Y), ikisinde ilk yükleme `succeeded`, sonunda bağlantılar kaldırılır (başta önceki çalıştırmadan kalan da). Numara sabit: aynı numaraya saatte en çok 5 kod |
| `npm run api:tipler` | `src/lib/api/sema.d.ts`'yi repodaki `api/openapi.json`'dan üretir (backend açık olmak zorunda değil). Üretilen dosya commit'lenir, elle düzenlenmez |

CI (`.github/workflows/ci.yml`, `web` işi): API tipleri güncel mi (`api:tipler` + `git diff --exit-code`), lint, tip, test, build,
test:sunucu, ekran (sahte backend'le; `/stil`'de sağlık satırı sahte backend'in yanıtını gösterir).

### Ortam değişkenleri (`.env.example`)

| Değişken | Varsayılan | Not |
|---|---|---|
| `API_BASE_URL` | `http://localhost:8080` | Yalnız Next sunucusu kullanır |
| `WEB_ORIGIN` | `http://localhost:3000` | Virgülle birden çok; durum değiştiren isteklerde `Origin` bunlardan biri olmalı |
| `WEB_SESSION_SECRET` | geliştirmede süreç başına rastgele | Üretimde zorunlu, ≥ 32 karakter. Doğrudan kullanılmaz: HKDF-SHA256 ile amaca göre dört anahtar türetilir (kilit çerezinin HMAC'i; giriş akışı, bekleyen banka bağlantısı ve banka dönüşü çerezlerinin AES-256-GCM'i) |
| `WEB_LOCK_MINUTES` | 5 | İşlem yapılmazsa kilit (ondalık olabilir; ekran testlerinde 0.5) |
| `WEB_DIST_DIR` | yok | Yalnız ekran testlerinin sunucusu: ayrı derleme klasörü, geliştirme rozeti kapalı |

## Klasörler

```
src/proxy.ts        sayfa kapısı (yalnız çerez; backend'e gitmez)
src/app/            sayfalar; (uygulama)/ üst menülü kabuk (oturum ister); (baglama)/ banka bağlama (oturum ister, menüsüz) ve /gkd-donus;
                    (oturumsuz)/ giriş, kilit, PIN sıfırlama; stil/ vitrin (üretimde 404)
src/app/api/        BFF route'ları: auth/[...islem] (giriş akışı, kilit, çıkış), banka/[...islem] (bağlama), [...yol] (vekil)
src/bff/            yalnız sunucu (server-only): ayarlar, çerezler, kilit, akış çerezi, sayfa kapısı, açık liste, oturum (tek uçuş),
                    oturumlu (backend'e oturumla istek: yenileme + tekrar), vekil, banka (bağlama + dönüş), sifreli (AES-GCM çerez), log
src/components/     temel bileşenler (CSS Modules), Kabuk/ (+ OturumKapisi), Giris/ (giriş ekranları, tuş takımı, kod ve PIN kutuları),
                    Banka/ (liste, kimlik no, onay bekleme, dönüş, ilk eşitleme, kimlik düzeltme)
src/lib/            bicim, hata (ApiHatasi), tema, donus (güvenli dönüş adresi), kimlikKurallari (backend'le aynı telefon/PIN kuralları),
                    kimlikIstemcisi (giriş çağrıları + hata kodu → ekran eylemi), oturumOlaylari (kilit/çıkış, sekmeler arası),
                    banka (bağlantı durumu, iptal nedeni, hata kodu → eylem), bankaIstemcisi, api/
src/fonts/          Archivo değişken woff2 (wght 100–900, wdth 62–125; Türkçe + ₺ alt kümesi), OFL lisansı
tests/birim/        Vitest · tests/sunucu/ next start testleri · tests/ekran/ Playwright · tests/destek/ sahte backend, çerez kavanozu
```

## BFF (tarayıcı yalnız `/api/*` ile konuşur)

- **Çerezler** (httpOnly, `SameSite=Lax`, üretimde `Secure`): `fc_at` erişim (bitişinden 10 sn önce düşer), `fc_rt` yenileme,
  `fc_cihaz` cihaz kimliği (1 yıl, çıkışta kalır), `fc_etkin` imzalı son etkinlik zamanı (oturum çerezi), `fc_bilet` SMS doğrulama
  bileti (≤ 10 dk), `fc_akis` şifreli giriş akışı (15 dk), `fc_ad` kilit ekranı için yalnız ilk ad (çıkışta silinir). Tema çerezi
  `fc_tema` httpOnly değildir (token yok). Token, bilet, numara ve challengeId tarayıcı JS'ine, adres çubuğuna, depolamaya ve loglara
  inmez (log `maskele` ile).
- **Giriş akışı** (`src/bff/akis.ts`, `kimlik.ts`): numara yalnız `POST /api/auth/otp {phone, amac, donus}`'ta gelir; BFF normalleştirir,
  challengeId ile birlikte AES-256-GCM'le şifreli `fc_akis`'e yazar. Sonraki adımlar numarasız: `otp/verify {code}`, `register {fullName, pin}`,
  `login {pin}`, `pin/reset {newPin}`; istemcinin gönderdiği telefon/bilet yok sayılır. Akış ya da bilet yoksa 400 `flow_expired`.
  Yanıtlar: otp → `{kodBitis, yenidenGonderim, kodKalanMs, yenidenMs, telefon (maskeli), sonraki}` (aynı numarayla 60 sn içinde dönülürse
  yeni SMS yok, gönderilmiş kod geçerli); verify → `{registered, sonraki}`; oturum açanlar → `{ok, hedef}` (kayıtta `/`, girişte akıştaki
  dönüş). `phone_already_registered` → akış kayıtlı olur (aynı biletle giriş), sıfırlamada `user_not_found` → akış kayda döner.
  Girişte ad için `/me` 2 sn zaman aşımıyla çağrılır; düşerse giriş yine başarılı, `fc_ad` boş. Sayfalar akışı sunucuda okur
  (`akisSayfasi.ts`): yenilenen sayfa kaldığı adımdan sürer, kod/bilet süresi geçtiyse `…/telefon?neden=kod|bilet`.
- **Sayfa kapısı** (`src/proxy.ts`, `src/bff/kapi.ts`): yalnız çerezlere ve BFF'nin bellekteki iptal/ölü listesine bakar, token
  yenilemez, backend'e gitmez; `/api`, `_next` ve uzantılı dosyalar dışında. (uygulama): oturum yok → `/giris?donus=`, kilitli →
  `/kilit?donus=`; giriş ekranları: açıksa dönüşe, kilitliyse `/kilit`; `/kilit`: oturum yoksa `/giris`; `/pin-sifirla` her durumda açık.
  Dönüş yalnız kendi yolumuz (`src/lib/donus.ts`: tekrar tekrar çözülür; `//`, `/\`, şema, sorgu, giriş yolları reddedilir). Sayfa
  yanıtları `no-store` (`next start`'ta test ediliyor). (uygulama) yerleşimi kararı sunucuda yeniden verir.
- **Döngü yok**: backend'in reddettiği refresh token BFF'de "ölü" işaretlenir (çerezler silinir; aynı anda reddedilen istekler 60 sn
  içinde yine siler). Proxy ölü ya da iptal edilmiş zinciri oturum saymaz ve çerezlerini siler; istemci oturum bitince
  `POST /api/auth/temizle` çağırır. Silme yanıtı kaybolsa da `/` ↔ `/giris` döngüsü olmaz.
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
  etkin kullanıcı için istemci `POST /api/auth/etkin` gönderir (backend'e gitmez; aralık kilit süresinin beşte biri, en çok 1 dk;
  yanıt `{oturum, kilitli, kalanMs}`). `GET /api/auth/durum` da `kalanMs` döndürür. Kilit önce çerezden denetlenir;
  süresi geçmiş kilit başlıkla ya da bildirimle açılmaz. Arka planda kendiliğinden giden istekler süreyi uzatmaz. `WEB_LOCK_MINUTES` geçtiyse veri istekleri 423 `locked`, `fc_at` silinir, yenileme yapılmaz; istemci bir kez `/kilit`'e gider.
  Kilit yalnız vekil (`/api/*` veri uçları) için geçerli; `/api/auth/*` (unlock, logout, giriş akışı) kilitten etkilenmez.
- **Oturum koruyucusu** (`src/components/Kabuk/OturumKapisi.tsx`): kilide kalan süre dolunca BFF'ye sorar (bu sekmede etkileşim
  olduysa bildirir) ve 423 beklemeden kilit ekranına geçer; başka sekmenin etkinliği çerezi uzattıysa kilitlemez. Sekme görünür
  olunca, odakta ve geri/ileri önbellekten dönüşte iki saatten (`Date.now`, `performance.now`) biri sapıyorsa ya da süre bitmeye
  yakınsa içerik gizlenir, sorulur; yanıt yoksa kapalı kalır ("Tekrar dene"). Sayfa önbelleğe girerken içerik gizlenir. Kilit/çıkışta
  TanStack Query önbelleği temizlenir, `BroadcastChannel` ile diğer sekmeler izler, sayfa `location.replace` ile değişir.
- **BFF hata kodları** (ProblemDetails `code`): `session_expired` 401, `locked` 423, `backend_unavailable` 502, `not_found` 404,
  `origin_rejected` 403, `invalid_body` 400, `flow_expired` 400. İstemcide hepsi `ApiHatasi`'na çevrilir (`src/lib/hata.ts`);
  doğrulama hatasında `kod = "validation"`, alan mesajları `alanlar`'da. Vekilde 401 `user_not_found` oturumu temizler, yanıt aynen gider.
- **Giriş ekranlarında kodlar** (`src/lib/kimlikIstemcisi.ts`, duruma değil koda göre): `locked` → `/kilit`; `account_locked` (backend
  423) → mesaj + PIN sıfırlama bağlantısı, tuşlar kapanır, yönlendirme yok; `invalid_pin` → backend'in mesajı (kalan hak), PIN silinir;
  `invalid_credentials` → sabit metin (girişte kalan hak yok), PIN silinir, numara kalır; `otp_invalid` → kod silinir; `otp_cooldown`,
  `otp_rate_limited` (yeniden gönderme kapanır); `verification_invalid`/`flow_expired` → `…/telefon?neden=bilet`;
  `device_verification_required` → `?neden=cihaz`; `phone_already_registered` → `/giris/pin`; sıfırlamada `user_not_found` → kayıt;
  `session_expired`/`invalid_refresh_token`/oturumda `user_not_found` → girişe; `backend_unavailable` ve ağ hatası → girilen kalır,
  "Tekrar dene" (PIN isteği kendiliğinden tekrarlanmaz). Backend'in mesajı varsa o gösterilir.

## Banka bağlama (W2)

Akış: banka seç (`/banka`; kayıttan sonra `/banka?ilk=1`, Bugün'de bağlı banka yokken "Banka bağla") → kimlik no yoksa `/banka/kimlik/{hhsKod}`
→ bankada onay (`/banka/onay`) → ilk eşitleme (`/banka/esitleme/{hhsKod}`) → Bugün. Banka kodu yolda (sorgu değil): kilit/giriş dönüşü
yalnız sorgusuz kendi yolumuzu kabul eder. Her adım atlanabilir.

- **Çerezler** (httpOnly, AES-256-GCM, ayrı HKDF amaçları): `fc_riza` bekleyen bağlantı (consentId, banka, yöntem, gkdUrl; 30 dk),
  `fc_gkd` yakalanan banka dönüşü (rizaNo, drmKod, yetKod; 10 dk). consentId ve gkdUrl yalnız backend'in yanıtından; istemciden
  consentId alınmaz. Çıkış ve "Başka hesapla gir" ikisini siler; oturum süresinin dolması silmez (girişten sonra kaldığı yerden).
  Başka kullanıcı girerse backend `consent_not_found` döner, çerezler silinir.
- **Kimlik no** yalnız istek gövdesinde (`PUT /api/me/tckn`, vekil); çereze, adrese, depolamaya, loga girmez. İstemci backend'in kuralıyla
  denetler (`tcknGecerli`), geçersiz numara backend'e gitmez. `hasTckn` doğruysa sorulmaz.
- **BFF uçları** (`src/bff/banka.ts`; `POST /consents` ve `callback` açık listede yok, yalnız buradan):
  `POST /api/banka/baslat {hhsKod, yontem}` → `redirectUri` = isteğin `Origin`'i (Origin denetiminden sonra) + `/gkd-donus`; A'da
  `decoupled_not_supported` → bir kez Y; yanıt `{yontem, yontemDegisti, sonraki}`. `GET /api/banka/git` → 303 bankanın sayfasına (Y)
  ya da `/banka/onay`, `Referrer-Policy: no-referrer`. `GET /api/banka/durum` → `GET /consents/{id}`; K/I/S ya da `consent_not_found`
  çerezleri siler. `POST /api/banka/donus` → callback **bir kez** (süreç içinde consentId + drmKod özeti başına tek uçuş, 2 dk sonuç
  kaydı; iki sekme aynı sonucu alır); `consent_not_pending` → önce durum okunur; 400 (`drm_kod_invalid`, biçim) dönüşü siler;
  `bank_error` → durum okunur: I/S nedeni, K eşitleme (çerezler biter), hâlâ bekliyorsa ya da durum okunamazsa dönüş çerezi kalır ve
  `bank_error` döner (ekranda "Tekrar dene" + "Baştan başla"; drmKod backend'de harcanmadı); ağ/5xx/oturum hatası çerezleri tutar
  (tekrar denenebilir). Bekleyen yoksa 404 `bank_flow_missing`.
- **Dönüş** (`/gkd-donus?…`, `src/proxy.ts`): kilit/oturum denetiminden önce sunucuda okunur; yalnız `fc_riza` varsa, yalnız tanınan
  adlar alınır (tanınmayanlar yok sayılır: banka fazladan alan eklerse kod kaybolmaz; tanınan ad tekrarlanırsa, uzun, biçimsiz ya da
  çözülemezse yazılmaz), drmKod/yetKod base64 olabilir (`+ / =`; sorgu `URLSearchParams`'la değil yüzde kodu çözülerek okunur, kodlanmamış
  `+` boşluğa dönmez, `sorguCiftleri`), bekleyen bir dönüşün üstüne yazılmaz; 303 ile sorgusuz
  `/gkd-donus`'a. Yazılmazsa log nedeni (kodsuz). Kilitliyse kilit ekranında, oturum yoksa girişte "Banka onayını tamamlamak için…"
  açıklaması; PIN'den sonra dönüş tamamlanır. Next'in istek logu `/gkd-donus`'u yazmaz (`next.config.ts`, yalnız `next dev`).
  **Üretim notu:** önde ters vekil (nginx vb.) varsa `/gkd-donus` erişim logunu sorgusuz yazacak ya da kapatacak şekilde ayarlanmalı;
  kodlar ilk istekte adreste.
- **Onay bekleme** (A): `GET /api/banka/durum` 3 sn'de bir; sekme gizliyken sorgu yok, görünür olunca hemen; 5 dk sonra durur,
  "Tekrar dene". Arka plan sorguları kilidi uzatmaz. Geri sayım yok (S7). "Bildirim gelmedi, bağlantıyla aç" → aynı bankada Y.
  K → eşitleme; I/S → nedeni (`iptalMetni`); 08 → "Kimlik numaramı düzelt" (`/banka/kimlik-duzelt`: SMS + yeni numara + PIN,
  telefon oturumdaki kullanıcının, onaylı banka varken yalnız mesaj).
- **İlk eşitleme**: bankanın en yeni bağlantısının `lastSync` (backfill) durumu running/succeeded/failed/quota/revoked; önbellekteki eski
  liste (aynı bankanın kapanmış bağlantısı) ilk taze okumaya kadar kullanılmaz. Bulunanlar gerçek veriden: hesap/kart sayısı, maaş
  günü (`/recurring` salary), düzenli ödeme sayısı (kategorizasyon işi sonra çalıştığı için 5 sn'de bir, en çok 2 dk). Düzenli kalemler
  kullanıcı düzeyinde ve backend bu bankanın kategorizasyonunun bittiğini söylemiyor (S27): liste ekran açılırken (ilk yükleme sürerken)
  zaten doluysa (başka banka) arama 2 dk boyunca sürer, sayılar güncellenir, "Bu bankadaki düzenli ödemeler de aranıyor"; boşsa ilk
  bulunuşta durur. Hareket sayacı örneği (S2, `gostermelik.ts`) yalnız eşitleme sürerken, `Yakında` ile. "Bugün'e geç" her zaman açık.
- **Banka listesi**: banka başına en yeni bağlantı karar verir: K "Bağlı" (izin sonu), B/Y "Onay bekliyor" (Devam et / Baştan başla),
  diğerleri "Bağla"; düğme ya da etiket dar ekranda da satırın sağında, iki düğme (Devam et + Baştan başla) 420 px altında adın altına
  geçer. "İzin 6 ay geçerli" tarihi bugün + 180 gün (backend `ConsentDurationDays`).
- **Hata kodları** (`bankaHataEylemi`): `tckn_required` → kimlik adımı; `tckn_in_use`, `tckn_already_set`, `tckn_change_blocked`
  (yalnız mesaj), `bank_not_found`, `redirect_uri_not_allowed`, `consent_already_active`, `consent_not_found`, `drm_kod_invalid`
  (yeniden başlat), `consent_not_pending` (durum okunur), `decoupled_not_supported` (Y'ye geçilir), `bank_error` (bankanın kodu
  mesajda), `backend_unavailable`/ağ → "Tekrar dene".

### Sınırlar

- Tek uçuş durumu Next sürecinin belleğinde: **tek süreç** varsayımı. Birden çok örnek/sunucusuz dağıtımda paylaşılan bir depo gerekir.
- Tarayıcı kapanınca kilitlenme garanti değil: bazı tarayıcılar "kaldığım yerden devam et" ile oturum çerezlerini geri yükler.
  **Asıl kural 5 dakikalık hareketsizlik**; `fc_etkin` imzalı zamanı bunu tarayıcıdan bağımsız uygular.
- Ölü/iptal listesi de süreç belleğinde (10 dk); sunucu yeniden başlarsa ölü çerezi ilk veri isteği siler (yine döngü yok).
- Banka dönüşünün tek uçuşu da süreç belleğinde. Birden çok örnekte aynı dönüş iki kez gelirse ikincisi backend'den
  `consent_not_pending` alır ve durumu okur (sonuç yine doğru, yalnız bir callback fazla).
- Oturumun tamamen bitmesi (yenileme token'ı da geçersiz) banka onayını kaybettirebilir: dönüş çerezi 10 dk, giriş bu sürede
  yapılmazsa bağlantı baştan başlatılır (kabul edildi).

## Bugün ve Uyarılar (W3)

İlke: istemci para toplamaz, çıkarmaz, bölmez; ekrandaki her tutar bir DTO alanı (`src/lib/bugun.ts`, `src/lib/uyarilar.ts` yalnız
hangi alanın hangi metinle gösterileceğini seçer).

- **Bağlantı hâlleri** (`/consents`, kabukla aynı sorgu; `src/lib/esitleme.ts`): onaylı (K) yok → yalnız "Banka bağla" (sayı yok);
  K yok ama kapanmış (I/S) var → "Banka bağlantıların kapandı" + Yeniden bağla; bütün K'ler ilk yüklemede (syncedUntil yok) → "Hareketlerin
  bankadan geliyor", bitince kabuğun /consents izlemesi sayfayı doldurur; bir kısmı ilk yüklemedeyse veri + bilgi şeridi.
- **Büyük sayı** (`/safe-to-spend`, `limitHali`): remainingToday 0'ın altına inmez, hâller ayrı: `acik` (deficit > 0 ve reserved >
  cashStartOfDay: büyük sayı deficit, kırmızı, "ayrılan ödemeler gün başı nakdini aşıyor"), `tampon` (deficit > 0, ödemelere yetiyor:
  "Bugün için harcama payı kalmadı" + "güvenlik payından X eksik", kırmızı değil), `asildi` (spentToday > dailyLimit: "Bugünkü limitini
  aştın" + iki sayı, fark yok, nötr), `sifir`, `harcamaYok`, `normal`. TL vadesiz hesap yoksa (`/overview.dailyLimit` null) limit yok.
  Gün cümlesi `paydaySource`'a göre: `salary` "Maaşa N gün var." (1 gün: "Maaş yarın."), `setting` "… (maaş günü ayarından)",
  `transfer_in` "Sonraki düzenli gelirine N gün var." (maaş denmez), `rolling_30` (D18, düzenli gelir yokken bugünden itibaren 30 gün) "Düzenli gelir bulunamadı; limit önümüzdeki N güne bölündü.", bilinmeyen "Limit N güne bölündü.". Büyük sayının yazı boyutu karakter sayısıyla küçülür (`--n`, kapsayıcı sorgusu).
- **"Nasıl hesaplandı?"** kendi adresinde (`/gunluk-limit`: Bugün + pencere); Bugün'den açıldıysa kapatma ve geri tuşu geri gider,
  doğrudan açıldıysa Bugün'e geçer. Satırlar: gün başı nakit, ayrılan ödemeler (reserved), güvenlik payı, gün, günlük limit, bugün
  harcanan, bugün kalan, (varsa) açık; altında backend'in `explanation`'ı. Bugün harcama varsa ayrılan satırının altında "Bugün kartla
  harcadığın buraya değil, “Bugün harcadığın” satırına sayılıyor." (backend bugünkü kart harcamasını ayrı vermiyor; koşul spentToday > 0). Ortak `Pencere`: başlık ve eylemler sabit, yalnız gövde kayar (alçak ekranda "Tamam" kesilmez).
- **Para çizgisi**: kalemler `/obligations?days=min(90, days − 1)` (maaştan önceki son güne kadar, `reserved` ile aynı aralık; 0 = yalnız
  bugün), başlık `totalKnown` ("Maaşa kadar X ödeme var", `rolling_30`'da "Önümüzdeki 30 günde X ödeme var"; 90 günle kesilirse "90 gün içinde"; ödeme yoksa çizgi çizilmez, yalnız "… bilinen ödeme yok."). reserved ile fark: kart son ödemesinin
  bilinen tutarı bugünkü kart harcamasını içerir, reserved içermez (spentToday'de). Gelir noktası `/forecast?days=30|60|90` (`until`'i
  kapsayan en küçüğü) `income` olayları. Konum tarihe orantılı; aynı gün tek işaret; etiketler üst/alt sıraya, iki sırada da yer yoksa son
  etiketle birleşir ("3 ödeme, 12–14 Ocak"; tutarlar toplanmaz, kalemler `title`'da ve ekran okuyucu metninde). Karşılama: `kmh`, `short`
  kırmızı + metin; `covered_after_income` "Gelirle karşılanır", `unknown_account` "Hesabı bilinmiyor" (kırmızı değil). 760 px altında gün
  başına 40 px, geçmiş solda (`/transactions?from&to&limit=200`, sayfalı, `recurringItemId`'li satırlar), bugün ortada; kaydırma alanı
  odaklanır, oklarla kayar, etiketler tarih sırasıyla `<ol>`.
- **Özet üçlü** `/overview`: TL nakit (diğer para birimleri ayrı satırda, kodla, çevrilmez), kart borcu, KMH. **Son hareketler**
  `/transactions?limit=6` (mobilde 3): Kategorisiz gri, soru yok; Bekliyor, taksit (`installment.label`), İade; satırlar tıklanmaz (W4).
- **Uyarılar** (`/alerts`): Bugün'de en yüksek şiddet, eşitse en yeni (`escalatedAt ?? createdAt`) öne çıkar; web'de en çok iki diğeri,
  mobilde "Diğer uyarılar (n)" → `/uyarilar`; yoksa "Şu an ilgilenmen gereken bir şey yok." Uyarılar ekranı (`?include=resolved`):
  "Şimdi ilgilen" (critical, warning), "Bilgi" (info ve tanınmayan şiddet), "Kapananlar". `title` aynen; payload'dan (Alerts.cs ve
  ConsentMaintenance biçimleri) metin, açıklama, adımlar ve tutar alanları; eksik/bozuk alan atlanır, tanınmayan tipte yalnız başlık. "Neden
  geldi" tip başına sabit istemci metni. Hedefler tek dosyada (`src/lib/uyariHedefleri.ts`; şimdilik hepsi `/uyarilar#uyari-{id}`, o
  ekrandayken düğme yok). Ekranda en az yarısı görünen okunmamış açık uyarı tek tek `PUT /alerts/{id}/read` (sırayla; hata sessiz,
  sonraki açılışta yeniden); zil `?unread=true` sayısını izler.
- **Hata ve yükleme**: her bölüm ayrı sorgu; hata yalnız o bölümde "Tekrar dene". Bağımlılıklar: çizgi `/safe-to-spend`'e (until),
  limit `/overview`'a yalnız TL hesap var mı diye (overview hatasında limit yine görünür). İskeletler dolu bölümle aynı yükseklikte
  (`Bugun.module.css`, ekran testi ölçer).
- **Kabuk eşitleme alanı** (`Kabuk/EsitlemeAlani.tsx`): "Son eşitleme" onaylı bankaların `syncedUntil`'lerinin en eskisi (bugünse saat,
  değilse gün + saat); son eşitlemesi failed/quota/revoked olan banka adıyla ("· Ege Bank eşitlenemedi"); 480 px altında Bugün başlığının
  altında. Eşitle → `POST /sync`; hepsi atlandıysa (5 dk sınırı) "Az önce güncellendi"; kuyruğa alınanlar `/consents`'ten 3 sn'de bir
  izlenir (yeni `startedAt` ve running değil; en çok 2 dk), bitince consents dışındaki sorgular tazelenir, 30 sn sonra bir kez daha
  (kategorizasyon ve uyarılar ayrı işte). Açılışta ve kilit açılınca (kabuk yeniden kurulur) bir kez kendiliğinden, yalnız onaylı banka
  varsa ve eşitleme sürmüyorsa (ilk yükleme sürerken `user_refresh` gönderilmez); sekme gizliyse görünür olunca. Arka plan istekleri
  kilidi uzatmaz.

### Testler

- Ekran testleri `bugun.spec.ts`, `uyarilar.spec.ts`, `esitleme.spec.ts` (sahte backend'in `bugun` verisi DTO biçiminde; `rizaEkle`,
  `yolGecikmesi`). Ekran görüntüleri ayrı: `npm run ekran:goruntu` (`@goruntu`, `goruntu.spec.ts` → `tests/ekran/cikti/bugun-*.png`);
  `npm run ekran` bunları atlar. CI'da ekran testleri dosya bazında 3 parçaya bölünür (`--shard`, "Web ekran (n/3)" işleri).
- Gerçek backend: `bugun.gercek.spec.ts` (Deniz, 9001 A; ekrandaki limit/ayrılan/nakit/kart borcu = API; çizgi kalemleri toplamı =
  `totalKnown`; `reserved ↔ totalKnown` farkı loga yazılır). `npm run ekran:gercek -- tests/ekran/bugun.gercek.spec.ts`.

## Hareketler (W4)

İlke W3'teki gibi: tutarlar DTO alanı (istemci toplamaz/çıkarmaz), kategori gerekçesi `categorySource` + `categoryEvidence`'tan seçilen
sabit metin (`categoryReason` ayrıştırılmaz). Kod: `src/lib/hareketler.ts` (filtre, tarih, dönem, yön), `src/lib/kategoriNedeni.ts`,
`src/lib/hareketIstemcisi.ts`, `src/components/Hareketler/`.

- **Adresler**: `/hareketler` (liste), `/hareketler/{kind}/{id}` (ayrıntı penceresi), `…/kategori` (kategori değiştir), `/hareketler/dagilim`.
  Liste `(liste)` yerleşiminde kalır, pencereler alt yol: geri tuşu pencereyi kapatır, liste ve kaydırma yeri yerinde. Uygulama içinden
  açılan pencere kapanınca `router.back()`, doğrudan açılan `replace` ile üst adrese (`gecis.ts`). `kind` ve GUID denetlenir, değilse 404.
- **Liste**: `/transactions` imleçle 50'şer (`useInfiniteQuery`), sona 12 öğe kala sonraki sayfa + klavyeyle "Daha fazla yükle";
  `invalid_cursor` → baştan (5 sn'de en çok bir kez). `@tanstack/react-virtual` pencere sanallaştırması (gün başlığı + satır; 650 satırda
  DOM'da ~30 satır). Gün grupları Bugün / Dün / tarih (Europe/Istanbul). Tablo (ARIA `table`, 5 sütun: işyeri, kategori, neden, tarih,
  tutar), 760 px altında satır düzeni. Kaynak adı `/accounts` + `/cards` + `/banks`'ten ("Marmara Bank, Bonus •• 4821"; hesap yoksa
  yalnız banka). Etiketler Bekliyor, taksit (`installment.label`), İade, Tahmini (lowConfidence); transfer nötr simge. Boş hâller ayrı:
  hiç hareket yok / filtreye uyan yok (+ "Filtreleri temizle").
- **Filtreler** adreste (`ay`/`bas`–`bit`, `kategori`, `kategorisiz`, `tahmini`, `hesap`/`kart`; geçersiz değer yok sayılır, kategori
  kategorisizi, hesap kartı ezer); arama `q` adrese yazılmaz, 300 ms bekleme, 2–100 karakter. Bekleyen ve Transferler `Yakında` (S4).
- **Ayrıntı** `GET /transactions/{kind}/{id}` (listeden açıldıysa önbellekteki satırla başlar): tutar, tarih, hesap/kart, banka metni,
  taksit ("6 taksitli alışverişin 3. taksidi"), provizyon notu, iadeden orijinale bağlantı (yoksa "harcamadan düşülmedi"), transfer notu;
  "Harcamaya giren" yalnız `spendingAmount`'tan (null → satır yok). Kategori gerekçesi: kullanıcı/kaynak metinleri, fusion'da kanıt türü
  (liste + kart kodu, liste, kart kodu, aynı işyerindeki diğer hareketler, açıklamadaki sözcük, tahmin), kategorisizde "Yeterince emin
  olamadık"; lowConfidence "Tahmini".
- **Kategori değiştir** (D10: soru ve öneri yok): seçenekler `/categories`'ten yöne göre (gider: gider + transfer-giden; gelir: gelir +
  transfer-gelen; iade: gider + transfer + İade), arama kutusu, "Bu işyerinin hepsine uygula" varsayılan kapalı ("Geçmiş işlemlere de
  uygulanır, tek tek değiştirdiklerin korunur."). İyimser güncelleme, hatada geri alınır; `no_rule_key` → "Yalnız bu harekete uygula",
  `transaction_not_found` → liste yenilenir. Sonra "Kaydedildi, N hareket daha güncellendi."; liste dışındaki sorgular hemen ve 30 sn
  sonra tazelenir. Satır yerinde kalır (filtreye artık uymuyorsa soluk + "Bu filtreden çıktı"), diğer satırlar için yapışkan şerit
  "N hareket daha güncellendi · Listeyi yenile"; liste başa kaymaz.
- **Dağılım** `/spending/breakdown`: dönem `donem=bu-ay|gecen-ay|3-ay|yil` (bu ay = 1'i–bugün; geçen ay = bütün ay; 3 ay = bu ay + önceki
  2; yıl = bu ay + önceki 11), gruplama `grup=category|merchant|bank`. Karşılaştırma cümlesi `previous.from/to` + `changePercent`'ten
  (dönem adından değil; yılda yok). Önceki dönem işaretleri ikinci çağrıdan (`previous` aralığı): yalnız bu dönemde olan → işaret yok,
  ekran okuyucuya "önceki dönemde yok"; yalnız öncekinde olan → çubuksuz "bu dönem yok" satırı (0,00 ₺ yazılmaz). Alt kategoriler açılır;
  Kategorisiz sonda, gri, listeye bağlantı; kategori satırı listeye (slug → id), işyeri/banka satırı tıklanmaz (S35). Eksi grup boş çubuk
  + "İadeler harcamayı aştı"; bekleyen, iade ve diğer para birimleri ayrı.
- **Yerleşim**: 1024 px ve üstünde liste solda, sağda "Aralık harcaman" paneli (her zaman bu ayın kategori dağılımı, en çok 5 +
  karşılaştırma + "Tüm dağılım"; soldaki filtreyi izlemez); altında Liste/Dağılım sekmeleri. 360 px'te taşma yok (büyük tutarlar `--n`
  ile küçülür).

### Testler

- Ekran: `hareketler.spec.ts` (liste, imleç, filtre, arama, 650 satırda sınırlı DOM ve uzun görevsiz kaydırma, boş hâller),
  `hareketler.detay.spec.ts` (ayrıntı, geri tuşu, kategori değiştirme, hata kodları, iyimser geri alma), `hareketler.dagilim.spec.ts`;
  yardımcılar `hareketler.destek.ts`. Sahte backend `/transactions` bütün filtreleri ve `c<n>` imlecini, `/categories`,
  `/spending/breakdown`, tek hareket ve `PUT …/category` (hepsine uygula aynı işyeri + yön) uygular. Görüntüler
  `hareketler.goruntu.spec.ts` (`@goruntu`, `tests/ekran/cikti/hareketler-{liste,ayrinti,kategori,dagilim}-{acik,koyu}-{1440,390}.png`).
- Gerçek backend: `hareketler.gercek.spec.ts` (Deniz, kartının olduğu 9002, A): tek hareket düzeltme (diğer satırlar aynı, kural yok), "hepsine uygula" →
  `updated` > 0, kural `/category-rules`'ta, satırlar yeni kategoride, yıllık dağılımda yeni kategori arttı / eski azaldı / toplam aynı;
  kural silinir, bağlantı kaldırılır. `npm run ekran:gercek -- tests/ekran/hareketler.gercek.spec.ts`.

## Kartlar (W5)

İlke aynı: her tutar bir DTO alanı. Limit, kalan borç, kalan asgari ve "sadece asgari ödenirse" faizi `/cards/cycles`, `POST
/cards/recommend` ve `/cards/{id}/payment-plan`'da tek kaynaktan (backend `CardStates`). Kod: `src/lib/kartlar.ts` (tutar ayrıştırma,
yüz ve plan hâlleri, yaklaşık notları), `src/lib/kartIstemcisi.ts`, `src/components/Kartlar/`.

- **Adresler**: `/kartlar`, `/kartlar/{id}` (ekstre ve ödeme seçenekleri; GUID değilse 404, plan 404 → "Bu kart bulunamadı").
- **Kart yüzü** (kredi kartı, sanal değil): sırayla mavi / lacivert, banka logosu ya da rengi yok. Ana rakam kullanılabilir limit
  (`availableLimit`, `limitSource=calculated` → "yaklaşık"; null → "Limit bilinmiyor"); doluluk çubuğu yalnız görsel (`aria-hidden`,
  yüzde yazılmaz). Kalan borç > 0 ise "Kalan borç X" (kısmen ödenmişse "· ekstre Y"). Durum etiketi:

  | Hâl | Koşul | Metin | Renk |
  |---|---|---|---|
  | ekstre yok | `hasStatement=false` | Henüz ekstre yok · ilk kesim X | nötr |
  | gecikme | `overdue` (son ödeme geçti, kalan asgari > 0) | Son ödeme X geçti · asgari ödenmedi | kırmızı |
  | faiz işliyor | son ödeme geçti, `overdue=false`, kalan borç > 0 | … geçti · kalan borca faiz işliyor | nötr |
  | yakın | `daysUntilDue` ≤ 3 | Son ödeme X, bugün / yarın / N gün | kırmızı |
  | uzak | `daysUntilDue` > 3 | Son ödeme X, N gün | nötr |
  | ödendi | kalan borç 0 | Ödendi · sıradaki son ödeme X (ekstre borcu eksi → "fazla ödeme var") | nötr |

- **Sanal kartlar** ayrı küçük listede ("Sanal" etiketi, tutar yok; limit ve borç asıl kartla ortak). **Banka kartları** (`/cards`,
  `kartTipi ≠ K`) ayrı küçük listede: ad ve son 4 hane.
- **Ekstre özetleri** (ekstresi olan her kart): kalan borç, ekstre borcu (farklıysa; eksi → "(fazla ödeme)"), asgari, kalan asgari
  (farklıysa), "Yeni dönem harcaması (bekleyenler dahil)" = `openPeriodKnown` (eksi olabilir, olduğu gibi). Yaklaşık değerler
  (`limitSource`, `minPaymentSource`, `remainingDebtSource`, `nextDatesSource`, `parametersApproximate`) kısa açıklamayla.
- **"Hangi kartla alayım?"** (`POST /cards/recommend`, yalnız kredi kartı varken): tutar Türkçe (6000, 6.000, 6.000,50; "6000.50" belirsiz →
  "Kuruş için virgül kullan"; eksi/0, > 100.000.000, bozuk biçim istemcide hata, istek yok), taksit tek çekim ya da 2–36, tarih bugün..+1
  yıl (varsayılan bugün, gövdede `null`). İstek son değişiklikten 400 ms sonra; anahtar istek gövdesi, eski yanıt yenisinin yerine geçmez.
  Yanıt: kart adı + faizsiz gün, `reason` ve `notes` aynen; tek uygun kartta "Bu kartla alabilirsin" ("en iyi" denmez), birden çokta
  "Önerilen kart" + "Diğer kartlar"; `excluded` kapalı `<details>`; öneri yoksa `explanation`; 400'de backend başlığı.
- **Ekstre ekranı**: büyük rakam kalan borç; altında ekstre borcu, asgari, kalan asgari. Gecikmede kırmızı şerit (`role=alert`), son ödeme
  geçmiş ama asgari ödenmişse nötr "kalan borca faiz işliyor" şeridi. Plan hâlleri:

  | `status` | Başlık | Renk |
  |---|---|---|
  | paid | Bu ekstrenin borcu yok | nötr |
  | full | Tamamını ödeyebilirsin (bir adım `transfer` ise "Aktarımla tamamını ödeyebilirsin") | mavi |
  | full_after_income | Gelir gelince tamamını ödeyebilirsin + "{payFrom} tarihinden sonra öde." | mavi |
  | partial | Tamamı yetmiyor (en çok ödenebilir, kalan, tahmini faiz) | kırmızı |
  | shortfall | Asgari ödeme karşılanamıyor (eksik, tahmini gecikme faizi) | kırmızı |
  | (ekstre yok) | Henüz ekstre yok | nötr |

  `steps` sırayla aynen (aktarım adımı "Aktarım" etiketli), "Ödemeyi bankanın uygulamasından yaparsın; FinCopilot para göndermez." (düğme
  yok). Seçenekler (borç > 0): Tamamını öde (faiz yok), Yalnız asgari (`interestIfMinPaid.total` + açıklaması), Hiç ödeme (tutarsız
  cümle); asgari zaten ödenmişse son ikisi yerine "Asgari ödendi, kalanı sonra" + faiz. KMH ve nakit avans seçenek değil (backend notunda
  "önerilmez"). "Sıradaki ekstre": yeni dönem harcaması, sıradaki kesim, "Sıradaki ekstreye girecek taksitler (kesim X)" =
  `/installments/schedule?months=3`'te kartın 0. dönemi (kesilmiş ekstrenin taksit dökümü yok). "Kart hareketleri" → `/hareketler?kart={id}`.
- **Hata**: her uç kendi bölümünde (cycles → kartlar, `/cards` → banka kartları, öneri, plan, taksitler). Uyarı hedefi:
  `card_due_insufficient` + `payload.cardId` (GUID) → `/kartlar/{cardId}`.
- **Yerleşim**: 1024 px üstü iki sütun (solda kartlar + ekstreler, sağda öneri); altında tek sütun kartlar → öneri → ekstreler. Koyu temada
  lacivert yüz açık çerçeveli. Yüz yazıları beyaz; kontrast ekran testinde ölçülür (≥ 4,5).

### Testler

- Ekran: `kartlar.spec.ts` (yüz hâlleri, 1/2/5 kart, sanal, banka kartı, kart yok, bölüm hataları, öneri: bekleme, geçersiz tutarlar,
  geç yanıt, diğer/elenen, öneri yok, 400; düzen 1440/390, 360 px taşma, açık/koyu kontrast), `kartlar.ekstre.spec.ts` (plan hâlleri,
  aktarım başlığı, gecikme/faiz şeridi, seçenekler, fazla ödeme, ekstre yok, taksitler, 404, uyarı hedefi); yardımcılar `kartlar.destek.ts`.
  Görüntüler `kartlar.goruntu.spec.ts` (`tests/ekran/cikti/kartlar-{liste,ekstre}-{acik,koyu}-{1440,390}.png`).
- Gerçek backend: `kartlar.gercek.spec.ts` (Deniz, 9002): yüzdeki limit ve kalan borç, özetteki kalan borç ve asgari, öneri kartı ve
  faizsiz gün, ekstre ekranındaki kalan borç ve plan hâli API ile aynı; bağlantı kaldırılır.

## Plan (W6)

İstemci para hesaplamaz; her tutar bir DTO alanı (`/forecast`, `/simulate/expense`, `/kmh`). Kodu `src/components/Plan/`, kurallar
`src/lib/plan.ts`.

- **Grafik** (`/forecast?days=30|60|90`, adreste `?gun=`): çubuk = gün sonu toplam ya da seçilen hesabın bakiyesi (`?hesap=`,
  `days[].accounts`), eksiler sıfır çizgisinin altında. Kırmızı çubuk yalnız risk günü: toplam görünümünde toplam eksi (bir hesabın
  eksi olduğu günler eksenin altında küçük kırmızı işaret), hesap görünümünde o hesap eksi; lejant kuralı yazar. Dokunmatikte ipucu
  "Bir güne dokun". Toplam artıdayken hesap eksiye düşüyorsa (Zeynep) bunu ayrıca söyler ve
  "Bu hesabı göster". En düşük gün işaretli, tutar çubukların üstünde ayrı şeritte. Tarih yazıları çubuğun gerçek gününün ortasında
  (dar ekranda 10 günde bir). Fare ya da odak + ok/Home/End ile gün seçilir (bakiye + o günün olayları); ekran okuyucuya tablo.
  760 px altında 60/90 gün 30 günlük çubuk genişliğiyle yatay kayar, bugün başta, "En düşük güne git". Riskler `risks` + `knownRisks`
  (yalnız harcama hızından olan "Bu hızla harcarsan"), notlar ve `explanation` aynen; düzensiz gelirin tahmine girmediği yazılı.
- **Aktarım önerisi** (`transfers`, D20): metin ve adımlar aynen, tablo hesap / bugün / aktarmazsan / aktarırsan (S9 `balances`);
  son iki sütun başlığı dönemi söyler ("30 günde en düşük"), tutar dönemden bağımsız. `shortfall > 0` ayrı şeritte. Düğme yok,
  "bankanın uygulamasından".
- **Bu harcamayı kaldırır mıyım?** (`POST /simulate/expense`, kaydetmez): tek seferlik / taksitli (2–36) / aylık, tutar W5'in
  `TutarAlani`'yla. Önce cevap (`verdictText`, renk `verdict`'ten: can / strained / already_negative / cannot), sonra kart, harcamasız ↔
  harcamayla (en düşük, günlük limit, eksiye düşme), aylar (kaba tahmin italik + etiket), ödemeler, notlar, açıklama. 400/404 başlığı
  formda; diğer hatalar bölüm hatası.
- **KMH** (`/kmh`): Plan'da özet (şu an eksi hesaplar, son 12 ay ödenen faiz, "Detay"). `/plan/kmh`: `paidTotal` ve dönemi; şu an
  KMH'deki hesapta borç, kaç gündür eksi, bu dönem tahmini faiz, `rescue` metni + adımları; geçmiş dönemler bankanın tahakkuku
  (`actual`) varsa o, yoksa "Tahmini"; `approximate` ve `note`; formül açılır; KMH limiti bilinmiyor (S33). Hiç kullanmamışsa kısa metin.
- **Uyarı hedefleri**: `negative_forecast` → `/plan?hesap={accountId}` (yoksa `/plan`), `kmh_in_use` → `/plan/kmh`; Bugün'deki
  "Çözümü gör" ve para çizgisindeki karşılanmayan ödeme etiketi aynı yere.
- **Hâller**: banka yok, TL vadesiz hesap yok, yalnız döviz hesabı, düzenli gelir yok (not), hepsi artı, toplam eksi (aktarım çözmez),
  tek hesap eksi, uç hatası (tahmin → bölüm hatası + tekrar; KMH → yalnız özet). Dar kapta tablolar satır kartına döner.

### Testler

- Birim: `plan.test.ts` (risk kuralı, en düşük, ölçek, eksen yazıları, adres, aktarım satırları, cevap hâli, KMH hâli).
- Ekran: `plan.spec.ts` (grafik hâlleri, gün seçimi, eksen hizası, 60/90 kaydırma, aktarım, simülasyon cevapları ve hataları, KMH
  özet/ayrıntı, hâller, uyarı hedefleri, 1440/390/360 taşma); yardımcılar `plan.destek.ts`. Görüntüler `plan.goruntu.spec.ts`
  (`tests/ekran/cikti/plan-{plan,kmh}-{acik,koyu}-{1440,390}.png`).
- Gerçek backend: `plan.gercek.spec.ts` (Deniz, 9001 + 9002): grafiğin en düşük günü/tutarı, aktarım tutarları ve 18.000 TL 6 taksit
  cevabı API ile aynı; bağlantılar kaldırılır.

## Takvim (W7)

İstemci para hesaplamaz (`/obligations`, `/forecast`, `/installments/schedule`, `/recurring`). Kodu `src/components/Takvim/`,
kurallar `src/lib/takvim.ts`, yazma uçları `src/lib/takvimIstemcisi.ts`. Bağlantı kapısı (banka yok / kapalı / ilk eşitleme) Plan'la
ortak `BaglantiKapisi`. 1440'ta mock'un iki sütunu (solda ödemeler, sağda taksitler + düzenli ödemeler), 760 px altında alt alta.

- **Önümüzdeki ödemeler** (`/obligations?days=30|60|90`, adreste `?gun=`; gelirler `/forecast` `income` olaylarından): dikey çizgi, gün
  başına tarih. Durum metni ve rengi Bugün'ün para çizgisiyle aynı (`yukumlulukOlayi`); karşılanmayan (KMH/eksik) → `/plan?hesap=`, kart
  ödemesi → `/kartlar/{id}`. Başlıkta `totalKnown`. Kartla ödenen abonelikler ayrı satır değil, kartın son ödemesinin içinde (backend).
- **Taksit takvimi** (`/installments/schedule?months=6`): ay çubukları `months[].total` (yükseklik yalnız görsel), altında alışverişler
  bir kez ("3/6 · kalan X · kart", aylık tutar), `unexplained` fark + notu ve `notes`; taksit yoksa kısa metin.
- **Düzenli ödemeler** (`/recurring?includeRejected=true`): gelirler, giderler, kendi hesabına aktarım (sakin; `inForecast=false` ise
  "Tahmine girmiyor"), reddedilenler kapalı listede "Geri al" (`action: restore`). Otomatik bulunana soru yok (D10), etiket: Otomatik
  bulundu / Elle eklendi / Onaylı / Fiyat arttı (kırmızı, eski → yeni) / Tutarı değişken (tahmin tutarı) / Beklenen tarih geçti.
  Satıra dokununca pencere (adreste `?kalem=`): ad, tür, tutar (yalnız değişen alan gider); "Bu düzenli değil" (reject) ya da elle
  eklenmişse "Sil"; kendi aktarımında düzenleme yok. "Ekle": ad, tür (yön türden varsayılır, değiştirilebilir), tutar, sıklık ("Her ay"
  = `periodDays` 30; ay günü korunur, RecurringSchedule), sonraki tarih (bugünden önce olamaz). Her kayıttan sonra bağlantılar dışındaki
  bütün sorgular tazelenir (Bugün'ün günlük limiti, Plan, Takvim).
- **Uyarı hedefleri**: `subscription_price_increase` ("Aboneliği gör") ve `salary_missing` ("Maaşı gör") → `/takvim?kalem={itemId}`.

### Testler

- Birim: `takvim.test.ts` (adres, olay sırası ve hedefleri, taksit yardımcıları, gruplar, etiketler, sıklık, form denetimi).
- Ekran: `takvim.spec.ts` (9: ana akış, ekle, düzenle, reddet + geri al, sil + kendi aktarımı, bölüm/kayıt hatası, boş hâller, uyarı
  hedefi, 390 px taşma); yardımcılar `takvim.destek.ts`; sahte backend `/recurring` PUT/POST/DELETE backend kurallarıyla. Görüntüler
  `takvim.goruntu.spec.ts` (`tests/ekran/cikti/takvim-{takvim,kalem}-{acik,koyu}-{1440,390}.png`).
- Gerçek backend: `takvim.gercek.spec.ts` (Deniz, 9001 + 9002): elle 3.000 TL gider eklenince `/safe-to-spend` `reserved` 3.000 artar
  ve Bugün yeni limiti gösterir; silinince eski değer; bağlantılar kaldırılır.

## Hesap (W8)

Kodu `src/components/Hesap/`, kurallar `src/lib/hesap.ts`, yazma uçları `src/lib/hesapIstemcisi.ts`. Mock "ben" (web): profil
satırı, iki sütun (solda bağlı bankalar, sağda kategori kuralları + hesap), 760 px altında alt alta.

- **Bağlı bankalar** (`/consents`): banka başına bir satır, bağlı izin (K) öncelikli (D23: yenileme beklerken ya da bankada
  reddedilince banka bağlı kalır; `bankaBaglantilari` W2 listesinde de böyle). Satırda izin bitişi ya da "N gün sonra bitiyor" + son
  eşitleme (`syncedUntil`, bankanın bütün izinlerinden). 7 gün ve altı: kırmızı "N gün kaldı" + "İzni yenile". Onay bekleyen ilk
  bağlantı "Devam et" (W2 listesine). Kapanan bağlantılar kapalı listede (yalnız açık bağlantısı kalmayan bankalar; "Yeniden bağla").
  "Banka ekle" → `/banka`.
- **Bankanın izni** (pencere, adreste `?banka={hhsKod}`): bitiş + kalan gün, son eşitleme, izin verildi (`createdAt`), erişim "yalnız
  okuma", izinler sade Türkçe (`IZIN_ADLARI`, kod görünmez), o bankanın hesapları ve kartları (`/accounts`, `/cards`, `hhsKod` ile).
  - "İzni yenile": W2 onay akışı `yenile` ile (BFF `POST /consents` `renew: true`, bayrak şifreli `fc_riza`'da). Banka uygulaması
    (A) ya da sayfası (Y); dönüş eşitleme ekranı yerine `/hesap?banka=…&yenileme=tamam|iptal`. Bağlıysa "İznin {tarih} tarihine
    kadar yenilendi." ya da "Yenileme tamamlanmadı. Eski iznin devam ediyor."; bağlı izin kalmadıysa "Bağlantı koptu…". Onay verilip
    jeton alınamazsa (banka onayla eski izni kapatır) dönüş ekranı "Bağlantı koptu" + "Yeniden bağla".
  - "Bağlantıyı kaldır" (kırmızı, onay adımı): yeni veri gelmez, izin iptal edilir; hesaplar günlük limitten, tahminden, ödeme
    planından çıkar; kaydedilmiş geçmiş silinmez, yeniden bağlanınca geri gelir (D23). Sonra bütün sorgular tazelenir.
- **Kategori kuralların** (`/category-rules`): ad, kategori, işyeri / kişi / açıklama (`keyType`), gelen yönde "gelen", etkilenen
  hareket sayısı (`rows`). "Sil" → "{ad} kuralı silindi. N hareket otomatik kategoriye döndü." (`reset`); sonra hareketler, dağılım,
  düzenli kalemler tazelenir. Kural yoksa kısa metin. Soru yok (D10).
- **Hesap**: ad, telefon, maskeli T.C. kimlik no (salt okunur, `/me`); PIN → mevcut SMS ile sıfırlama akışı (`/pin-sifirla` oturum
  açıkken de açılır; sonunda bütün oturumlar kapanır, ekranda yazılı; yeni uç yok). Bildirimler `<Yakinda>` (göstermelik, kaydetmez;
  S3), görünüm, oturum (çıkış, S13).
- **Uyarı hedefleri**: `consent_expiring` → `/hesap?banka={hhsKod}` ("İzni yenile"). Kimlik düzeltmede `tckn_change_blocked`
  mesajının yanında "Bağlı bankalarına git" (`/hesap#bagli-bankalar`, S23).
- Menü 390 px'te yana kayar; sayfa açılınca seçili sekme görünür alana getirilir (yalnız menünün `scrollLeft`'i, sayfa kaymaz).

### Testler

- Birim: `hesap.test.ts` (gruplar, kalan gün, eşitleme metni, izin adları, yenileme mesajı, kural metinleri, telefon, menü kaydırma);
  `banka.test.ts` (K öncelikli banka, `baslat` `yenile` → `renew` + çerez bayrağı, yeni izin K olunca eski I/01); `uyarilar.test.ts`.
- Ekran: `hesap.spec.ts` (9: liste, uyarıdan ayrıntı, yenile Y, bankada vazgeç, yenile A, kaldır + tazeleme, kural sil, bölüm hatası,
  390 px taşma + seçili sekme); sahte backend `renew`, eski izni kapatma, `GET/DELETE /category-rules`. Görüntüler `hesap.goruntu.spec.ts`
  (`tests/ekran/cikti/hesap-{hesap,banka}-{acik,koyu}-{1440,390}.png`).
- Gerçek backend: `hesap.gercek.spec.ts` (Deniz, 9002): bağla → bir hareketin kategorisi elle → Hesap'tan izni yenile (önceki her
  hareket aynı kimlikle, hesap/kart kimlikleri ve düzeltme aynı, eski izin I/01) → kaldır → kapanan listeden yeniden bağla (geçmiş
  geri gelir) → sonda kaldırılır.

## Cila (W9)

Yeni özellik yok; bütün ekranlar açık/koyu tema, 1440 / 768 / 390 px, klavye ve ekran okuyucuyla gezildi.

- **Kontrast**: `--mavi-yazi` açık temada `#2563d6` (beyazda 5,5, mavi zeminde 4,8:1); Takvim'deki sakin kalemler `opacity`
  yerine `--ikincil`. Bankalar listesinde düğmenin adı görünen adla başlar ("Anadolu Bank ayrıntısı").
- **Pencereler** (`Pencere.tsx`): kapanınca odak açan öğeye döner (pencere adrese bağlı olduğu için açan öğe sayfa düzeyinde
  izlenir; StrictMode'un çift temizliği yok sayılır). Gövde kaydırılabiliyorsa altta gölge ve "Devamı aşağıda" düğmesi var
  (bankanın izninde "Bağlantıyı kaldır" ilk ekranda görünmüyordu).
- **Hata hâlleri**: kodsuz 5xx'te ASP.NET'in İngilizce başlığı yerine "Bir şeyler ters gitti. Biraz sonra tekrar dene.";
  Kartlar, KMH, ekstre, öneri, simülasyon ve kategori penceresinde hata metni. Banka bağlı değilken Hareketler, Dağılım, Kartlar
  ve KMH de "Banka bağla" der (`BaglantiKapisi`, beklerken iskelet).
- **Bugün**: 768 px'te son hareketler kapsayıcı genişliğine göre iki satıra geçer (sözcükler bölünmüyordu). Kart borcu
  `/overview.cardDebt` = sanal olmayan kartlarda kalan borç + yeni dönem (Kartlar ile aynı kaynak, S39); gelecek taksit varsa
  altında "Gelecek taksitler hariç" → `/takvim#taksitler`.
- **Tarih**: yıl gerektiğinde ekranın kendi metinleri "28 Haziran 2027" (`gunAyYil`; banka listesi, Hesap, dönem metni).
  Backend metinleri hâlâ "05.01.2027" / "TL" (S57, mobilden önce karar).

### Testler

- `erisilebilirlik.spec.ts` (2: açık, koyu): 16 ekran × 1440 ve 390 px, sayfada tek görünür h1, `@axe-core/playwright`
  (WCAG 2.1 A/AA) serious/critical bulgu 0.
- `klavye.spec.ts`: hareket ayrıntısı, bankanın izni, düzenli kalem; Tab açan öğeye ulaşır ve odak görünür, Enter açar, Tab
  pencerenin arkasına geçmez, Esc kapatır, odak açan öğeye döner.
- `hatalar.spec.ts`: 9 ekranda kodsuz 500 (İngilizce başlık görünmez), Plan ve Takvim'de bağlantı kopması, banka yokken
  "Banka bağla".
- `senaryo.spec.ts`: kayıt → banka bağla → Bugün → kategori düzelt → kart önerisi → harcama denemesi → düzenli ödeme ekle →
  izni yenile → çıkış; konsolda hata yok. Aynısı gerçek ortamda Deniz'le `senaryo.gercek.spec.ts` (9002; elle eklenen kalem
  silinir, bağlantı Hesap'tan kaldırılır).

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
- Kayıt/sıfırlamadaki PIN kutuları `type=text` + `-webkit-text-security: disc`: Chrome'da parola kaydetme önerisi çıkmıyor, ama ekran
  okuyucunun (NVDA/VoiceOver) maskeli metin kutusunda haneyi mi yoksa "nokta"yı mı okuduğu elle denenmedi. Desteklemeyen tarayıcıda
  `type=password`'e düşer (o zaman kaydetme önerisi çıkabilir). Firefox ve Safari'de elle denenmeli.
- Chrome'un `Cache-Control: no-store` sayfaları da geri/ileri önbelleğe alma denemesi var (çerez değişince almıyor); çıkış ve kilitte
  çerez değiştiği için sorun beklenmiyor, ayrıca sayfa önbelleğe girerken içerik gizleniyor. Safari/Firefox'ta elle denenmeli.
