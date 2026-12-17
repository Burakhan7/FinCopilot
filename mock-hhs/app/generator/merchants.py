"""İşyeri açıklama metinleri (POS / sanal POS formatında, temsili).

Her kategori: (açıklama şablonları, ortalama işlem tutarı TL (2025 Ekim fiyatı), log-normal sigma, internet payı)
Şablondaki {n} rastgele şube/terminal numarası, {ilce} persona şehrine göre ilçe ile doldurulur.
"""

CATEGORIES = {
    "market": {
        "templates": ["MIGROS {n} {ilce} TR", "A101 YENI MAGAZACILIK {ilce}", "BIM BIRLESIK MAGAZALAR {ilce}",
                      "SOK MARKETLER {n} {ilce}", "CARREFOURSA {ilce} TR", "FILE MARKET {ilce}"],
        "online_templates": ["GETIR*BUYUK {n}", "MIGROS SANAL MARKET", "TRENDYOL GO*MARKET"],
        "avg": 520, "sigma": 0.7,
    },
    "yeme_icme": {
        "templates": ["STARBUCKS {ilce} {n}", "KAHVE DUNYASI {ilce}", "BURGER KING {n} {ilce}",
                      "SIMIT SARAYI {ilce}", "LOKANTA {ilce} {n}", "MADO {ilce}"],
        "online_templates": ["YEMEKSEPETI*SIPARIS", "GETIR YEMEK*{n}", "TRENDYOL YEMEK"],
        "avg": 380, "sigma": 0.6,
    },
    "akaryakit": {
        "templates": ["SHELL {ilce} {n}", "OPET {ilce} AKARYAKIT", "BP {ilce} {n}", "PETROL OFISI {ilce}"],
        "online_templates": [],
        "avg": 1900, "sigma": 0.35,
    },
    "ulasim": {
        "templates": ["ISTANBULKART DOLUM {n}", "BILETIX*ULASIM", "MARTI TEKNOLOJI", "BITAKSI*{n}"],
        "online_templates": ["PEGASUS HAVA YOLLARI", "THY ONLINE", "OBILET.COM"],
        "avg": 450, "sigma": 0.9,
    },
    "giyim": {
        "templates": ["LC WAIKIKI {ilce}", "DEFACTO {ilce} {n}", "KOTON {ilce}", "ZARA {ilce} AVM"],
        "online_templates": ["TRENDYOL.COM", "IYZICO*TRENDYOL", "HEPSIBURADA.COM", "FLO*ONLINE"],
        "avg": 1400, "sigma": 0.6,
    },
    "elektronik": {
        "templates": ["MEDIAMARKT {ilce}", "TEKNOSA {ilce} {n}", "VATAN BILGISAYAR {ilce}"],
        "online_templates": ["HEPSIBURADA.COM", "AMAZON.COM.TR", "N11.COM"],
        "avg": 3500, "sigma": 0.8,
    },
    "saglik_kozmetik": {
        "templates": ["ECZANE {ilce} {n}", "GRATIS {ilce}", "WATSONS {ilce}", "ROSSMANN {ilce}"],
        "online_templates": ["TRENDYOL.COM", "WATSONS ONLINE"],
        "avg": 450, "sigma": 0.6,
    },
    "eglence": {
        "templates": ["CINEMAXIMUM {ilce}", "PARAF*BOWLING {ilce}", "BILETIX*ETKINLIK"],
        "online_templates": ["STEAM PURCHASE", "PLAYSTATION NETWORK", "BILETIX.COM"],
        "avg": 600, "sigma": 0.6,
    },
    "ev_yasam": {
        "templates": ["KOCTAS {ilce}", "IKEA {ilce}", "ENGLISH HOME {ilce}"],
        "online_templates": ["HEPSIBURADA.COM", "TRENDYOL.COM"],
        "avg": 1200, "sigma": 0.7,
    },
    "seyahat": {
        "templates": ["OTEL {ilce} {n}", "AVIS RENT A CAR"],
        "online_templates": ["BOOKING.COM", "PEGASUS HAVA YOLLARI", "AIRBNB * HM{n}"],
        "avg": 4500, "sigma": 0.6,
    },
}

