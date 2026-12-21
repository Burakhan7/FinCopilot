import pytest

from eval import evaluate, test_set
from train import dataset

TEMPLATE = dataset.ROOT / "data" / "test_real.template.csv"


def test_d10_collapses_person_transfers_by_direction_but_not_own_accounts():
    rows = [{"direction": "A"}, {"direction": "B"}, {"direction": "A"}, {"direction": "B"}]
    types = ["transfer_person", "transfer_person", "transfer_person", "debit_purchase"]
    assert evaluate.d10(["burs-harclik", "kira", "kendi-hesaplari-arasi", "diger"], rows, types) == \
        ["transfer-gelen", "transfer-giden", "kendi-hesaplari-arasi", "diger"]


def test_rules_win_and_model_fills_the_rest():
    assert evaluate.cascade(["kira", None], [("market", 0.9), ("giyim", 0.1)]) == ["kira", "giyim"]


@pytest.mark.parametrize("kind,tur,direction,expected", [
    ("card", "ALISVERIS", "B", True), ("card", "TAKSITLI_ALISVERIS", "B", True), ("card", "FAIZ", "B", False),
    ("card", "ALISVERIS", "A", False), ("account", "UYE_ISYERI_ISLEMLERI", "B", True), ("account", "EFT", "B", False)])
def test_purchase_rows(kind, tur, direction, expected):
    assert evaluate.is_purchase({"kind": kind, "islTur": tur, "direction": direction}) is expected


def test_macro_f1_counts_only_true_classes_and_interval_contains_it():
    y, pred = ["a", "a", "b", "b"], ["a", "a", "b", "c"]
    assert evaluate.macro_f1(y, pred) == pytest.approx((1 + 2 / 3) / 2)
    low, high = evaluate.interval(y, pred, samples=200)
    assert low <= evaluate.macro_f1(y, pred) <= high


def test_predictions_are_cached_until_data_changes(tmp_path):
    calls = []

    def fit(name, training, sets, seed):
        calls.append((name, seed))
        return [[("market", 0.5)] * len(s) for s in sets]

    rows = dataset.load(TEMPLATE)
    args = dict(cache=tmp_path, fit=fit)
    first = evaluate.predictions("berturk", rows, {"dev": rows}, [1, 2], **args)
    assert first == evaluate.predictions("berturk", rows, {"dev": rows}, [1, 2], **args)
    assert calls == [("berturk", 1), ("berturk", 2)] and len(first["dev"]) == 2
    evaluate.predictions("berturk", rows[:-1], {"dev": rows}, [1], **args)
    evaluate.predictions("tfidf", rows, {"dev": rows}, [1, 2], **args)  # deterministik: tek eğitim
    assert calls[2:] == [("berturk", 1), ("tfidf", 1)]


def test_baseline_reads_only_the_cache(tmp_path):
    rows = dataset.load(TEMPLATE)
    fit = lambda name, training, sets, seed: [[("market", 0.5)] * len(s) for s in sets]
    first = evaluate.predictions("tfidf", rows, {"dev": rows}, [1], cache=tmp_path, fit=fit)
    key = evaluate.model_key(rows)
    assert evaluate.predictions("tfidf", None, {"dev": rows}, [1], cache=tmp_path, train_key=key) == first
    with pytest.raises(SystemExit, match="önbellekte yok"):
        evaluate.predictions("berturk", None, {"dev": rows}, [1], cache=tmp_path, train_key=key)


def test_model_key_changes_with_the_model_input_code(tmp_path, monkeypatch):
    rows = dataset.load(TEMPLATE)
    code = tmp_path / "features.py"
    code.write_text("a", encoding="utf-8")
    monkeypatch.setattr(evaluate, "MODEL_INPUT_CODE", [code])
    before = evaluate.model_key(rows)
    code.write_text("b", encoding="utf-8")
    assert evaluate.model_key(rows) != before


def _write(tmp_path, description, rows=test_set.MIN_ROWS):
    path = tmp_path / "t.csv"
    line = f"card,{description},,ALISVERIS,,B,,10.00,market\n"
    path.write_text(",".join(dataset.REQUIRED) + "\n" + line * rows, encoding="utf-8")
    return path


def test_clean_test_set_passes(tmp_path):
    assert test_set.check(_write(tmp_path, "MARKET 4521 KADIKOY 14.12.2026")) == []


@pytest.mark.parametrize("text", [
    "EFT TR12 0006 2000 1234 0006 2987 65", "KART 5400 **** **** 1234", "KART 5400123412341234",
    "ad@ornek.com", "TEL 0532 123 45 67", "TCKN 12345678901", "HESAP 123456789"])
def test_identifiers_are_reported(tmp_path, text):
    assert test_set.check(_write(tmp_path, text))


def test_small_or_mislabelled_test_set_is_rejected(tmp_path):
    assert "en az 100" in test_set.check(_write(tmp_path, "MARKET", rows=5))[-1]
    path = _write(tmp_path, "MARKET")
    path.write_text(path.read_text(encoding="utf-8").replace(",market\n", ",uydurma\n"), encoding="utf-8")
    assert "uydurma" in test_set.check(path)[0]


def test_template_is_valid():
    assert all("en az" in p for p in test_set.check(TEMPLATE))
