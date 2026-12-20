"""Sözleşme iki modelde birebir aynı (İP4-4): TF-IDF (CI/E2E) ve BERTurk (yerel; model klasörü yoksa atlanır)."""
import pytest
from fastapi.testclient import TestClient

from app.config import MODEL_KINDS, Settings
from app.features import meta_of
from app.main import app

H = {"X-Service-Key": "test-key"}
ITEMS = [
    {"id": "a", "kind": "card", "description": "MIGROS 4521 KADIKOY TR", "direction": "B", "amount": "412.30"},
    {"id": "b", "kind": "card", "description": "TEKNOSA KARSIYAKA", "direction": "B", "amount": "2000.00",
     "installmentCount": 6, "mcc": "5732"},
    {"id": "c", "kind": "account", "description": "ZQX KASAP 12", "islTur": "UYE_ISYERI_ISLEMLERI", "islAmc": "99",
     "direction": "B", "kanal": "D", "amount": "95.00"},
]


@pytest.fixture(params=["tfidf", "berturk"])
def client(request, model_path, monkeypatch):
    monkeypatch.setenv("MODEL_KIND", request.param)
    if request.param == "tfidf":
        monkeypatch.setenv("AI_MODEL_PATH", str(model_path))
    else:
        if not (MODEL_KINDS["berturk"] / "fincopilot.json").exists():
            pytest.skip("BERTurk model klasörü yok (python -m train.train_bert)")
        monkeypatch.delenv("AI_MODEL_PATH", raising=False)
    with TestClient(app) as c:
        yield request.param, c


def test_same_contract_for_both_models(client):
    kind, c = client
    r = c.post("/categorize", headers=H, json={"items": ITEMS})
    assert r.status_code == 200
    body = r.json()
    assert set(body) == {"modelVersion", "items"}
    assert body["modelVersion"].startswith(f"{kind}-")
    assert [x["id"] for x in body["items"]] == ["a", "b", "c"]
    for x in body["items"]:
        assert set(x) == {"id", "category", "confidence", "lowConfidence"}
        assert 0 <= x["confidence"] <= 1 and x["lowConfidence"] == (x["confidence"] < 0.6)
    assert c.get("/health").json()["modelVersion"] == body["modelVersion"]


def test_model_kind_and_path_must_agree():
    with pytest.raises(RuntimeError, match="uyumlu değil"):
        Settings.from_env({"AI_SERVICE_KEY": "x", "MODEL_KIND": "tfidf", "AI_MODEL_PATH": "models/berturk"})
    with pytest.raises(RuntimeError, match="MODEL_KIND"):
        Settings.from_env({"AI_SERVICE_KEY": "x", "MODEL_KIND": "gpt"})
    assert Settings.from_env({"AI_SERVICE_KEY": "x", "MODEL_KIND": "tfidf"}).model_path.name == "categorizer.joblib"


def test_card_islTur_is_not_a_feature_but_installments_are():
    base = {"kind": "card", "direction": "B", "amount": "100"}
    assert meta_of({**base, "islTur": "ALISVERIS"}) == meta_of({**base, "islTur": "TAKSITLI_ALISVERIS"}) == meta_of(base)
    assert "tur=- " in meta_of(base) and "taksit=0" in meta_of(base)
    assert "taksit=1" in meta_of({**base, "installmentCount": 3})
    assert "taksit=0" in meta_of({**base, "installmentCount": 1})
    assert "taksit=-" in meta_of({"kind": "account", "islTur": "EFT", "direction": "A"})
    assert "tur=EFT" in meta_of({"kind": "account", "islTur": "EFT", "direction": "A"})


def test_training_items_derive_installments_from_the_mock_kind():
    from train.dataset import items
    rows = [{"kind": "card", "description": "X", "islTur": "TAKSITLI_ALISVERIS", "direction": "B", "label": "elektronik"},
            {"kind": "card", "description": "Y", "islTur": "ALISVERIS", "direction": "B", "label": "market"},
            {"kind": "account", "description": "Z", "islTur": "EFT", "direction": "A", "label": "maas"}]
    got = items(rows)
    assert [i.get("installmentCount") for i in got] == [2, None, None]
