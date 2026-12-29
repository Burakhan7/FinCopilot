# Mobil için notlar (web W0–W9'dan, 30.12.2026)

Mobil istemci (Flutter) web'le aynı uçları ve aynı metinleri kullanır. Kaynak kod: `web/src/lib/*.ts` (saf fonksiyonlar, birim
testli). Burada mobilin bilmesi gerekenler var; ayrıntılar [web/README.md](../web/README.md) ve
[sonraya-kalanlar.md](sonraya-kalanlar.md).

## 1. Ortak kurallar

- **İstemci para hesaplamaz.** Ekrandaki her tutar bir DTO alanıdır; toplama, çıkarma ve bölme yapılmaz. Kırılım
  toplamları da backend'den gelir.
- **Başlık ve açıklama metinleri backend'den aynen** gösterilir: uyarı `title`/`message`, plan adımları, `explanation`,
  `verdictText`. İstemci yalnız kısa durum etiketlerini kendisi yazar (aşağıda).
- **Soru yok (D10).** Kategori ya da "düzenli mi?" sorulmaz. Otomatik bulunan kalemde yalnız "Otomatik bulundu" etiketi
  var. Düzeltme her zaman kullanıcının kendi isteğiyle yapılır.
- **Kırmızı yalnız risk için** kullanılır: eksiye düşme, eksik tutar, KMH, gecikme, son ödemeye ≤ 3 gün. Bilgi maviyle,
  nötr bilgi griyle gösterilir. Renk tek başına anlam taşımaz, yanında her zaman metin olur.
- **"Yakında"** olan yerler tıklanmaz, hepsi aynı görünür (soluk + "Yakında" etiketi). Şu an üç yer var: hareket sayacı
  (ilk eşitleme), "Bekleyen" ve "Transferler" filtreleri, bildirim ayarları.

## 2. Para ve tarih biçimi

