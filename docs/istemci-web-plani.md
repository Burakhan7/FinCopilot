# FinCopilot istemci planı: önce web, sonra mobil

Tarih: 27.12.2026 · Tasarım: `docs/tasarim/mock.html` (tarayıcıda açılır, 25 ekran, web ve mobil, açık ve koyu tema)
Sonraya kalanlar: `docs/sonraya-kalanlar.md`

## 1. Kararlar

| No | Konu | Karar | Durum |
|---|---|---|---|
| C1 | Web | Ayrı istemci: Next.js (App Router) + TypeScript, `web/` klasörü | Burakhan, 27.12 |
| C2 | Mobil | Flutter + Riverpod kalır (`mobile/`). Web bitene kadar dokunulmaz | Burakhan, 27.12 |
| C3 | Sıra | Önce web'in tamamı, sonra mobil | Burakhan, 27.12 |
| C4 | Soru sorma | "Senden bekleyenler" listesi, "düzenli mi?" sorusu ve kategori sorusu yok (D10 geçerli). Düzeltme yalnız kullanıcı kendisi satıra dokununca. Konu sonra konuşulacak | Burakhan, 27.12 |
| C5 | Backend'de olmayan özellik | Örnek veriyle durur, tıklanmaz, "Yakında" etiketi taşır | Burakhan, 27.12 |
| C6 | Oturum | Token tarayıcı koduna hiç inmez: Next.js sunucusu arada durur (BFF), `httpOnly` çerez tutar | Öneri |
| C7 | Stil | CSS değişkenleri + CSS Modules. Hazır bileşen kütüphanesi yok; mock'un CSS'i kaynak | Öneri |
| C8 | Veri çekme | TanStack Query | Öneri |
| C9 | API tipleri | `/openapi/v1.json`'dan otomatik üretilir (`openapi-typescript`), elle yazılmaz | Öneri |
| C10 | Grafik | Kütüphane yok; çubuklar ve para çizgisi kendi bileşenimiz | Öneri |
| C11 | Test | Vitest + Testing Library (bileşen), Playwright (uçtan uca) | Öneri |

"Öneri" satırları W0 promptu gönderilince onaylanmış sayılır.

## 2. Değişmeyen kurallar

1. **Backend hesaplar, istemci gösterir.** İstemci para toplamaz, faiz veya limit hesaplamaz. Gereken sayı DTO'da yoksa dur ve sor.
2. **Mock'taki veriler örnektir**, birbirini tutmayabilir. Mock'tan yerleşim, metin tonu ve görünüm alınır; sayı ve iş kuralı alınmaz.
3. **Para gönderme düğmesi yok.** Backend yalnız okur. Aktarım ve ödeme önerilerinde "bankanın uygulamasından yaparsın" yazar.
4. **Kırmızı yalnız risk ve silme demektir.** Kart yüzü, kategori ve normal gider kırmızı olmaz.
5. Her ekranın dört hâli yapılır: yükleniyor, boş, hata, dolu.
6. Göstermelik her alan tek bileşenden geçer (`<Yakinda>`) ve verisi tek dosyada durur (`web/src/lib/gostermelik.ts`). Backend gelince o dosyadan silinir.
7. Metinler Türkçe; backend'in `explanation`, `text`, `title` alanları aynen gösterilir, istemcide yeniden yazılmaz.
8. Tutar biçimi `1.250,00 ₺`, eksi işareti `−`, rakamlar eş genişlikte (`tabular-nums`). Saat dilimi Europe/Istanbul.

## 3. Tasarım değerleri

Yazı tipi: **Archivo** (genişlik ekseni kullanılır: başlıklar ve büyük tutarlar `font-stretch: 125%`, ağırlık 800). `next/font` ile projeden sunulur.

| Ad | Açık | Koyu |
|---|---|---|
| zemin | `#FFFFFF` | `#0B1220` |
| kart zemini | `#FFFFFF` | `#131C2E` |
| yazı | `#10203A` | `#E8EDF5` |
| ikincil yazı | `#53617A` | `#A3AEC2` |
| çizgi | `#E5EBF5` | `#26324A` |
| mavi (düğme, çubuk) | `#2B6BE4` | `#2B6BE4` |
| mavi yazı/bağlantı | `#2B6BE4` | `#8AB0F7` |
| açık mavi zemin | `#E8F0FE` | `#17284A` |
| kırmızı (dolgu) | `#D92B55` | `#D92B55` |
| kırmızı yazı | `#D92B55` | `#FF7A95` |
| kırmızı etiket yazısı / zemini | `#B4183F` / `#FDE9EE` | `#FF9AAF` / `#3A1624` |
| lacivert (ikinci kart) | `#10203A` | `#2A3A5E` |

