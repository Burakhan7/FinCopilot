# Veritabanı Şeması

Microsoft SQL Server 2022 · EF Core (code-first) · Para tutarları `decimal(19,4)` · Zamanlar `datetimeoffset` (UTC) · Kimlikler `uniqueidentifier` (sıralı GUID, `NEWSEQUENTIALID()` / EF Core sequential GUID)

| Kavram | SQL Server karşılığı |
|---|---|
| JSON alanlar (`payload`, `evidence`, `fx_info`, `izin_turleri`) | `nvarchar(max)` + `CHECK (ISJSON(col) = 1)` |
| Şifreli alanlar (`*_enc`) | `varbinary(max)` (uygulama tarafında ASP.NET Data Protection) |
| Adlandırma | Tablo, sütun, anahtar ve indeks adları snake_case (EF tarafında `ApplySnakeCaseNames`) |
| Boolean | `bit` |
| Metin | `nvarchar(n)` (Türkçe karakter için) |
| Tek aktif rıza kısıtı | Filtered unique index |

## 1. ER diyagramı

```mermaid
erDiagram
    users ||--o{ user_devices : has
    users ||--|| user_settings : has
    users ||--o{ consents : gives
    banks ||--o{ consents : "for"
    consents ||--|| consent_tokens : has
    consents ||--o{ accounts : grants
    consents ||--o{ cards : grants
    consents ||--o{ sync_jobs : runs
    accounts ||--o{ balance_snapshots : has
    accounts ||--o{ transactions : has
    cards ||--o{ card_statements : has
    cards ||--o{ card_transactions : has
    cards ||--o{ card_installment_schedule : plans
    card_transactions }o--o| transactions : matches
    card_transactions ||--o{ installments : splits
    merchants ||--o{ merchant_aliases : known_as
    categories ||--o{ categories : parent
    merchants }o--o| categories : default
    transactions }o--o| merchants : at
    transactions }o--o| categories : in
    transactions }o--o| recurring_items : part_of
    card_transactions }o--o| merchants : at
    card_transactions }o--o| categories : in
    card_transactions }o--o| recurring_items : part_of
    users ||--o{ recurring_items : has
    users ||--o{ user_category_rules : sets
    users ||--o{ category_corrections : makes
    merchant_aliases }o--o| categories : override
    users ||--o{ alerts : receives
    users ||--o{ savings_events : earns
    users ||--o{ goals : sets

    users {
        uniqueidentifier id PK
        nvarchar phone UK
        varbinary tckn_enc
        nvarchar tckn_hash UK
        nvarchar full_name
    }
    banks {
        nvarchar hhs_kod PK
        nvarchar name
        nvarchar api_base_url
        bit supports_decoupled
    }
    consents {
        uniqueidentifier id PK
        uniqueidentifier user_id FK
        nvarchar hhs_kod FK
        nvarchar riza_no UK
        nvarchar riza_drm
        nvarchar riza_ipt_dty_kod
        nvarchar_json izin_turleri
        datetimeoffset erisim_izni_son_trh
    }
    consent_tokens {
        uniqueidentifier consent_id PK
        varbinary access_token_enc
        varbinary refresh_token_enc
        datetimeoffset access_expires_at
    }
    accounts {
        uniqueidentifier id PK
        uniqueidentifier consent_id FK
        nvarchar hsp_ref
        nvarchar hsp_tip
        nvarchar hsp_drm
    }
    balance_snapshots {
        uniqueidentifier id PK
        uniqueidentifier account_id FK
        decimal bky_ttr
        decimal kul_krd_ttr
        datetimeoffset bky_zmn
    }
    transactions {
        uniqueidentifier id PK
        uniqueidentifier account_id FK
        nvarchar isl_no
        decimal amount
        nvarchar direction
        nvarchar isl_tur
        nvarchar isl_amc
        datetimeoffset occurred_at
    }
    cards {
        uniqueidentifier id PK
        uniqueidentifier consent_id FK
        nvarchar kart_ref
        nvarchar kart_tipi
        nvarchar son_no
    }
    card_statements {
        uniqueidentifier id PK
        uniqueidentifier card_id FK
        date statement_date
        date due_date
        decimal period_debt
        decimal min_payment
    }
    card_transactions {
        uniqueidentifier id PK
        uniqueidentifier card_id FK
        nvarchar islem_no
        decimal amount
        int installment_count
        char mcc
        nvarchar status
        uniqueidentifier matched_transaction_id FK
        datetimeoffset occurred_at
    }
    card_installment_schedule {
        uniqueidentifier id PK
        uniqueidentifier card_id FK
        int donem_degeri
        decimal amount
    }
    installments {
        uniqueidentifier id PK
        uniqueidentifier card_transaction_id FK
        int installment_no
        decimal amount
        date due_month
    }
    merchants {
        uniqueidentifier id PK
        nvarchar canonical_name UK
        int default_category_id FK
    }
    merchant_aliases {
        uniqueidentifier id PK
        uniqueidentifier merchant_id FK
        nvarchar pattern
        nvarchar pattern_type
    }
    categories {
        int id PK
        nvarchar slug UK
        int parent_id FK
        bit is_transfer
    }
    user_category_rules {
        uniqueidentifier id PK
        uniqueidentifier user_id FK
        nvarchar match_key
        int category_id FK
    }
    category_corrections {
        uniqueidentifier id PK
        uniqueidentifier user_id FK
        int old_category_id FK
        int new_category_id FK
        nvarchar description_normalized
    }
    recurring_items {
        uniqueidentifier id PK
        uniqueidentifier user_id FK
        nvarchar type
        decimal expected_amount
        int period_days
        nvarchar status
    }
    alerts {
        uniqueidentifier id PK
        uniqueidentifier user_id FK
        nvarchar type
        nvarchar_json payload
        nvarchar dedupe_key
    }
    savings_events {
        uniqueidentifier id PK
        uniqueidentifier user_id FK
        nvarchar type
        decimal amount_saved
    }
    goals {
        uniqueidentifier id PK
        uniqueidentifier user_id FK
        decimal target_amount
        date target_date
    }
    user_settings {
        uniqueidentifier user_id PK
        int payday_day
        decimal kmh_rate
    }
    user_devices {
        uniqueidentifier id PK
        uniqueidentifier user_id FK
        nvarchar fcm_token
    }
    sync_jobs {
        uniqueidentifier id PK
        uniqueidentifier consent_id FK
        nvarchar resource
        nvarchar psu_initiated
        nvarchar status
    }
    event_inbox {
        uniqueidentifier id PK
        nvarchar olay_no UK
        nvarchar olay_tipi
        nvarchar_json payload
    }
```

