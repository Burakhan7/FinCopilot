"""Python ve .NET aynı normalizasyonu ve kategori listesini kullanmalı (eğitim ve tahmin aynı girdiyi görsün)."""
import re

from app import normalizer
from app.categories import CATEGORIES, SLUGS

from .conftest import dotnet_file

NORMALIZER_TESTS = "api/tests/FinCopilot.UnitTests/Enrichment/DescriptionNormalizerTests.cs"
NORMALIZER = "api/src/FinCopilot.Application/Enrichment/DescriptionNormalizer.cs"
CATALOG = "api/src/FinCopilot.Domain/Enrichment/CategoryCatalog.cs"


def _cs_string(literal: str) -> str | None:
    if literal == "null":
        return None
    return literal[1:-1].replace('\\"', '"').replace("\\\\", "\\")


def test_normalizer_passes_dotnet_test_cases():
    source = dotnet_file(NORMALIZER_TESTS).read_text(encoding="utf-8")
    cases = re.findall(r'\[InlineData\((null|"(?:[^"\\]|\\.)*"), ("(?:[^"\\]|\\.)*")\)\]', source)
    assert len(cases) >= 25
    for raw, expected in cases:
        assert normalizer.normalize(_cs_string(raw)) == _cs_string(expected), raw


def test_normalizer_is_idempotent():
    for raw in ["MIGROS 4521 KADIKOY TR", "GETIR*BUYUK 1234", "İGDAŞ doğalgaz", "TRENDYOL GO*MARKET"]:
        once = normalizer.normalize(raw)
        assert normalizer.normalize(once) == once


def test_place_and_suffix_lists_match_dotnet():
    source = dotnet_file(NORMALIZER).read_text(encoding="utf-8")
    places_block = source[source.index("Places ="):]
    places_block = places_block[:places_block.index("];")]
    assert set(re.findall(r'"([A-Z]+)"', places_block)) == normalizer.PLACES
    suffix_line = next(line for line in source.splitlines() if "CountrySuffixes =" in line)
    assert set(re.findall(r'"([A-Z]+)"', suffix_line)) == normalizer.COUNTRY_SUFFIXES


def test_categories_match_dotnet_catalog():
    source = dotnet_file(CATALOG).read_text(encoding="utf-8")
    found = re.findall(r'C\(\d+, "([a-z\-]+)", "[^"]+", "[a-z_]+"((?:, \w+: [^,)]+)*)\)', source)
    assert {slug for slug, _ in found} == SLUGS
    flags = {slug: rest for slug, rest in found}
    for c in CATEGORIES:
        assert ("income: true" in flags[c.slug]) == c.income, c.slug
        assert ("transfer: true" in flags[c.slug]) == c.transfer, c.slug
        assert ("parent:" in flags[c.slug]) == (c.parent is not None), c.slug
