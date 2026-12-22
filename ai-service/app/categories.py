"""K1 birleşik kategori listesi.

api/src/FinCopilot.Domain/Enrichment/CategoryCatalog.cs ile aynı slug'lar (kimlikler .NET'te; burada sadece slug).
Yalnız kuralların skoru ölçülürken kullanılan varsayılanı da verir.
"""
from __future__ import annotations

from typing import NamedTuple


class Category(NamedTuple):
    slug: str
    name: str
    income: bool = False
    transfer: bool = False
    parent: str | None = None


CATEGORIES: tuple[Category, ...] = (
    Category("market", "Market"),
    Category("yeme-icme", "Yeme-İçme"),
    Category("akaryakit", "Akaryakıt"),
    Category("ulasim", "Ulaşım"),
    Category("giyim", "Giyim"),
    Category("elektronik", "Elektronik"),
    Category("saglik-kozmetik", "Sağlık ve Kozmetik"),
    Category("eglence", "Eğlence"),
    Category("ev-yasam", "Ev ve Yaşam"),
    Category("seyahat", "Seyahat"),
    Category("abonelik", "Abonelik"),
    Category("fatura", "Fatura"),
    Category("kira", "Kira"),
    Category("aidat", "Aidat"),
    Category("egitim", "Eğitim"),
    Category("vergi-sgk", "Vergi ve SGK"),
    Category("banka-masrafi", "Banka Masrafı"),
    Category("kredi-odemesi", "Kredi Ödemesi"),
    Category("kredi-karti-odemesi", "Kredi Kartı Ödemesi", transfer=True),
    Category("nakit-cekim", "Nakit Çekim"),
    Category("transfer-giden", "Giden Transfer", transfer=True),
    Category("diger", "Diğer"),
    Category("elektrik", "Elektrik", parent="fatura"),
    Category("dogalgaz", "Doğalgaz", parent="fatura"),
    Category("su", "Su", parent="fatura"),
    Category("telefon-internet", "Telefon ve İnternet", parent="fatura"),
    Category("maas", "Maaş", income=True),
    Category("burs-harclik", "Burs ve Harçlık", income=True),
    Category("serbest-gelir", "Serbest Gelir", income=True),
    Category("transfer-gelen", "Gelen Transfer", income=True, transfer=True),
    Category("iade", "İade", income=True),
    Category("diger-gelir", "Diğer Gelir", income=True),
    Category("kendi-hesaplari-arasi", "Hesaplarım Arası", transfer=True),
)

SLUGS = frozenset(c.slug for c in CATEGORIES)


def fallback_for(direction: str | None) -> str:
    """Hiçbir aşama karar veremediğinde: para girişi (A) → diger-gelir, değilse diger.

    Gelirin `diger` (gider) olarak yazılması harcama analizini bozar; yön her işlemde bellidir.
    """
    return "diger-gelir" if direction == "A" else "diger"