## 2. Tablolar

### Kimlik
| Tablo | Sütunlar | Not |
|---|---|---|
| `users` | id, phone (UK, E.164), tckn_enc, tckn_hash (UK), full_name, pin_hash, failed_pin_attempts, locked_until, created_at | TCKN ilk banka bağlamada alınır, Data Protection ile şifreli; arama hash ile. PIN: PBKDF2 (ASP.NET PasswordHasher). 5 hatalı PIN → 15 dk kilit |
| `user_devices` | id, user_id, device_id, platform, fcm_token, last_seen_at · **UK** (user_id, device_id) | Cihaz bağlama + push. Yeni cihaz SMS ile doğrulanır |
| `otp_challenges` | id, phone, code_hash, attempts, created_at, expires_at, consumed_at | SMS kodu: 3 dk, 5 deneme, tek kullanım; kod değil SHA-256 özeti saklanır |
| `user_sessions` | id, user_id, user_device_id, refresh_token_hash (UK), previous_refresh_token_hash, created_at, expires_at, last_used_at, revoked_at, revoke_reason | Cihaz başına oturum, refresh token rotation; eski token tekrar gelirse oturum iptal |
| `user_settings` | user_id (PK), payday_day, kmh_rate, card_interest_rate, late_interest_rate (decimal(9,6)), safety_buffer (varsayılan 1000), timezone, notify_daily_brief, notify_alerts | Oranlar **aylık** kesir (0,0425); boşsa `financial_parameters` azami değeri. Kart oranı üç kademenin yerine geçer. `safety_buffer`: güvenli tampon (K14) |