Düzen: en geniş içerik 1180 px; sütunlar 760 px'in altında alt alta geçer. Menü üstte: Bugün, Hareketler, Kartlar, Plan, Takvim, Hesap. Seçili sayfanın altında elle çizilmiş çizgi. En küçük destek genişliği 360 px.

## 4. Oturum (W0–W1'in kritik kısmı)

Backend refresh token'ı her kullanımda değiştirir. **Eski token ikinci kez gelirse çalınmış sayılır ve oturum kapanır** (`SessionIssuer.ResolveAsync`, `reuse_detected`). Web'de bir sayfa aynı anda 4–5 istek attığı için:

- Tarayıcı yalnız `/api/...` (Next.js sunucusu) ile konuşur; o da .NET API'ye iletir.
- Access ve refresh token `httpOnly`, `SameSite=Lax`, üretimde `Secure` çerezde. `Strict` olmaz: bankadan dönüşte çerez gelmez.
- **Yenileme tek uçuş:** aynı refresh token için aynı anda tek `/auth/refresh` çağrısı; bekleyenler onun sonucunu paylaşır, sonuç kısa süre saklanır. Testi: süresi dolmuş token ile 10 eşzamanlı istek → 1 yenileme, 10 başarılı yanıt.
- Durum değiştiren isteklerde `Origin` kontrolü.
- Kilit: 5 dakika işlem yapılmazsa ve tarayıcı yeniden açılınca PIN istenir (`/auth/unlock`). Kilitliyken BFF veri isteklerini reddeder ve yenileme yapmaz.
- Cihaz kimliği kalıcı çerezde; `platform: "web"`. Çıkışta oturum silinir, cihaz kimliği kalır.

Bankadan dönüş adresi: `http://localhost:3000/gkd-donus`. Backend tam eşleşme arar, `appsettings.Development.json` → `Hhs:AllowedRedirectUris` listesine eklenmeli.

## 5. Adımlar

Her adım ayrı commit. Bitti demek için: testler geçti, gerçek backend + Mock HHS ile denendi, 1440 / 768 / 390 px ekran görüntüsü mock ile karşılaştırıldı, yatay taşma yok.

| Adım | İçerik | Uçlar |
|---|---|---|
| ✅ **W0** İskelet | `web/`, tasarım değerleri, Archivo, üst menü kabuğu, BFF vekili ve tek uçuşlu yenileme, API tipleri, `<Yakinda>`, CI işi, `dev-baslat.ps1` satırı | `/health` |
| ✅ **W1** Giriş | Karşılama, telefon, SMS kodu, ad + PIN, PIN ile giriş, PIN sıfırlama, kilit, çıkış | `/auth/*`, `/me` |
| ✅ **W2** Banka bağlama | Banka seç, T.C. kimlik no, bankada onay (yönlendirmeli ve banka uygulamasından), dönüş, ilk eşitleme | `/banks`, `/me/tckn`, `/consents*`, `/sync` |
| ✅ **W3** Bugün | Günlük limit, "Nasıl hesaplandı?", para çizgisi, öne çıkan uyarı, diğer uyarılar, son hareketler; Uyarılar ekranı | `/overview`, `/safe-to-spend`, `/obligations`, `/alerts*`, `/transactions` |
| ✅ **W4** Hareketler | Liste (imleçli), arama, filtreler, hareket detayı, kategori değiştirme, dağılım | `/transactions*`, `/categories`, `/spending/breakdown`, `/accounts`, `/cards` |
| ✅ **W5** Kartlar | Kart yüzleri, "Hangi kartla alayım?", ekstre ve ödeme seçenekleri | `/cards/cycles`, `/cards/recommend`, `/cards/{id}/payment-plan`, `/installments/schedule` |
| ✅ **W6** Plan | 30 günlük grafik, aktarım önerisi, harcama denemesi, KMH detayı | `/forecast`, `/simulate/expense`, `/kmh` |
| ✅ **W7** Takvim | Dikey ödeme çizgisi, taksit takvimi, düzenli ödemeler (ekle, düzenle, sil) | `/obligations`, `/installments/schedule`, `/recurring*` |
| ✅ **W8** Hesap | Bankalar, izin detayı, yenileme, kaldırma, kategori kuralları, profil, bildirim ayarları (göstermelik) | `/me`, `/consents*`, `/category-rules*` |
| ✅ **W9** Cila | Koyu tema turu, klavye ve ekran okuyucu, hata hâlleri, baştan sona Playwright senaryosu, etiket `v0.6-web` | hepsi |
| **M0…** Mobil | Web bitince ayrı plan: Android klasörü, yeni tema, aynı ekranlar | aynı uçlar |

