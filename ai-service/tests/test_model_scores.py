"""eval/model_scores.py: modele .NET'in banka kartı alışverişi için göndereceği girdi."""
from app.features import to_record
from eval.model_scores import items_of


def test_debit_purchase_item_uses_the_bare_merchant_name():
    row = {"plain": "ZQX KASAP 12 KADIKOY", "amount": "412.30",
           "description": "POS ALIŞVERİŞ (YURTİÇİ) KART NO : **** İŞYERİ : ZQX KASAP 12 KADIKOY MUTABAKAT : 1"}
    [item] = items_of([row])
    assert item["description"] == "ZQX KASAP 12 KADIKOY"
    record = to_record(item)
    assert "POS" not in record["text"].upper()
    assert record["meta"].split()[:5] == ["kind=account", "tur=UYE_ISYERI_ISLEMLERI", "amc=99", "dir=B", "kanal=D"]
