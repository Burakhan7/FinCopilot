"""Banka açıklaması normalizasyonu.

api/src/FinCopilot.Application/Enrichment/DescriptionNormalizer.cs'nin birebir karşılığı: eğitim ve tahmin, .NET'in
kural aşamalarında gördüğü metnin aynısını görür. Değişiklik iki tarafa birlikte yapılır; ortak test vakaları
tests/normalizer_cases.json (.NET DescriptionNormalizerTests ile aynı).

1. Büyük harf, Türkçe karakterler ASCII'ye katlanır (İ→I, Ş→S, Ğ→G, Ü→U, Ö→O, Ç→C).
2. `*` ayrı token olur; kesme işareti silinir; harf, rakam ve `. / & -` dışındaki karakterler boşluk olur.
3. İlk token hariç: sadece rakamdan oluşan bloklar, il/ilçe adları, ülke ekleri (TR…) silinir.
4. Tek başına `-` silinir, art arda/uçtaki `*` temizlenir, boşluklar teke iner.
"""
from __future__ import annotations

_FOLD = {
    "İ": "I", "I": "I", "ı": "I", "Î": "I", "Ì": "I", "Í": "I",
    "Ş": "S", "Ğ": "G",
    "Ü": "U", "Û": "U", "Ù": "U", "Ú": "U",
    "Ö": "O", "Ô": "O", "Ò": "O", "Ó": "O",
    "Ç": "C",
    "Â": "A", "À": "A", "Á": "A", "Ä": "A",
    "Ê": "E", "È": "E", "É": "E",
}
_DROP = {"'", "’", "`", "̇"}
_KEEP_PUNCT = {".", "/", "&", "-"}

COUNTRY_SUFFIXES = {"TR", "TUR", "TURKEY", "TURKIYE"}

# .NET DescriptionNormalizer.Places ile aynı liste (kişi adı olabilecek yer adları bilerek yok).
PLACES = {
    # İller
    "ADANA", "ADIYAMAN", "AFYONKARAHISAR", "AFYON", "AGRI", "AMASYA", "ANKARA", "ANTALYA", "ARTVIN", "AYDIN",
    "BALIKESIR", "BILECIK", "BINGOL", "BITLIS", "BOLU", "BURDUR", "BURSA", "CANAKKALE", "CANKIRI", "CORUM",
    "DENIZLI", "DIYARBAKIR", "EDIRNE", "ELAZIG", "ERZINCAN", "ERZURUM", "ESKISEHIR", "GAZIANTEP", "ANTEP",
    "GIRESUN", "GUMUSHANE", "HAKKARI", "HATAY", "ISPARTA", "MERSIN", "ICEL", "ISTANBUL", "IST", "IZMIR",
    "KARS", "KASTAMONU", "KAYSERI", "KIRKLARELI", "KIRSEHIR", "KOCAELI", "IZMIT", "KONYA", "KUTAHYA",
    "MALATYA", "MANISA", "KAHRAMANMARAS", "MARAS", "MARDIN", "MUGLA", "MUS", "NEVSEHIR", "NIGDE", "ORDU",
    "RIZE", "SAKARYA", "ADAPAZARI", "SAMSUN", "SIIRT", "SINOP", "SIVAS", "TEKIRDAG", "TOKAT", "TRABZON",
    "TUNCELI", "SANLIURFA", "URFA", "USAK", "VAN", "YOZGAT", "ZONGULDAK", "AKSARAY", "BAYBURT", "KARAMAN",
    "KIRIKKALE", "BATMAN", "SIRNAK", "BARTIN", "ARDAHAN", "IGDIR", "YALOVA", "KARABUK", "KILIS", "OSMANIYE",
    "DUZCE",
    # Mock HHS ilçeleri
    "YUNUSEMRE", "SEHZADELER", "KADIKOY", "ATASEHIR", "BESIKTAS", "USKUDAR", "MALTEPE", "KONAK", "BORNOVA",
    "KARSIYAKA", "ALSANCAK",
    # İstanbul
    "SISLI", "BAKIRKOY", "BEYOGLU", "SARIYER", "BEYLIKDUZU", "ESENYURT", "PENDIK", "UMRANIYE", "BAGCILAR",
    "BAHCELIEVLER", "ZEYTINBURNU", "GAZIOSMANPASA", "KAGITHANE", "MECIDIYEKOY", "NISANTASI", "BOSTANCI",
    "ATAKOY", "KUCUKCEKMECE", "BUYUKCEKMECE", "AVCILAR", "SULTANBEYLI", "SANCAKTEPE", "CEKMEKOY", "TUZLA",
    # Ankara
    "CANKAYA", "KECIOREN", "YENIMAHALLE", "ETIMESGUT", "SINCAN", "MAMAK", "KIZILAY", "GOLBASI",
    # İzmir
    "BUCA", "BAYRAKLI", "CIGLI", "GAZIEMIR", "NARLIDERE", "BALCOVA", "KARABAGLAR",
    # Diğer büyükşehirler
    "NILUFER", "OSMANGAZI", "MURATPASA", "KONYAALTI", "SELCUKLU", "MERAM", "SEYHAN", "CUKUROVA",
    "TEPEBASI", "ODUNPAZARI", "ATAKUM", "ILKADIM", "ORTAHISAR",
}


def _upper_invariant(text: str) -> str:
    """.NET ToUpperInvariant: tek karakter eşlemesi (Python'un "ß"→"SS" gibi genişletmeleri yapılmaz)."""
    out = []
    for ch in text:
        up = ch.upper()
        out.append(up if len(up) == 1 else ch)
    return "".join(out)


def _is_number_block(token: str) -> bool:
    has_digit = False
    for ch in token:
        if "0" <= ch <= "9":
            has_digit = True
        elif ch not in ".-/":
            return False
    return has_digit


def normalize(text: str | None) -> str:
    if text is None or not text.strip():
        return ""

    buf = []
    for raw in _upper_invariant(text):
        # ToUpperInvariant 'ı'yı büyütmez; Python büyütür ("I"). İkisi de katlamada "I" olur.
        c = _FOLD.get(raw, raw)
        if c in _DROP:
            continue
        if c == "*":
            buf.append(" * ")
        elif "A" <= c <= "Z" or "0" <= c <= "9" or c in _KEEP_PUNCT:
            buf.append(c)
        else:
            buf.append(" ")

    tokens = "".join(buf).split()
    kept: list[str] = []
    for i, t in enumerate(tokens):
        if t == "-" or (i > 0 and (_is_number_block(t) or t in PLACES or t in COUNTRY_SUFFIXES)):
            continue
        if t == "*" and kept and kept[-1] == "*":
            continue
        kept.append(t)

    start, end = 0, len(kept)
    while start < end and kept[start] == "*":
        start += 1
    while end > start and kept[end - 1] == "*":
        end -= 1
    return " ".join(kept[start:end])