**Durum (30.12.2026):** W0–W9 bitti (tarihler [yol-plani.md](yol-plani.md) "Gerçekleşen"). Mobile aktarılacak metinler, durum
etiketleri, uyarı hedefleri, biçimler ve ekran ↔ uç eşlemesi: [mobil-icin-notlar.md](mobil-icin-notlar.md). Kalan işler:
[sonraya-kalanlar.md](sonraya-kalanlar.md) başındaki üç grup.

## 6. Ekranlarda dikkat edilecekler

**W1**
- SMS kodu 3 dakika geçerli, yeniden gönderme 60 saniyede bir. `VerifyOtpResult.registered` kayıt mı giriş mi olduğunu söyler.
- 5 yanlış PIN → 15 dakika bekleme. Yüz tanıma web'de gösterilmez, mobilde gelecek.
- ✅ 28.12.2026: akış BFF'de şifreli çerezde (numara/challengeId/bilet tarayıcıya inmez), kayıtta PIN iki kez, kayıt ve sıfırlamada kutu
  + "Devam et", tuş takımı yalnız giriş ve kilitte, "Başka hesapla gir" çıkış onayıyla; sayfa kapısı `proxy.ts` (yalnız çerez),
  oturum koruyucusu (uyku, sekmeler, önbellek temizliği). Ayrıntı web/README.

**W2**
- "Bildirim gelmedi, bağlantıyla aç" → yeni rıza `gkdYontem: "Y"`. Önce bekleyen `A` rızasına ne olduğunu koddan doğrula.
- Onayın kalan süresi yanıtta yok; geri sayım yerine "onay bekleniyor".
- İlk eşitlemede "bulunanlar" gerçek veriden (`/accounts`, `/cards`, `/recurring`). Hareket sayacı göstermelik.
- İptal kodu 08 (kimlik uyuşmazlığı) → kimlik düzeltme akışı. Flutter'daki davranış örnek alınır.

**W3**
- Büyük sayı `remainingToday`. `deficit > 0` ise farklı hâl: kalan yerine açık anlatılır.
- Web para çizgisi bugünden maaşa kadardır. Aynı güne ya da yakın günlere düşen etiketler çakışmamalı; sığmazsa gruplanır.
- `/overview.recentTransactions` kategori taşımaz; son hareketler `/transactions?limit=6`'dan.
- Öne çıkan uyarı: en yüksek `severity`, sonra en yeni. Uyarılar ekranında `warning` ve `critical` "Şimdi ilgilen", `info` "Bilgi".
- Uyarı tipleri: `consent_expiring`, `card_due_insufficient`, `negative_forecast`, `kmh_in_use`, `subscription_price_increase`, `salary_missing`.

**W4**
- Kategorisiz satırda gri "Kategorisiz" yazar, soru ya da kırmızı uyarı yok. Satıra dokununca düzeltilir.
- Güncellenen satır sayısı ancak kayıttan sonra bilinir (`updated`): "4 hareket güncellendi".
- Kategori önerisi kategorisiz satır için backend'de yok; öneri cümlesi gösterilmez.
- "Bekleyen" ve "Transferler" filtrelerinin API karşılığı yok → `<Yakinda>`. "Kategorisiz" ve "Tahmini" var.
- Dağılımda kategori başına geçen dönem tutarı tek yanıtta yok; önceki dönem için ikinci çağrı yapılır.

**W5**
- Kart yüzleri mavi ve lacivert. Banka rengi veya logosu kullanılmaz.
- Ödeme seçeneklerinde faiz `interestIfMinPaid` ve `lateInterest`'ten.

**W6**
- Grafikte tarih yazıları çubuğun gerçek gününe hizalanır (mock'ta eşit aralıklı, yanlış). En düşük tutar yazısı çubuklara binmez.
- Aktarım tablosunun "Aktarırsan" sütunu DTO'da hazır değil. W6 başında seçenek sunulacak: backend'e alan eklemek (öneri) ya da sütunu kaldırmak.

**W7**
- Otomatik bulunan kalemde "Otomatik bulundu" etiketi, soru yok. Satıra dokununca düzenleme açılır.
- `coverage` değerleri: `covered`, `covered_after_income`, `kmh`, `short`, `unknown_account`; beşi için de metin gerekir.

## 7. Çalışma düzeni

1. Her adımın promptu ayrı verilir. Claude Code önce kısa plan ve açık soruları yazar, onaydan sonra kodlar.
2. Adım sonunda özet, test sayıları ve ekran görüntüleri gelir.
3. Backend'de eksik bulunursa `docs/sonraya-kalanlar.md`'ye eklenir; o adımda backend'e dokunulmaz, gerekiyorsa sorulur.
