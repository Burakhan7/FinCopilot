import csv
import random

import pytest

from app.categories import SLUGS
from app.features import amount_bucket, meta_of, text_of
from app.normalizer import COUNTRY_SUFFIXES, PLACES, normalize
from train import augment, dataset
from train.lexicon import LEXICON
from train.train import train


def test_synthetic_and_manual_sets_are_valid():
    synthetic = dataset.load(dataset.SYNTHETIC)
    assert len(synthetic) > 1000 and all(r["group"] for r in synthetic)
    manual = dataset.load(dataset.DEV)
    assert 200 <= len(manual) <= 300
    assert {r["checked"] for r in manual} <= {"evet", "hayir"}


def test_no_leakage_between_training_and_manual_set():
    """Elle set eğitimde görülmemiş olmalı: eğitim (sentetik + sözlük + adlar + transferler) ile elle setin
    normalize açıklamalarının kesişimi boş."""
    training = {text_of(r["description"], None) for r in dataset.training_rows()}
    manual = dataset.load(dataset.DEV)
    leaked = [r["description"] for r in manual if text_of(r["description"], None) in training]
    assert leaked == []


def test_augmentation_is_deterministic_and_valid():
    a, b = augment.build(), augment.build()
    assert a == b and len(a) > 1000
    assert {r["label"] for r in a} <= SLUGS
    assert {tuple(sorted(r)) for r in a} == {tuple(sorted(dataset.load(dataset.SYNTHETIC)[0]))}
    # Sözlük sözcükleri normalizer'ın sildiği yer adı / ülke eki olmamalı (öğrenilemezdi).
    for words, _ in LEXICON.values():
        for w in words:
            assert normalize(w) == w and not any(t in PLACES or t in COUNTRY_SUFFIXES for t in w.split()), w


def test_names_file_is_optional_and_validated(tmp_path):
    assert augment.name_rows(random.Random(1), tmp_path / "yok.csv") == []
    path = tmp_path / "names.csv"
    path.write_text("category,name,model\nmarket,OZKAN SARKUTERI,m\nuydurma,X,m\n", encoding="utf-8")
    rows = augment.name_rows(random.Random(1), path)
    assert len(rows) == 2 * augment.PER_NAME and {r["group"] for r in rows} >= {"aug:llm:market:OZKAN SARKUTERI"}
    with pytest.raises(ValueError, match="uydurma"):
        dataset.validate(rows, "names")
    if augment.NAMES.exists():  # repodaki dosya
        dataset.validate(augment.name_rows(random.Random(1)), "augment_names.csv")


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
    probe = dataset.items(dataset.load(dataset.DEV)[:40])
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
        "kind=card tur=- amc=- dir=B kanal=- taksit=0 amt=3"  # kartta islTur yok (ÖHVPS 09)
