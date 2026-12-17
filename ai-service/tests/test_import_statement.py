"""Excel ekstre dönüştürücüsü: kimlik izleri silinir, yön/tür/etiket doğru çıkar. Örnekler uydurmadır."""
import pytest

from eval import import_statement as imp
from eval.test_set import _PATTERNS

HEADER = ["Tarih", "Fiş No", "Açıklama", "İşlem Tutarı", "Bakiye", "Label"]


def sheet(*rows):
    return [("01.01.2026 - 31.01.2026 tarihleri arasındaki hesap hareketleri",), ("Hesap Numarası",), ("IBAN",),
            ("Hesap Hareketleri",), tuple(HEADER), *rows]


def row(description, amount, label):
    return ("01.01.2026", "123", description, amount, 1000.0, label)


def test_card_purchase_is_redacted_and_typed():
    [r] = imp.convert(sheet(row("POS SATIS (TL) KART NO: 4543 69** **** 1234 ISYERI: ORNEK KAFE PROV: 123456", -85.5,
                                "yeme-icme")))
    assert "4543" not in r["description"] and "KART NO: **** ISYERI" in r["description"]
    assert (r["kind"], r["islTur"], r["direction"], r["amount"], r["label"]) == (
        "account", "UYE_ISYERI_ISLEMLERI", "B", "85.50", "yeme-icme")
    assert "ORNEK KAFE" in r["description"]


@pytest.mark.parametrize("text", ["ATM PARA CEKME KART:454360******1234 SUBE: X", "KK ODEME KART NO: 4543 **** **** 1234"])
def test_masked_card_forms(text):
    [r] = imp.convert(sheet(row(text, -100, "nakit-cekim")))
    assert not _PATTERNS["kart numarası"].search(r["description"])


def test_sender_name_becomes_person_or_owner():
    rows = sheet(row("GÖND: Ayşe Örnek 0010-ORNEK BANKASI A.Ş. FAST harçlık", 500, "burs-harclik"),
                 row("GÖND: AHMET SAHIN 0062-ORNEK BANKASI A.Ş. FAST", 200, "transfer-gelen"))
    a, b = imp.convert(rows, owner="Ahmet Şahin")
    assert "AYŞE" not in a["description"] and a["counterparty"] == imp.PERSON_TOKEN
    assert a["islTur"] == "FAST" and a["direction"] == "A"
    assert b["counterparty"] == imp.OWNER_TOKEN and "SAHIN" not in b["description"]
    assert b["label"] == "kendi-hesaplari-arasi" and b["owner"] == imp.OWNER_TOKEN


def test_iban_transfer_party_and_number_removed():
    [r] = imp.convert(sheet(row("ORNEK BANKASI A.Ş./TR330006100519786457841326-MEHMET ORNEK/kira", -12000, "kira")))
    assert "TR33" not in r["description"] and "MEHMET" not in r["description"]
    assert r["counterparty"] == imp.PERSON_TOKEN and r["description"].endswith("/KİRA")


def test_owner_name_elsewhere_and_long_numbers():
    [r] = imp.convert(sheet(row("12345678901 - 12345678902 virman, Ahmet Şahin", -50, "kendi-hesaplari-arasi")),
                      owner="Ahmet Şahin")
    assert "12345678901" not in r["description"] and "ŞAHİN" not in r["description"]
    assert imp.OWNER_TOKEN in r["description"]


def test_footer_skipped_and_label_aliases():
    stats = imp.Stats()
    rows = imp.convert(sheet(row("KK ODEME", -10, "kredi kartı ödeme"), (None, None, None, "Borç:-10", "Alacak:0", None)),
                       stats=stats)
    assert [r["label"] for r in rows] == ["kredi-karti-odemesi"]
    assert (stats.rows, stats.skipped, stats.relabelled) == (1, 1, 1)


def test_missing_label_is_reported():
    stats = imp.Stats()
    imp.convert(sheet(row("BSMV", -1, None), row("X", -1, "uydurma")), source="a.xlsx", stats=stats)
    assert stats.errors == ["a.xlsx satır 6: etiket boş", "a.xlsx satır 7: etiket 'uydurma'"]


def test_only_explicit_words_set_type():
    assert imp.isl_tur("BSMV TAHSILAT") == ""
    assert imp.isl_tur("ORNEK HAVALE ÜCRETİ") == "HAVALE"


def test_missing_header():
    with pytest.raises(ValueError):
        imp.convert([("a", "b")])