### Rıza ve senkronizasyon
| Tablo | Sütunlar | Not |
|---|---|---|
| `banks` | hhs_kod (PK), name, logo_url, api_base_url, supports_decoupled, is_active | Gerçekte HHS-YÖS API'den; şimdilik `Hhs:Banks` yapılandırmasından Api açılışında upsert, listeden çıkan banka pasifleşir |
| `consents` | id, user_id, hhs_kod, riza_no (UK), riza_drm (B/Y/K/S/I), riza_ipt_dty_kod, izin_turleri (JSON dizi, örn. `["01","03"]`), erisim_izni_son_trh, hesap_isl_bsl_zmn, hesap_isl_bts_zmn, gkd_yontem (Y/A), drm_kod_hash, created_at, updated_at | **Kısıt:** (user_id, hhs_kod) için tek aktif rıza → `WHERE riza_drm IN ('B','Y','K')` filtered unique index |
| `consent_tokens` | consent_id (PK), access_token_enc, access_expires_at, refresh_token_enc, refresh_expires_at, updated_at | Şifreli; sadece Infrastructure okur |
| `sync_jobs` | id, consent_id, resource (`backfill`/`scheduled`), psu_initiated (E/H), window_start, window_end, status (`running`/`succeeded`/`failed`/`quota`/`revoked`), http_status, error_code, started_at, finished_at | Rıza başına bir senkron çalıştırması. Günde ≤4 sistem sorgusu kotası TR gününe göre bu tablodan sayılır (yerelde atlanan `quota` kayıtları sayılmaz) |
| `event_inbox` | id, olay_no (UK), olay_tipi, kaynak_tipi, kaynak_no, payload (JSON), received_at, processed_at | Olay dinleme idempotency. `processed_at` boşsa Worker henüz işlemedi (geçici hata → Hangfire tekrar dener) |
| `data_protection_keys` | id, friendly_name, xml | ASP.NET Data Protection anahtar halkası (Api + Worker ortak) |