| Ne | Biçim | Örnek |
|---|---|---|
| Tutar | tr-TR, 2 kuruş, bölünmez boşluk + ₺; eksi işareti U+2212 | `1.250,50 ₺`, `−300,00 ₺` |
| Hareket tutarı | API tutarı hep artıdır; yön B ise "−", A ise "+" | `−89,90 ₺` |
| TL dışı | Kodla yazılır, çevrilmez, TL toplamına girmez | `120,00 USD` |
| Tarih | Gün + ay adı; yıl yalnız gerektiğinde | `4 Ocak`, `28 Haziran 2027` |
| Saat | İstanbul saati | `10:42`, `4 Ocak 10:42` |
| Tarih (DateOnly) | `"2027-01-04"` gün kaymadan gösterilir (UTC'ye çevrilmez) | |
| Tutar girişi | Kuruş virgülle; `6000.50` → "Kuruş için virgül kullan" | `6.000,50` |

Backend metinleri bugün `1.234,56 TL` ve `05.01.2027` yazıyor (S32/S57). Bu yüzden ekranın kendi yazdığı biçimle yan yana
farklı görünüyor. Mobilden önce karar verilecek.

## 3. Ekran → uçlar

| Ekran | Uçlar |
|---|---|
| Giriş | `POST /auth/otp`, `/auth/otp/verify` (bilet), `/auth/register`, `/auth/login`, `/auth/unlock`, `/auth/pin/reset`, `/auth/refresh`, `/auth/logout`, `GET /me` |
| Banka bağlama | `GET /banks`, `PUT /me/tckn`, `POST /consents` (`gkdYontem` A/Y, `redirectUri`), `GET /consents/{id}`, `POST /consents/{id}/callback`, ilk eşitleme: `GET /consents` (`lastSync`), `/accounts`, `/cards`, `/recurring` |
| Bugün | `GET /overview`, `/safe-to-spend`, `/obligations?days=min(90, days−1)`, `/forecast?days=30\|60\|90` (gelir olayları), `/alerts`, `/transactions?limit=6`, `/consents` |
| Uyarılar | `GET /alerts?include=resolved`, `PUT /alerts/{id}/read` |
| Hareketler | `GET /transactions` (imleç, 50'şer), `/transactions/{kind}/{id}`, `PUT …/category`, `/categories`, `/spending/breakdown`, `/accounts`, `/cards` |
| Kartlar | `GET /cards/cycles`, `/cards` (banka kartları), `POST /cards/recommend`, `GET /cards/{id}/payment-plan`, `/installments/schedule` |
| Plan | `GET /forecast?days=`, `POST /simulate/expense` (kaydetmez), `GET /kmh` |
| Takvim | `GET /obligations?days=30\|60\|90`, `/forecast`, `/installments/schedule?months=6`, `/recurring?includeRejected=true`, `POST/PUT/DELETE /recurring` (`action: "restore"`) |
| Hesap | `GET /me`, `/consents`, `DELETE /consents/{id}`, `POST /consents` `renew: true`, `GET/DELETE /category-rules` |
| Üst çubuk | `POST /sync` (`skipped` → "Az önce güncellendi"), `GET /consents` (son eşitleme = onaylı bankaların en eski `syncedUntil`'i), okunmamış uyarı sayısı |

Eşitleme bitince bütün sorgular tazelenir, 30 sn sonra bir kez daha (S30: kategorizasyonun bittiği bilinmiyor).

## 4. Durum etiketleri (istemcinin yazdığı metinler)

**Günlük limit** (`limitHali`): `deficit > 0` ve `reserved > cashStartOfDay` → açık, kırmızı, "bütçe açığı"; yalnız güvenlik
payı eksikse "Bugün için harcama payı kalmadı" (kırmızı değil); `spentToday > dailyLimit` → aşıldı (nötr); harcama yok.
Gün cümlesi `paydaySource`'a göre: salary "Maaşa N gün var.", setting "(maaş günü ayarından)", transfer_in "Sonraki
düzenli gelirine N gün var.", rolling_30 "Düzenli gelir bulunamadı; limit önümüzdeki N güne bölündü."

**Ödeme karşılama** (`coverage`): covered → metin yok · covered_after_income "Gelirle karşılanır" · unknown_account
"Hesabı bilinmiyor" · kmh "KMH limitin yeterse ~X faiz" (kırmızı) · short "X eksik" (kırmızı).

**Kart yüzü:** ekstre yok · gecikme (`overdue`, kırmızı) · son ödeme geçti, asgari ödendi → "Kalan borca faiz işliyor"
(nötr) · son ödemeye ≤ 3 gün (kırmızı) · uzak · "Ödendi" (fazla ödemede eksi ekstre). Kartlar sırayla mavi/lacivert,
banka rengi ya da logo yok. Sanal kartlar ayrı küçük listede.

**Ödeme planı** (`status`): paid "Bu ekstrenin borcu yok" · full "Tamamını ödeyebilirsin" (adımda aktarım varsa
"Aktarımla…") · full_after_income "Gelir gelince…" · partial "Tamamı yetmiyor" (kırmızı) · shortfall "Asgari ödeme
karşılanamıyor" (kırmızı). KMH ve nakit avans seçenek olarak sunulmaz.

**Simülasyon** (`verdict`): can · strained · already_negative · cannot (kırmızı yalnız bunda). Metin `verdictText`'ten.

**Düzenli kalem:** etiketler "Fiyat arttı" (kırmızı, "X yerine Y"), "Otomatik bulundu", "Elle eklendi", "Onaylı",
"Tutarı değişken" ("Tahminde X"), "Beklenen tarih geçti". Türler: Abonelik, Kira, Aidat, Fatura, Kredi taksiti, Vergi ve
SGK, Maaş, Kişiden gelen para, Kişiye giden para, Kendi hesabına aktarım (yalnız tespitten, elle eklenmez), Diğer. Yön
türden gelir (maaş ve kişiden gelen para A, diğerleri B).

**Bağlantı:** izin bitişine ≤ 7 gün → kırmızı "N gün sonra" + "İzni yenile". Kapanış nedenleri: S "süresi dolmuş" · 03
"Bağlantıyı sen kaldırdın…" · 01 "Yerine yeni bir izin istendi." · 08 kimlik uyuşmadı (→ kimlik düzeltme) · 13 "vazgeçtin" ·
09 "hesap ya da kart bulunamadı" · 04/05/06 "Onay süresi doldu." İzin kodları sade Türkçe ("Hesap hareketlerin", "Kart
ayrıntıları (limit, ekstre, son ödeme)"…); kod ekranda görünmez.

**Kategori gerekçesi** `categorySource` + `categoryEvidence`'tan sabit metin (`web/src/lib/kategoriNedeni.ts`);
`categoryReason` ayrıştırılmaz. Kategorisiz satır gri "Kategorisiz", soru yok.

## 5. Uyarı hedefleri ("Çözümü gör")

| Tip | Hedef | Düğme |
|---|---|---|
| `card_due_insufficient` | Kartın ödeme planı (`payload.cardId`) | Çözümü gör |
| `negative_forecast` | Plan, hesap seçili (`payload.accountId`; yoksa toplam) | Çözümü gör |
| `kmh_in_use` | KMH ayrıntısı | Çözümü gör |
| `subscription_price_increase` / `salary_missing` | Takvim, kalem penceresi açık (`payload.itemId`) | Aboneliği gör / Maaşı gör |
| `consent_expiring` | Hesap, bankanın izni açık (`payload.hhsKod`) | İzni yenile |
| diğer | Uyarılar ekranında o uyarı | Ayrıntıyı gör |

Gruplar: warning/critical "Şimdi ilgilen", info "Bilgi", çözülenler "Kapananlar". Öne çıkan uyarı en yüksek şiddetli, sonra
en yeni olandır. Ekranda görünen okunmamış uyarılar tek tek okundu yapılır.

## 6. Hata hâlleri

Her bölüm kendi hatasını gösterir: ne olduğu + "Tekrar dene". Sayfanın geri kalanı çalışmaya devam eder. Metinler:
- Kodlu hata → backend `title` aynen; doğrulama hatasında ilk alan mesajı.
- Kodsuz 5xx → "Bir şeyler ters gitti. Biraz sonra tekrar dene." (ASP.NET'in İngilizce başlığı gösterilmez).
- Backend kapalı (`backend_unavailable`) → "Sunucuya şu an ulaşılamıyor. Biraz sonra tekrar dene."; ağ yoksa "Bağlantı kurulamadı. İnternet
  bağlantını kontrol et."
- Oturum düştü → giriş ekranı. Kilit (5 dk hareketsizlik) → PIN ile açılır ve geldiği ekrana döner.
- Banka yok → her ekranda "Banka bağla" bağlantısı (Uyarılar ve Hesap hariç). İlk eşitleme sürerken ekranın kendi cümlesi
  gösterilir ("Kartların ve ekstrelerin eşitleme bitince görünür.").
- Boş veri → kısa metin ("Önümüzdeki 6 ayda kartlarına düşecek taksit yok.").

## 7. İzin yenileme (D23)

1. Hesap → bankanın izni → "İzni yenile": `POST /consents { hhsKod, renew: true, gkdYontem, redirectUri }`. Önce A
   (bankanın uygulaması) denenir; `decoupled_not_supported` dönerse bir kez Y'ye (bankanın sayfası) geçilir.
2. Onaya kadar **eski izin çalışır** (K); yeni izin B/Y bekler. Bankada vazgeçilirse ya da süre dolarsa eski izin aynen
   kalır: "Yenileme tamamlanmadı. Eski iznin devam ediyor."
3. Onayda backend tek transaction'da hesap/kart satırlarını yeni izne taşır (kimlikler aynı, geçmiş ve düzeltmeler
   korunur), jetonu kaydeder ve yeni izni K yapar. Eski izin I/01 olur. Ekranda "İznin 28 Haziran 2027 tarihine kadar
   yenilendi." yazar.
4. Yeni izin K değilse ve eski izin de kapanmışsa: "Bağlantı koptu: … Kaydedilmiş geçmişin silinmedi; yeniden bağlayınca geri
   gelir." + "Yeniden bağla" (aynı akış, `renew` olmadan).
5. Kaldırılan ya da süresi dolan bankayı yeniden bağlamak da aynı satırları geri getirir (çift kayıt olmaz).

Mobilde dönüş deep link'le olur (`fincopilot://gkd-donus`). Web'de dönüş kodları BFF'de çereze alınıp adresten silinir;
mobilde de kodlar loga ve kalıcı depoya yazılmamalı.
