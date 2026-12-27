"""Test personaları.

`label`: hareketin gerçek kategorisi (backend K1 slug'ı). Sadece etiket dışa aktarımı (scripts/export_labels.py) kullanır;
API yanıtlarına çıkmaz.

Tutarlar 2025 Ekim fiyatlarıyla verilir; motor aylık fiyat artışı uygular (MONTHLY_PRICE_DRIFT).
`month` alanları simülasyonun başından itibaren ay indeksidir (0 = ilk ay).
"""
from decimal import Decimal as D

MONTHLY_PRICE_DRIFT = D("0.022")  # temsili aylık fiyat artışı

# Temsili kur patikası (dönem başı → dönem sonu, doğrusal)
FX_PATH = {"USD": (D("41.80"), D("46.50")), "EUR": (D("48.60"), D("54.10"))}

PERSONAS = {
    # ------------------------------------------------------------------ Ayşe
    "10000000146": {
        "name": "Ayşe Yılmaz", "password": "Test1234", "birth_date": "2004-03-12",
        "phone": "+90532*****46", "city": "Manisa", "job": "Üniversite öğrencisi (yarı zamanlı kafe çalışanı)",
        "declared_monthly_income": D("14000"), "card_years": 2,
        "accounts": [
            {"bank": "9001", "ref": "A9001-AY-01", "product": "Vadesiz TL", "hspTip": "VADESIZ",
             "currency": "TRY", "opened": "2022-09-15", "initial": D("2400"), "kmh_limit": D("0"), "sube": "YUNUSEMRE/MANISA"},
            {"bank": "9002", "ref": "A9002-AY-01", "product": "Harçlık Hesabı", "hspTip": "VADESIZ",
             "currency": "TRY", "opened": "2023-02-01", "initial": D("1100"), "kmh_limit": D("0"), "sube": "SEHZADELER/MANISA"},
        ],
        "cards": [
            {"bank": "9001", "ref": "K9001-AY-01", "product": "Genç Kart", "kartTipi": "K", "kartSema": "T",
             "last4": "4412", "limit": D("25000"), "statement_day": 8, "pay_from": "A9001-AY-01",
             "annual_fee": D("0"), "annual_fee_month": None},
        ],
        "incomes": [
            {"account": "A9001-AY-01", "amount": D("9000"), "day": 1, "jitter": 1, "islTur": "EFT", "islAmc": "05",
             "label": "maas", "from": "LEZZET KAFE GIDA LTD STI", "desc": "MAAS ODEMESI", "raise": {"month": 3, "amount": D("10500")}},
            {"account": "A9002-AY-01", "amount": D("4000"), "day": 5, "jitter": 6, "islTur": "FAST", "islAmc": "07",
             "label": "burs-harclik", "from": "HATICE YILMAZ", "desc": "harclik", "vary": D("0.25"),
             "raise": {"month": 3, "amount": D("5000")}},
            {"account": "A9002-AY-01", "amount": D("3000"), "day": 10, "jitter": 2, "islTur": "HAVALE", "islAmc": "10",
             "label": "burs-harclik", "from": "KREDI VE YURTLAR GENEL MUD", "desc": "OGRENIM BURSU", "months_active": list(range(0, 9)) + [11, 12]},
        ],
        "fixed": [
            {"account": "A9001-AY-01", "amount": D("6500"), "day": 3, "islTur": "EFT", "islAmc": "03",
             "label": "kira", "to": "OZEL GUNES KIZ OGRENCI YURDU", "desc": "yurt ucreti", "drift": True},
            {"account": "A9002-AY-01", "amount": D("0"), "day": 12, "islTur": "FAST", "islAmc": None,
             "label": "kendi-hesaplari-arasi", "to": "AYSE YILMAZ", "desc": "HESAPLARIM ARASI", "own_transfer_to": "A9001-AY-01", "sweep_keep": D("1500")},
        ],
        "subscriptions": [
            {"card": "K9001-AY-01", "label": "abonelik", "merchant": "SPOTIFY P2F8A1 STOCKHOLM", "amount": D("49.99"), "day": 14},
            {"card": "K9001-AY-01", "label": "abonelik", "merchant": "NETFLIX.COM", "amount": D("189.99"), "day": 21,
             "price_change": {"month": 6, "amount": D("229.99")}},
            {"card": "K9001-AY-01", "label": "abonelik", "merchant": "GOOGLE *YOUTUBEPREMIUM", "amount": D("57.99"), "day": 9},
            {"card": "K9001-AY-01", "label": "abonelik", "merchant": "PLAYSTATION NETWORK", "amount": D("299.00"), "day": 27},
        ],
        "spending": {  # kategori: (aylık işlem adedi, ortalama tutar çarpanı, internet payı, {kart/hesap: ağırlık})
            "yeme_icme": (12, D("0.50"), 0.45, {"K9001-AY-01": 1}),
            "market": (6, D("0.50"), 0.15, {"K9001-AY-01": 1}),
            "ulasim": (10, D("0.30"), 0.10, {"K9001-AY-01": 1}),
            "giyim": (1, D("0.70"), 0.60, {"K9001-AY-01": 1}),
            "saglik_kozmetik": (2, D("0.70"), 0.20, {"K9001-AY-01": 1}),
            "eglence": (1.5, D("0.55"), 0.40, {"K9001-AY-01": 1}),
        },
        "events": [
            {"type": "installment", "card": "K9001-AY-01", "month": 4, "day": 18, "label": "elektronik", "merchant": "YENILENMIS TELEFON*EASYCEP",
             "total": D("13500"), "n": 6},
            {"type": "late_payment", "card": "K9001-AY-01", "month": 7, "days_late": 3},
            {"type": "min_payment_only", "card": "K9001-AY-01", "month": 9},
        ],
    },
    # ------------------------------------------------------------------ Mehmet
    "10000000214": {
        "name": "Mehmet Kaya", "password": "Test1234", "birth_date": "1992-07-04",
        "phone": "+90533*****14", "city": "Istanbul", "job": "Yazılım geliştirici",
        "declared_monthly_income": D("85000"), "card_years": 8,
        "accounts": [
            {"bank": "9001", "ref": "A9001-MK-01", "product": "Maaş Hesabı", "hspTip": "VADESIZ",
             "currency": "TRY", "opened": "2019-05-02", "initial": D("38000"), "kmh_limit": D("0"), "sube": "ATASEHIR/ISTANBUL"},
            {"bank": "9001", "ref": "A9001-MK-02", "product": "Döviz Hesabı", "hspTip": "VADESIZ",
             "currency": "USD", "opened": "2021-11-20", "initial": D("1850"), "kmh_limit": D("0"), "sube": "ATASEHIR/ISTANBUL"},
            {"bank": "9003", "ref": "A9003-MK-01", "product": "Vadesiz TL", "hspTip": "KREDILI_MEVDUAT_HESABI",
             "currency": "TRY", "opened": "2020-03-10", "initial": D("3000"), "kmh_limit": D("20000"), "sube": "KADIKOY/ISTANBUL"},
        ],
        "cards": [
            {"bank": "9001", "ref": "K9001-MK-01", "product": "Platinum Kart", "kartTipi": "K", "kartSema": "M",
             "last4": "7731", "limit": D("120000"), "statement_day": 5, "pay_from": "A9001-MK-01",
             "annual_fee": D("1250"), "annual_fee_month": 8},
            {"bank": "9003", "ref": "K9003-MK-01", "product": "Bonus Kart", "kartTipi": "K", "kartSema": "V",
             "last4": "1029", "limit": D("80000"), "statement_day": 20, "pay_from": "A9003-MK-01",
             "annual_fee": D("0"), "annual_fee_month": None},
            {"bank": "9003", "ref": "K9003-MK-02", "product": "Banka Kartı", "kartTipi": "B", "kartSema": "T",
             "last4": "5580", "linked_account": "A9003-MK-01", "pos_text": True},
        ],
        "incomes": [
            {"account": "A9001-MK-01", "amount": D("85000"), "day": 15, "jitter": 0, "islTur": "EFT", "islAmc": "05",
             "label": "maas", "from": "DORUK YAZILIM TEKNOLOJI AS", "desc": "MAAS ODEMESI", "raise": {"month": 3, "amount": D("101000")}},
            {"account": "A9001-MK-01", "amount": D("60000"), "day": 15, "jitter": 0, "islTur": "EFT", "islAmc": "05",
             "label": "maas", "from": "DORUK YAZILIM TEKNOLOJI AS", "desc": "PRIM ODEMESI", "months_active": [5]},
        ],
        "fixed": [
            {"account": "A9001-MK-01", "amount": D("32000"), "day": 1, "islTur": "FAST", "islAmc": "01",
             "label": "kira", "to": "AHMET YILMAZ", "desc": "kira", "iban": "TR33000620000000000000001234", "raise": {"month": 9, "amount": D("41600")}},
            {"account": "A9001-MK-01", "amount": D("1500"), "day": 5, "islTur": "EFT", "islAmc": "11",
             "label": "aidat", "to": "MODA KONUTLARI SITE YONETIMI", "desc": "aidat", "fee": D("8.50"), "drift": True},
            {"account": "A9001-MK-01", "amount": D("1100"), "day": 12, "islTur": "KURUM_FATURA_ODEMESI", "islAmc": None,
             "label": "elektrik", "to": "CK BOGAZICI ELEKTRIK", "desc": "ELEKTRIK FATURASI", "seasonal": "electric", "drift": True},
            {"account": "A9001-MK-01", "amount": D("1400"), "day": 18, "islTur": "KURUM_FATURA_ODEMESI", "islAmc": None,
             "label": "dogalgaz", "to": "IGDAS", "desc": "DOGALGAZ FATURASI", "seasonal": "gas", "drift": True},
            {"account": "A9001-MK-01", "amount": D("380"), "day": 22, "islTur": "KURUM_FATURA_ODEMESI", "islAmc": None,
             "label": "su", "to": "ISKI", "desc": "SU FATURASI", "drift": True},
            {"account": "A9001-MK-01", "amount": D("20000"), "day": 16, "islTur": "FAST", "islAmc": None,
             "label": "kendi-hesaplari-arasi", "to": "MEHMET KAYA", "desc": "HESAPLARIM ARASI", "own_transfer_to": "A9003-MK-01", "cover_negative": True},
        ],
        "subscriptions": [
            {"card": "K9001-MK-01", "label": "telefon-internet", "merchant": "TURKCELL SUPERONLINE FATURA", "amount": D("649.00"), "day": 7, "drift": True},
            {"card": "K9001-MK-01", "label": "telefon-internet", "merchant": "VODAFONE FATURA ODEME", "amount": D("575.00"), "day": 11, "drift": True},
            {"card": "K9003-MK-01", "label": "abonelik", "merchant": "NETFLIX.COM", "amount": D("289.99"), "day": 3,
             "price_change": {"month": 6, "amount": D("349.99")}},
            {"card": "K9003-MK-01", "label": "abonelik", "merchant": "SPOTIFY P3K9Q2 STOCKHOLM", "amount": D("149.99"), "day": 17},
            {"card": "K9001-MK-01", "label": "abonelik", "merchant": "APPLE.COM/BILL ICLOUD", "amount": D("119.99"), "day": 24},
            {"card": "K9003-MK-01", "label": "abonelik", "merchant": "MACFIT SPOR {ilce}", "amount": D("2450.00"), "day": 1},
        ],
        "spending": {
            "market": (10, D("1.6"), 0.20, {"K9001-MK-01": 2, "K9003-MK-01": 2, "K9003-MK-02": 1}),
            "yeme_icme": (12, D("1.4"), 0.35, {"K9001-MK-01": 1, "K9003-MK-01": 2}),
            "akaryakit": (4, D("1.1"), 0.0, {"K9001-MK-01": 1, "K9003-MK-01": 1}),
            "ulasim": (5, D("0.9"), 0.30, {"K9001-MK-01": 1}),
            "giyim": (2, D("1.2"), 0.55, {"K9003-MK-01": 1}),
            "ev_yasam": (1, D("1.3"), 0.40, {"K9003-MK-01": 1}),
            "eglence": (2, D("1.0"), 0.40, {"K9001-MK-01": 1}),
            "saglik_kozmetik": (2, D("1.0"), 0.25, {"K9003-MK-02": 1, "K9001-MK-01": 1}),
            "seyahat": (0.35, D("1.2"), 0.80, {"K9001-MK-01": 1}),
        },
        "events": [
            {"type": "installment", "card": "K9003-MK-01", "month": 2, "day": 9, "label": "elektronik", "merchant": "MEDIAMARKT ATASEHIR",
             "total": D("36000"), "n": 12},
            {"type": "fee", "account": "A9003-MK-01", "every_months": 3, "day": 28, "amount": D("150"),
             "desc": "HESAP ISLETIM UCRETI"},
        ],
    },
    # ------------------------------------------------------------------ Zeynep
    "10000000382": {
        "name": "Zeynep Demir", "password": "Test1234", "birth_date": "1997-11-23",
        "phone": "+90535*****82", "city": "Izmir", "job": "Serbest grafik tasarımcı",
        "declared_monthly_income": D("45000"), "card_years": 5,
        "accounts": [
            {"bank": "9002", "ref": "A9002-ZD-01", "product": "Vadesiz TL", "hspTip": "VADESIZ",
             "currency": "TRY", "opened": "2018-06-11", "initial": D("62000"), "kmh_limit": D("0"), "sube": "ALSANCAK/IZMIR"},
            {"bank": "9003", "ref": "A9003-ZD-01", "product": "Esnek Hesap", "hspTip": "KREDILI_MEVDUAT_HESABI",
             "currency": "TRY", "opened": "2021-01-19", "initial": D("4500"), "kmh_limit": D("10000"), "sube": "BORNOVA/IZMIR",
             "min_kmh_accruals": 3},  # D17: KMH altın testi en az 3 aylık tahakkuk ister (geçmiş denetimi)
        ],
        "cards": [
            {"bank": "9002", "ref": "K9002-ZD-01", "product": "Gold Kart", "kartTipi": "K", "kartSema": "M",
             "last4": "3307", "limit": D("60000"), "statement_day": 10, "pay_from": "A9002-ZD-01",
             "annual_fee": D("950"), "annual_fee_month": 4},
            {"bank": "9003", "ref": "K9003-ZD-01", "product": "Bonus Kart", "kartTipi": "K", "kartSema": "V",
             "last4": "8814", "limit": D("50000"), "statement_day": 25, "pay_from": "A9003-ZD-01",
             "annual_fee": D("0"), "annual_fee_month": None},
        ],
        "incomes": [
            {"account": "A9002-ZD-01", "irregular": True, "per_month": (1, 3), "range": (D("12000"), D("45000")),
             "islTur": "EFT", "islAmc": "06",
             "label": "serbest-gelir", "from_pool": ["ATLAS REKLAM AJANSI LTD STI", "MAVI DUZ TASARIM AS", "KUZEY E-TICARET LTD STI",
                           "PERA YAYINCILIK AS", "EGE GIDA PAZARLAMA LTD STI"], "desc": "fatura {no}"},
        ],
        "fixed": [
            {"account": "A9002-ZD-01", "amount": D("22000"), "day": 5, "islTur": "FAST", "islAmc": "01",
             "islAmc_rate": 0.7, "label": "kira", "to": "SELIN AKSOY", "desc": "kira", "iban": "TR780004600000000000005678"},
            {"account": "A9002-ZD-01", "amount": D("9500"), "day": 26, "islTur": "SGK_ODEMESI", "islAmc": None,
             "label": "vergi-sgk", "to": "SOSYAL GUVENLIK KURUMU", "desc": "BAG-KUR PRIM ODEMESI", "drift": True},
            {"account": "A9002-ZD-01", "amount": D("16000"), "day": 17, "islTur": "VERGI_ODEMESI", "islAmc": "16",
             "label": "vergi-sgk", "to": "GELIR IDARESI BASKANLIGI", "desc": "GECICI VERGI", "months_active": [1, 4, 7, 10], "vary": D("0.3")},
            {"account": "A9002-ZD-01", "amount": D("850"), "day": 14, "islTur": "KURUM_FATURA_ODEMESI", "islAmc": None,
             "label": "elektrik", "to": "GEDIZ ELEKTRIK", "desc": "ELEKTRIK FATURASI", "seasonal": "electric", "drift": True},
            {"account": "A9002-ZD-01", "amount": D("11000"), "day": 2, "islTur": "FAST", "islAmc": None,
             "label": "kendi-hesaplari-arasi", "to": "ZEYNEP DEMIR", "desc": "HESAPLARIM ARASI", "own_transfer_to": "A9003-ZD-01", "vary": D("0.2"),
             "cover_negative": True},
        ],
        "subscriptions": [
            {"card": "K9002-ZD-01", "label": "abonelik", "merchant": "ADOBE *CREATIVE CLOUD", "amount": D("22.99"), "currency": "USD", "day": 6,
             "price_change": {"month": 7, "amount": D("27.99")}},
            {"card": "K9002-ZD-01", "label": "abonelik", "merchant": "FIGMA MONTHLY", "amount": D("16.00"), "currency": "USD", "day": 13},
            {"card": "K9002-ZD-01", "label": "abonelik", "merchant": "OPENAI *CHATGPT SUBSCR", "amount": D("20.00"), "currency": "USD", "day": 19},
            {"card": "K9003-ZD-01", "label": "abonelik", "merchant": "NETFLIX.COM", "amount": D("229.99"), "day": 8},
            {"card": "K9002-ZD-01", "label": "telefon-internet", "merchant": "TURK TELEKOM FATURA", "amount": D("720.00"), "day": 20, "drift": True},
        ],
        "spending": {
            "market": (8, D("1.0"), 0.25, {"K9002-ZD-01": 1, "K9003-ZD-01": 1}),
            "yeme_icme": (18, D("0.9"), 0.30, {"K9002-ZD-01": 2, "K9003-ZD-01": 1}),
            "ulasim": (8, D("0.6"), 0.20, {"K9003-ZD-01": 1}),
            "giyim": (1.5, D("1.0"), 0.60, {"K9003-ZD-01": 1}),
            "elektronik": (0.5, D("1.0"), 0.70, {"K9002-ZD-01": 1}),
            "eglence": (2, D("0.9"), 0.35, {"K9003-ZD-01": 1}),
            "saglik_kozmetik": (2, D("0.9"), 0.25, {"K9002-ZD-01": 1}),
            "seyahat": (0.4, D("1.0"), 0.85, {"K9002-ZD-01": 1}),
        },
        "events": [
            {"type": "installment", "card": "K9002-ZD-01", "month": 3, "day": 22, "label": "elektronik", "merchant": "VATAN BILGISAYAR KONAK",
             "total": D("39000"), "n": 9},
            {"type": "foreign_trip", "card": "K9002-ZD-01", "month": 6, "day": 10, "days": 5, "currency": "EUR",
             "merchants": ["ALBERT HEIJN AMSTERDAM", "GVB TICKETS AMSTERDAM", "CAFE DE JAREN AMSTERDAM",
                           "RIJKSMUSEUM AMSTERDAM", "HEMA AMSTERDAM"], "per_day": 3, "avg": D("38"),
             "labels": {"ALBERT HEIJN AMSTERDAM": "market", "GVB TICKETS AMSTERDAM": "ulasim",
                        "CAFE DE JAREN AMSTERDAM": "yeme-icme", "RIJKSMUSEUM AMSTERDAM": "eglence",
                        "HEMA AMSTERDAM": "ev-yasam"}},
            {"type": "duplicate_charge", "card": "K9003-ZD-01", "month": 8, "day": 14,
             "label": "diger", "merchant": "IYZICO*KUZEY KIRTASIYE", "amount": D("1349.90")},
            {"type": "idle_boost", "account": "A9002-ZD-01", "months": [2, 3, 4], "label": "serbest-gelir", "extra_income": D("55000")},
        ],
    },
    # ------------------------------------------------------------------ Deniz (iade senaryosu)
    # Ana veriyi değiştirmeyen ayrı senaryo (İP4-3d-10): iadeler, taksitli alışverişin iadesi, başka bankadan FAST ile
    # kart ödemesi. `scenario`: eğitim dışa aktarımına girmez; iade satırları labels_refunds.csv'ye yazılır.
    "10000000528": {
        "name": "Deniz Arslan", "password": "Test1234", "birth_date": "1994-05-30", "scenario": "iade",
        "phone": "+90536*****28", "city": "Izmir", "job": "Satış temsilcisi",
        "declared_monthly_income": D("50000"), "card_years": 3,
        "accounts": [
            {"bank": "9001", "ref": "A9001-DA-01", "product": "Vadesiz TL", "hspTip": "VADESIZ",
             "currency": "TRY", "opened": "2019-04-02", "initial": D("40000"), "kmh_limit": D("0"), "sube": "KONAK/IZMIR"},
        ],
        "cards": [
            {"bank": "9002", "ref": "K9002-DA-01", "product": "Gold Kart", "kartTipi": "K", "kartSema": "M",
             "last4": "6620", "limit": D("90000"), "statement_day": 15, "pay_from": "A9001-DA-01",
             "pay_via": "FAST", "pay_to": "EGE BANK A.S.", "annual_fee": D("0"), "annual_fee_month": None},
        ],
        "incomes": [
            {"account": "A9001-DA-01", "amount": D("50000"), "day": 1, "jitter": 0, "islTur": "EFT", "islAmc": "05",
             "label": "maas", "from": "KORFEZ DAGITIM AS", "desc": "MAAS ODEMESI"},
        ],
        # Kişiye aylık havale; masrafı transferin türüyle ve karşı tarafsız ayrı satırlarda (İP4-4 sonrası düzeltme).
        "fixed": [
            {"account": "A9001-DA-01", "amount": D("2000"), "day": 10, "islTur": "HAVALE", "islAmc": None,
             "label": "transfer-giden", "to": "SELIN ARSLAN", "desc": "aylik", "fee_by_reference": (D("3.99"), D("0.20"))},
        ],
        "subscriptions": [],
        "spending": {
            "market": (10, D("1.3"), 0.20, {"K9002-DA-01": 1}),
            "yeme_icme": (10, D("1.0"), 0.30, {"K9002-DA-01": 1}),
            "ulasim": (4, D("0.8"), 0.20, {"K9002-DA-01": 1}),
        },
        "events": [
            # aynı ay tam iade
            {"type": "purchase_refund", "card": "K9002-DA-01", "month": 10, "day": 3, "label": "giyim",
             "merchant": "LC WAIKIKI ALSANCAK", "amount": D("2400"), "refunds": [(4, D("2400"))]},
            # iki parça kısmi iade
            {"type": "purchase_refund", "card": "K9002-DA-01", "month": 10, "day": 12, "label": "giyim",
             "merchant": "BOYNER KONAK", "amount": D("3000"), "refunds": [(2, D("1200")), (6, D("800"))]},
            # sonraki aya düşen iade
            {"type": "purchase_refund", "card": "K9002-DA-01", "month": 10, "day": 27, "label": "ev-yasam",
             "merchant": "KOCTAS BORNOVA", "amount": D("1800"), "refunds": [(9, D("1800"))]},
            # 6 taksitli alışverişin 2. ayında tam iade: kalan taksitler iptal
            {"type": "purchase_refund", "card": "K9002-DA-01", "month": 9, "day": 5, "label": "elektronik",
             "merchant": "TEKNOSA KARSIYAKA", "amount": D("12000"), "n": 6, "refunds": [(35, "posted")]},
            # süren taksit planı (karşılaştırma için)
            {"type": "installment", "card": "K9002-DA-01", "month": 10, "day": 20, "label": "ev-yasam",
             "merchant": "IKEA BORNOVA", "total": D("9000"), "n": 6},
            # alışverişi olmayan iade (eşleşmez)
            {"type": "refund_only", "card": "K9002-DA-01", "month": 11, "day": 8, "merchant": "AMAZON.COM.TR",
             "amount": D("450"), "mcc": "5999"},
            # 12 taksitli ihtiyaç kredisi (İP4-5 loan): pencereden 3 ay önce başlar, 8. ayda biter → bugün inactive.
            # Etiket kredi-odemesi (22.12.2026); Deniz eğitim dosyasına girmez.
            {"type": "loan", "account": "A9001-DA-01", "first_month": -3, "n": 12, "day": 7, "amount": D("4250"),
             "label": "kredi-odemesi"},
        ],
    },
    # ------------------------------------------------------------------ Ece (yoğun banka kartı senaryosu)
    # İP4-3d-9b baraj kalibrasyonu (D13): bütün alışverişler Marmara banka kartıyla (banka metni + son 2 ayda 09), yarıya
    # yakını listede olmayan yerel işyerlerinde (`local_share`, merchants.LOCAL_TEMPLATES). Eğitim dosyasına girmez;
    # satırlar labels_debit_dense.csv'ye (gerçek kategori, 09 MCC'si, tarih).
    "10000000696": {
        "name": "Ece Kurt", "password": "Test1234", "birth_date": "1996-02-17", "scenario": "yogun-banka-karti",
        "phone": "+90537*****96", "city": "Istanbul", "job": "Eczacı",
        "declared_monthly_income": D("95000"), "card_years": 6, "local_share": 0.45,
        "accounts": [
            {"bank": "9003", "ref": "A9003-EK-01", "product": "Vadesiz TL", "hspTip": "VADESIZ",
             "currency": "TRY", "opened": "2018-09-03", "initial": D("30000"), "kmh_limit": D("0"), "sube": "USKUDAR/ISTANBUL"},
        ],
        "cards": [
            {"bank": "9003", "ref": "K9003-EK-02", "product": "Banka Kartı", "kartTipi": "B", "kartSema": "T",
             "last4": "2468", "linked_account": "A9003-EK-01", "pos_text": True},
        ],
        "incomes": [
            {"account": "A9003-EK-01", "amount": D("95000"), "day": 1, "jitter": 0, "islTur": "EFT", "islAmc": "05",
             "label": "maas", "from": "SIFA ILAC DEPOSU AS", "desc": "MAAS ODEMESI"},
        ],
        "fixed": [],
        "subscriptions": [],
        "spending": {
            "market": (22, D("1.0"), 0.15, {"K9003-EK-02": 1}),
            "yeme_icme": (26, D("1.0"), 0.20, {"K9003-EK-02": 1}),
            "akaryakit": (5, D("1.0"), 0.0, {"K9003-EK-02": 1}),
            "ulasim": (8, D("1.0"), 0.20, {"K9003-EK-02": 1}),
            "giyim": (4, D("1.0"), 0.30, {"K9003-EK-02": 1}),
            "ev_yasam": (3, D("1.0"), 0.20, {"K9003-EK-02": 1}),
            "eglence": (5, D("1.0"), 0.30, {"K9003-EK-02": 1}),
            "saglik_kozmetik": (5, D("1.0"), 0.15, {"K9003-EK-02": 1}),
            "elektronik": (1.5, D("1.0"), 0.40, {"K9003-EK-02": 1}),
            "seyahat": (0.5, D("1.0"), 0.60, {"K9003-EK-02": 1}),
        },
        "events": [],
    },
}