### Hesap ve kart verisi (ÖHVPS'ten)
| Tablo | Sütunlar | Kaynak alan |
|---|---|---|
| `accounts` | id, user_id, consent_id, hhs_kod, hsp_ref, hsp_no_enc, hsp_no_masked, hsp_shb, sube_adi, kisa_ad, urun_adi, para_birimi, hsp_tur, hsp_tip, hsp_drm, acilis_trh, is_active · **UK** (consent_id, hsp_ref) | `hspTml`, `hspDty` |
| `balance_snapshots` | id, account_id, bky_ttr, blk_ttr, para_birimi, kul_krd_ttr, krd_dhl_gstr, bky_zmn, source (sync/event) | `bky`, `krdHsp` |
| `transactions` | id, account_id, isl_no, ref_no, amount, currency, direction (B/A/N), isl_tur, isl_amc, kanal, description_raw, ohk_msj, counterparty_name, counterparty_iban_masked, occurred_at, mcc (2b'den), merchant_name_clean, match_source (null/`card09`/`parser`/`cardPayment`), refund_of_transaction_id (banka kartı iadesi → harcama), spending_at, dictionary_learned (bu satır işyeri sözlüğüne katıldı mı, 9b), merchant_id, category_id, category_source, category_confidence, category_reason, category_model_version (modelin kanıt verdiği satırda model sürümü, İP4-4), category_rule_id (kategoriyi koyan kullanıcı kuralı, İP4-6; kaynak `user` iken null = tek tek düzeltme), recurring_item_id · **UK** (account_id, isl_no) | `islTml`, `islDty`; mcc/işyeri banka kartı 09 eşleşmesinden ya da ayrıştırıcıdan (İP4-3d-9) |
| `cards` | id, user_id, consent_id, hhs_kod, kart_ref, son_no, kart_tipi, alt_kart_tipi, kart_formu, kart_turu, kart_statu, kart_sema, urun_adi, is_active, last_closed_period_end (D6: -1'in en son çekildiği kesim), credit_limit, available_limit, period_movement_total, next_statement_date, next_due_date, detail_fetched_at (son 08'in güncel değerleri, ekstresi olmayan kartta da; İP5-3) · **UK** (consent_id, kart_ref) | kart listesi (07) |
| `card_statements` | id, card_id, statement_date, due_date, period_debt, min_payment, remaining_debt, remaining_min_payment, next_statement_date, next_due_date, remaining_installments, credit_limit, used_limit, cash_limit, used_cash_limit, currency, source (`08`/`09`), fetched_at · **UK** (card_id, statement_date) | kart-detay (08, Tablo 23). Sadece kredi kartları; borçlar pozitif (bankada eksi) |
| `card_installment_schedule` | id, card_id, donem_degeri (1…18, CK), amount, currency, fetched_at · **UK** (card_id, donem_degeri) | 08 `donemTaksitTutarBilgisi` (D7); her detay sorgusunda kartın planı yeniden yazılır |
| `card_transactions` | id, card_id, islem_no, occurred_at, amount (pozitif; taksitlide o dönemin taksiti), currency, direction (B/A/N), installment_count, installment_period, total_installment_amount, description_raw (alışverişte yalnız işyeri adı), mcc, orig_amount, orig_currency, donem_degeri, is_provisional, status (posted/pending/settled/cancelled, CK), last_seen_in_provision_at, settled_by_card_transaction_id, matched_transaction_id (2b ya da KK ödemesi, filtreli UK), refund_of_card_transaction_id (iade → orijinal), installment_of_card_transaction_id (taksit satırı → ilk satır), spending_at (harcama dağılımındaki an; iadede orijinalin tarihi), merchant_id, category_id, category_source, category_confidence, category_reason, category_model_version (modelin kanıt verdiği satırda model sürümü, İP4-4), category_rule_id (İP4-6), recurring_item_id · **UK** (card_id, islem_no) | kart-hareketleri (09, Tablo 25). Toplamlara posted + pending girer (D1). Banka kartı satırları 2b girdisi, analizde sayılmaz |
| `installments` | id, card_transaction_id, card_id, installment_no, total_installments, amount, due_month, is_cancelled · **UK** (card_transaction_id, installment_no) | Taksitli işlemden türetilir (`InstallmentLinker`); tam iadede kalan taksitler `is_cancelled`, tahmine girmez |

### Zenginleştirme
| Tablo | Sütunlar | Not |
|---|---|---|
| `categories` | id, slug (UK), name_tr, parent_id, icon, is_income, is_transfer, sort_order | Seed: `CategoryCatalog` (K1), sabit kimlikli 33 kategori: 22 gider (fatura altında elektrik/doğalgaz/su/telefon-internet; kredi-ödemesi 33, sonradan), 6 gelir, kendi-hesapları-arası. `is_transfer` olanlar (kart borcu ödemesi, giden/gelen transfer, kendi hesapları arası) harcama/gelir analizine girmez; `sort_order` = kimlik × 10 (sonradan eklenen araya girer) |
| `merchants` | id, canonical_name (UK), display_name, logo_url, default_category_id | "MIGROS 4521 KADIKOY" → Migros. Seed: `MerchantCatalog` (Mock şablonları + OpenStreetMap zincirleri `osm_brands.csv`, sabit GUID; 14.12.2026'da donduruldu). Pazar yerlerinde (Trendyol, Hepsiburada, Amazon, n11) varsayılan kategori yok → ML |
| `merchant_aliases` | id, merchant_id, pattern, pattern_type (exact/prefix/regex), source (seed/ml/llm/user), category_id · **UK** (pattern_type, pattern) | Kalıplar normalize açıklamaya uygulanır, en uzun eşleşme kazanır. `category_id` kalıba özel kategori (GETIR YEMEK → yeme-içme); boşsa işyerininki. Model sonucu buraya yazılmaz |
| `enrichment_runs` | user_id (PK, FK users cascade), state (`queued`/`running`, CK), rerun_requested, requested_at, started_at, updated_at | Senkron sonrası kategorizasyon işinin birleştirme durumu (İP4-4): kullanıcı başına tek satır; kuyrukta bekleyen varsa yeni iş eklenmez, çalışırken gelen istek `rerun_requested`. İş bitince satır silinir; 30 dk'dan eski satır bayat sayılır |
| `merchant_mcc_dictionary` | id, merchant_key (UK, normalize işyeri adı), clean_name (09'daki ad), mcc (char 4), seen_count, distinct_users, first_seen_at, last_seen_at, conflict | İşyeri sözlüğü (İP4-3d-9b, D11): 2b ile eşleşmiş banka kartı alışverişlerinden öğrenilir, **global**; kullanıcı kimliği yok (`distinct_users` yalnız sayı). Aynı anahtar başka MCC'yle görülürse `conflict`, yayılımda kullanılmaz. Eski aylardaki MCC'siz banka kartı satırlarına tam (0,90) ya da bulanık (Jaro-Winkler ≥ 0,92, aynı ilk sözcük; 0,55, barajın altında: tek başına karar vermez) yayılım |
| `user_category_rules` | id, user_id, match_key, category_id, created_at, updated_at · **UK** (user_id, match_key) | "Bu işyerinin hepsine uygula" (K6); kendi hesapları arası kuralından sonra ilk sırada. Anahtar (İP4-6, yön dahil) öncelik sırasıyla `m:{merchantId}:{yön}` → `k:{9b işyeri anahtarı}:{yön}` → `iban:{maskeli}:{yön}` → `cp:{karşı taraf}:{yön}` → `d:{normalize açıklama}:{yön}`; kişisel, global sözlüğe ve `merchant_aliases`'a yazılmaz. Silinince `category_rule_id`'si bu kural olan satırlar kategorisiz yapılıp yeniden kategorize edilir |
| `category_corrections` | id, user_id, transaction_kind (account/card), transaction_id, old_category_id, old_source, old_confidence, model_version, new_category_id, applied_to_merchant, description_normalized, counterparty_key, isl_tur, isl_amc, direction, kanal, amount, created_at · IX (user_id, created_at) | Her düzeltme (K6). Federe öğrenme (İP7) verisi: modelin girdileri + o anki tahmin, kullanıcı = istemci. Ham açıklama, IBAN, TCKN yok; kişi adı maskeli |
| `mcc_categories` | mcc (char 4, PK), category_id, is_precise, is_preauth, source | MCC → kategori (İP4-3d-7'de seed). Yalnız `is_precise` kodlar kesin kanıt, geniş kodlar ipucu. `is_preauth`: ön provizyon kullanan iş kolu (akaryakıt, otel, araç kiralama), provizyon kesinleşmesinde kesin tutar ≤ provizyon. Seed `MccCatalog` (593 ön provizyon + 370 kesin + 22 geniş) |
| `recurring_items` | id, user_id, type (subscription/rent/dues/salary/bill/loan/transfer_in/transfer_out/other, CK), name, counterparty_key (filtreli UK user_id + anahtar + period_days: reddedilen aynı anahtar ve periyotla bir daha önerilmez), merchant_id, direction (A/B), expected_amount, forecast_amount, amount_tolerance (kesir), amount_variable, previous_amount, amount_changed_at, price_increase, period_days, day_of_month, occurrences, last_seen_at, next_expected_date, status (suggested/confirmed/rejected/manual, CK), activity (active/overdue/inactive, CK), source (islAmc/pattern/manual), amount_user_set, name_user_set, type_user_set (kullanıcı düzeltti, İP4-6) | İP4-5: senkron sonrası işte her çalışmada baştan hesaplanır (`RecurringItemWriter`). `status` kullanıcının kararı (tespit değiştirmez; rejected güncellenmez/bağlanmaz; uyan seri hareketle eşleşmemiş manual kaleme bağlanır, anahtarı o an yazılır), `activity` gözlem (manual otomatik inactive olmaz). Tahmine giriş: `RecurringForecast` (overdue gider kalır, gelir çıkar). Onay ekranı `suggested` olanları gösterir |

### Çıktılar
| Tablo | Sütunlar | Not |
|---|---|---|
| `alerts` | id, user_id, type, subtype, severity (info/warning/critical), title, payload (JSON), dedupe_key, group_key, created_at, updated_at, last_seen_at, missed_count, escalated_at, resolved_at, sent_at, read_at · **UK** (user_id, dedupe_key), (user_id, group_key) açıkken | Aynı uyarı iki kez gitmez. İP5-7: olay bazlı (group_key başına bir açık uyarı, dedupe_key = group_key#sıra), 2 değerlendirme ya da 24 saat yoksa çözülür, şiddet yalnız yükselir. İlk tip: `consent_expiring` (dedupe `consent_expiring:{consentId}`, 7 gün kala) |
| `kmh_recommendations` | id, user_id, account_id (FK cascade), shown_at, kmh_debt, transfer_amount, horizon_date, days, expected_gain, source_balance, updated_at, status (open/realized/expired), savings_event_id, alert_id, closed_at | Gösterilen KMH aktarım önerisi; kazanç yalnız öneriye uyan kapanışta (İP5-4); tekrar gösterimde borç ya da kaynak bakiye > %10 değiştiyse aynı kayıtta tutarlar güncellenir, pencere `shown_at`'tan |
| `savings_events` | id, user_id, type (kmh/late_fee/interest/subscription/card_float/fee), amount_saved, alert_id, evidence (JSON), detected_at | Kazanç sayacı |
| `goals` | id, user_id, name, target_amount, target_date, created_at | F2 |

### Kural parametreleri
| Tablo | Sütunlar | Not |
|---|---|---|
| `financial_parameters` | id, key, value (decimal(19,6)), effective_from (date), source · **UK** (key, effective_from) | Yürürlük tarihli düzenleyici değerler (K8). Bir tarihteki değer: yürürlüğü o güne eşit/önce en yeni satır; hiç yoksa en eski satır ve sonuç "yaklaşık". Mevzuat değişince yeni tarihli satır eklenir. Seed (01.10.2026): kart akdi/gecikme kademeleri, eşikler 30.000/180.000, KMH %4,25/%4,55, asgari ödeme %20/%40 (limit eşiği 100.000), BSMV/KKDF %15 (KMH ve kart, faiz üzerinden) |

## 3. İndeksler
- `transactions (account_id, occurred_at DESC) INCLUDE (amount, category_id)`, `card_transactions (card_id, occurred_at DESC)`
- `transactions (category_id, occurred_at)` — harcama dağılımı
- `consents (user_id, hhs_kod) WHERE riza_drm IN ('B','Y','K')` — **filtered unique index**, tek aktif rıza
- `consents (erisim_izni_son_trh)` — süre dolumu işi
- `sync_jobs (consent_id, started_at)` — kota sayımı
- `recurring_items (user_id, status)`, `recurring_items (user_id, counterparty_key, period_days)` UK (filtreli)

## 4. Silme zinciri
`users → consents → (consent_tokens, sync_jobs, accounts → transactions/balance_snapshots, cards → card_statements/card_installment_schedule/card_transactions → installments)` ve `users → user_devices, user_sessions, user_settings, recurring_items, user_category_rules, category_corrections, alerts, savings_events, goals` **cascade**. SQL Server çoklu cascade yolunu kabul etmediği için ikincil FK'ler (`accounts.user_id`, `cards.user_id`, `installments.card_id`, `card_transactions.matched_transaction_id`, `card_transactions.settled_by_card_transaction_id`, `card_transactions.refund_of_card_transaction_id`, `card_transactions.installment_of_card_transaction_id`, `user_sessions.user_device_id`, kategori/mağaza/tekrar bağlantıları) `NO ACTION`. Kullanıcı silinince tüm verisi tek komutla gider (KVKK; integration testiyle doğrulandı).

## 5. Kurallar
- ÖHVPS'ten gelen kayıtlar **upsert** edilir; tekillik ÖHVPS anahtarlarıyla (`isl_no`, `islem_no`, `hsp_ref`, `kart_ref`).
- Rıza `S` veya `I` olduğunda veri silinmez, `is_active=false` olur. Kullanıcı hesap silerse tüm veri kalıcı silinir (KVKK).
- `description_raw` ve `counterparty_name` dış hizmete gitmez: kategorizasyon ve sohbet modelleri yereldir.
