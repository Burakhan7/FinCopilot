"""Türkiye'de yaygın zincirlerin listesini OpenStreetMap'ten üretir (MerchantCatalog'un ikinci kaynağı).

Liste elle seçilmez: geliştirme/test satırlarına bakılmaması için bütün seçim aşağıdaki sabit kurallarla yapılır.
1. Kaynak: Geofabrik'in tarihli Türkiye dosyası (ODbL, © OpenStreetMap katkıcıları); `brand` etiketi olan her yer.
2. Marka adı DescriptionNormalizer ile sadeleşir; aynı ada inen yazımlar birleşir.
3. En az MIN_PLACES yerde geçen marka alınır.
4. Kategori, yerlerin OSM etiketinden (shop/amenity/...) CATEGORY tablosuyla bulunur; kategorisi bilinen yerlerin en az
   MIN_SHARE'i aynı kategorideyse atanır, değilse boş kalır (işyeri tanınır, kategori modele kalır).
5. Eşleşme türü: OSM'de adı markayla başlayan bütün yerlerin (marka etiketi olsun olmasın) en az MIN_SHARE'i markanın
   kategorisindeyse `prefix`, değilse `exact`. Böylece genel bir sözcük olan marka ("BEST") başka işyerlerini yutmaz.
6. Yalnızca banka/ATM/kargo gibi kapsam dışı (SKIP) yerlerden oluşan markalar ve MIN_LENGTH'ten kısa adlar atılır.

    pip install osmium
    python api/tools/brands/build_brands.py turkey-261213.osm.pbf
"""
from __future__ import annotations

import csv
import re
import sys
import unicodedata
from collections import Counter, defaultdict
from pathlib import Path

REPO = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(REPO / "ai-service"))
from app.normalizer import normalize  # noqa: E402  (.NET ile eşliği testli)

OUT = REPO / "api/src/FinCopilot.Infrastructure/Persistence/Seed/osm_brands.csv"
MIN_PLACES = 10
MIN_SHARE = 0.70
MIN_LENGTH = 3

# OSM etiketi → K1 kategorisi. Alt türler ai-service/train/lexicon.py'deki sektör tanımlarıyla aynı yönde.
CATEGORY: dict[str, dict[str, str]] = {
    "shop": {
        **dict.fromkeys(["supermarket", "convenience", "greengrocer", "butcher", "deli", "dairy", "cheese", "seafood",
                         "nuts", "spices", "wholesale", "farm", "health_food", "water", "frozen_food", "alcohol",
                         "beverages", "food", "grocery"], "market"),
        **dict.fromkeys(["bakery", "pastry", "confectionery", "chocolate", "coffee", "tea", "ice_cream"], "yeme-icme"),
        **dict.fromkeys(["clothes", "shoes", "bag", "fashion_accessories", "boutique", "leather", "fashion",
                         "underwear", "fabric"], "giyim"),
        **dict.fromkeys(["electronics", "computer", "mobile_phone", "hifi", "appliance", "camera", "photo",
                         "printer_ink"], "elektronik"),
        **dict.fromkeys(["chemist", "cosmetics", "perfumery", "beauty", "hairdresser", "optician", "medical_supply",
                         "hearing_aids", "massage"], "saglik-kozmetik"),
        **dict.fromkeys(["furniture", "doityourself", "hardware", "houseware", "bed", "interior_decoration", "kitchen",
                         "curtain", "carpet", "garden_centre", "paint", "lighting", "florist", "household_linen",
                         "tableware", "bathroom_furnishing", "tiles", "flooring"], "ev-yasam"),
        **dict.fromkeys(["books", "stationery"], "egitim"),
        "travel_agency": "seyahat",
        **dict.fromkeys(["lottery", "bookmaker"], "eglence"),
        **dict.fromkeys(["car", "car_repair", "car_parts", "tyres", "motorcycle", "pet", "laundry", "dry_cleaning",
                         "copyshop", "jewelry", "watches"], "diger"),
    },
    "amenity": {
        "fuel": "akaryakit",
        **dict.fromkeys(["restaurant", "cafe", "fast_food", "bar", "pub", "food_court", "ice_cream"], "yeme-icme"),
        **dict.fromkeys(["pharmacy", "clinic", "dentist", "hospital", "doctors"], "saglik-kozmetik"),
        **dict.fromkeys(["cinema", "theatre"], "eglence"),
        "car_rental": "seyahat",
        **dict.fromkeys(["school", "kindergarten", "university", "college", "language_school", "prep_school",
                         "driving_school"], "egitim"),
        **dict.fromkeys(["parking", "bicycle_rental", "kick-scooter_rental", "taxi"], "ulasim"),
        "car_wash": "diger",
    },
    "healthcare": dict.fromkeys(["laboratory", "clinic", "hospital", "pharmacy", "dentist", "optometrist"],
                                "saglik-kozmetik"),
    "tourism": dict.fromkeys(["hotel", "motel", "hostel", "apartment", "guest_house"], "seyahat"),
    "leisure": {"fitness_centre": "abonelik"},
}
SKIP = {"amenity": {"bank", "atm", "payment_terminal", "bureau_de_change", "post_office", "parcel_locker",
                    "charging_station", "vending_machine", "recycling", "drinking_water"}}