DISTRICTS = {
    "Manisa": ["YUNUSEMRE", "SEHZADELER", "MANISA"],
    "Istanbul": ["KADIKOY", "ATASEHIR", "BESIKTAS", "USKUDAR", "MALTEPE"],
    "Izmir": ["KONAK", "BORNOVA", "KARSIYAKA", "ALSANCAK"],
}

FOREIGN_TEMPLATES = ["AMAZON MKTPLACE PMTS", "UBER *TRIP", "APPLE.COM/BILL"]

# ------------------------------------------------------------------ MCC (ÖHVPS 09 `saticiKategoriKodu`, ISO 18245)
# Mock için temsili atama: her şablona tipik ISO 18245 satıcı kategori kodu. Gerçek bankada aynı işyerine farklı kod
# atanmış olabilir; bu tablo backend'in kesin MCC listesinin (`mcc_categories`) kaynağı DEĞİLDİR.
MCC_BY_CATEGORY = {
    "market": "5411", "yeme_icme": "5814", "akaryakit": "5541", "ulasim": "4111", "giyim": "5651",
    "elektronik": "5732", "saglik_kozmetik": "5977", "eglence": "7832", "ev_yasam": "5712", "seyahat": "7011",
    "abonelik": "4899", "telefon-internet": "4814", "diger": "5999",
}
MCC_BY_TEMPLATE = {
    "LOKANTA {ilce} {n}": "5812", "MADO {ilce}": "5812",
    "BILETIX*ULASIM": "4111", "MARTI TEKNOLOJI": "4789", "BITAKSI*{n}": "4121",
    "PEGASUS HAVA YOLLARI": "4511", "THY ONLINE": "4511", "OBILET.COM": "4131",
    "TRENDYOL.COM": "5399", "IYZICO*TRENDYOL": "5399", "HEPSIBURADA.COM": "5399", "FLO*ONLINE": "5661",
    "AMAZON.COM.TR": "5399", "N11.COM": "5399",
    "ECZANE {ilce} {n}": "5912",
    "PARAF*BOWLING {ilce}": "7933", "BILETIX*ETKINLIK": "7922", "BILETIX.COM": "7922",
    "STEAM PURCHASE": "5816", "PLAYSTATION NETWORK": "5816",
    "KOCTAS {ilce}": "5200", "ENGLISH HOME {ilce}": "5719",
    "AVIS RENT A CAR": "7512", "BOOKING.COM": "4722", "AIRBNB * HM{n}": "4722",
    "SPOTIFY P2F8A1 STOCKHOLM": "5815", "SPOTIFY P3K9Q2 STOCKHOLM": "5815", "NETFLIX.COM": "4899",
    "GOOGLE *YOUTUBEPREMIUM": "5815", "APPLE.COM/BILL ICLOUD": "5818", "MACFIT SPOR {ilce}": "7997",
    "ADOBE *CREATIVE CLOUD": "5734", "FIGMA MONTHLY": "5734", "OPENAI *CHATGPT SUBSCR": "5734",
    "ALBERT HEIJN AMSTERDAM": "5411", "GVB TICKETS AMSTERDAM": "4111", "CAFE DE JAREN AMSTERDAM": "5812",
    "YENILENMIS TELEFON*EASYCEP": "5732", "MEDIAMARKT ATASEHIR": "5732", "VATAN BILGISAYAR KONAK": "5732",
    "IYZICO*KUZEY KIRTASIYE": "5943",
}


def mcc_for(template: str, label: str | None) -> str:
    """Şablona özel kod, yoksa kategorinin kodu, yoksa 5999 (çeşitli perakende)."""
    if template in MCC_BY_TEMPLATE:
        return MCC_BY_TEMPLATE[template]
    return MCC_BY_CATEGORY.get((label or "").replace("-", "_"), MCC_BY_CATEGORY.get(label or "", "5999"))
