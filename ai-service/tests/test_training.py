import csv

import pytest

from app.features import amount_bucket, meta_of, text_of
from train import dataset
from train.train import train


def test_synthetic_and_manual_sets_are_valid():
    synthetic = dataset.load(dataset.SYNTHETIC)
    assert len(synthetic) > 1000 and all(r["group"] for r in synthetic)
    manual = dataset.load(dataset.HOLDOUT)
    assert 200 <= len(manual) <= 300
    assert {r["checked"] for r in manual} <= {"evet", "hayir"}
    # Elle set şablon dışı olmalı: normalize açıklaması sentetikteki hiçbir açıklamayla aynı değil.
    seen = {text_of(r["description"], None) for r in synthetic}
    assert not [r["description"] for r in manual if text_of(r["description"], None) in seen]


def test_unknown_label_is_rejected(tmp_path):
    path = tmp_path / "x.csv"
    with path.open("w", encoding="utf-8", newline="") as f:
        w = csv.DictWriter(f, fieldnames=dataset.REQUIRED)
        w.writeheader()
        w.writerow({"kind": "card", "description": "X", "counterparty": "", "islTur": "ALISVERIS", "islAmc": "",
                    "direction": "B", "kanal": "", "amount": "1.00", "label": "uydurma"})
    with pytest.raises(ValueError, match="uydurma"):
        dataset.load(path)


def test_training_is_deterministic():
    rows = dataset.load(dataset.SYNTHETIC)[::4]
    probe = dataset.items(dataset.load(dataset.HOLDOUT)[:40])
    from app.features import to_record
    a = train(rows, 4.0).predict_proba([to_record(i) for i in probe])
    b = train(rows, 4.0).predict_proba([to_record(i) for i in probe])
    assert (a == b).all()


def test_features():
    assert text_of("EFT - PERA YAYINCILIK AS - fatura 2026/011", "PERA YAYINCILIK AS") == \
        "EFT PERA YAYINCILIK AS FATURA"
    assert text_of("FAST GIDEN - X", "SELIN AKSOY") == "FAST GIDEN X SELIN AKSOY"
    assert amount_bucket("520.00") == "amt=9" and amount_bucket(None) == "amt=?" and amount_bucket("0") == "amt=0"
    assert meta_of({"kind": "card", "islTur": "ALISVERIS", "direction": "B", "amount": "15"}) == \
        "kind=card tur=ALISVERIS amc=- dir=B kanal=- amt=3"