def kind_of(tags) -> tuple[str, str | None]:
    """("kategori", slug) · ("atla", None) · ("belirsiz", None)"""
    for key, table in CATEGORY.items():
        value = (tags.get(key) or "").split(";")[0].strip()
        if value in table:
            return "kategori", table[value]
    if any(tags.get(k) in values for k, values in SKIP.items()):
        return "atla", None
    return "belirsiz", None


def simplify(text: str) -> str:
    """Türkçe dışı aksanlar da düşer (Škoda → SKODA); ekstreler ASCII yazar."""
    decomposed = unicodedata.normalize("NFKD", text)
    return normalize("".join(c for c in decomposed if not unicodedata.combining(c)))


def collect(path: str):
    import osmium

    names: Counter = Counter()  # (sadeleşmiş ad, kategori) → yer sayısı
    spellings: dict[str, Counter] = defaultdict(Counter)
    kinds: dict[str, Counter] = defaultdict(Counter)
    for obj in osmium.FileProcessor(path).with_filter(osmium.filter.KeyFilter("brand", "name")):
        kind, slug = kind_of(obj.tags)
        if kind == "kategori" and "name" in obj.tags:
            names[simplify(obj.tags["name"]), slug] += 1
        for raw in (obj.tags.get("brand") or "").split(";"):
            key = simplify(raw)
            if key:
                spellings[key][raw.strip()] += 1
                kinds[key][kind, slug] += 1
    return spellings, kinds, names


def match_type(pattern: str, category: str, names: Counter) -> str:
    if not category:
        return "prefix"
    starts = re.compile(re.escape(pattern) + r"(?![A-Z0-9])")
    hits = Counter()
    for (name, slug), n in names.items():
        if starts.match(name):
            hits[slug] += n
    total = sum(hits.values())
    return "prefix" if total == 0 or hits[category] / total >= MIN_SHARE else "exact"


def select(spellings, kinds, names) -> list[dict]:
    rows = []
    for key, counter in kinds.items():
        places = sum(n for (k, _), n in counter.items() if k != "atla")
        if places < MIN_PLACES or len(key) < MIN_LENGTH:
            continue
        known = Counter({slug: n for (k, slug), n in counter.items() if k == "kategori"})
        category = ""
        if known:
            slug, n = min(known.items(), key=lambda p: (-p[1], p[0]))
            category = slug if n / sum(known.values()) >= MIN_SHARE else ""
        display = min(spellings[key].items(), key=lambda p: (-p[1], p[0]))[0]
        rows.append({"pattern": key, "display": display, "category": category,
                     "match": match_type(key, category, names), "places": places})
    return sorted(rows, key=lambda r: (-r["places"], r["pattern"]))


def main(argv: list[str]) -> int:
    if len(argv) not in (1, 2):
        print(__doc__)
        return 2
    rows = select(*collect(argv[0]))
    out = Path(argv[1]) if len(argv) == 2 else OUT
    with out.open("w", encoding="utf-8", newline="") as f:
        w = csv.DictWriter(f, fieldnames=["pattern", "display", "category", "match", "places"], lineterminator="\n")
        w.writeheader()
        w.writerows(rows)
    print(f"{len(rows)} marka ({sum(1 for r in rows if not r['category'])} kategorisiz) -> {out}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
