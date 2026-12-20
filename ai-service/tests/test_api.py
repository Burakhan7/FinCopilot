import pytest
from fastapi.testclient import TestClient

from app.config import Settings
from app.main import app

from .conftest import KEY

H = {"X-Service-Key": KEY}


def item(i="1", **kw):
    base = {"id": i, "kind": "card", "description": "MIGROS 4521 KADIKOY TR", "counterparty": None,
            "islTur": "ALISVERIS", "islAmc": None, "direction": "B", "kanal": None, "amount": "520.00"}
    return {**base, **kw}


@pytest.fixture()
def client(model_path, monkeypatch):
    monkeypatch.setenv("MODEL_KIND", "tfidf")
    monkeypatch.setenv("AI_MODEL_PATH", str(model_path))
    monkeypatch.setenv("AI_LOW_CONFIDENCE", "0.60")
    with TestClient(app) as c:
        yield c


def test_health(client):
    body = client.get("/health").json()
    assert body == {"status": "ok", "modelVersion": "tfidf-test", "modelError": None, "lowConfidence": 0.6}


def test_contract(client):
    r = client.post("/categorize", headers=H, json={"items": [item("a"), item("b", description="SHELL 4412 KADIKOY")]})
    assert r.status_code == 200
    body = r.json()
    assert body["modelVersion"] == "tfidf-test"
    assert [x["id"] for x in body["items"]] == ["a", "b"]
    first = body["items"][0]
    assert set(first) == {"id", "category", "confidence", "lowConfidence"}
    assert first["category"] == "market" and first["confidence"] >= 0.6 and not first["lowConfidence"]
    assert body["items"][1]["category"] == "akaryakit"


def test_empty_list(client):
    r = client.post("/categorize", headers=H, json={"items": []})
    assert r.status_code == 200 and r.json() == {"modelVersion": "tfidf-test", "items": []}


def test_more_than_500_items_is_422(client):
    r = client.post("/categorize", headers=H, json={"items": [item(str(i)) for i in range(501)]})
    assert r.status_code == 422
    ok = client.post("/categorize", headers=H, json={"items": [item(str(i)) for i in range(500)]})
    assert ok.status_code == 200 and len(ok.json()["items"]) == 500


@pytest.mark.parametrize("headers", [{}, {"X-Service-Key": "yanlis"}, {"X-Service-Key": ""}])
def test_missing_or_wrong_key_is_401(client, headers):
    r = client.post("/categorize", headers=headers, json={"items": [item()]})
    assert r.status_code == 401 and r.json()["error"] == "invalid_service_key"


def test_key_checked_before_body(client):
    r = client.post("/categorize", json={"items": "bozuk"})
    assert r.status_code == 401


def test_invalid_item_is_422(client):
    r = client.post("/categorize", headers=H, json={"items": [item(direction="X")]})
    assert r.status_code == 422


def test_deterministic(client):
    payload = {"items": [item(str(i), description=d) for i, d in
                         enumerate(["GETIR YEMEK*4411", "KAHVE DUNYASI BORNOVA", "ZARA KONAK AVM", "BILINMEZ ISYERI"])]}
    first = client.post("/categorize", headers=H, json=payload).json()
    assert all(client.post("/categorize", headers=H, json=payload).json() == first for _ in range(3))


def test_low_confidence_keeps_the_guess_and_flags_it(model_path, monkeypatch):
    monkeypatch.setenv("MODEL_KIND", "tfidf")
    monkeypatch.setenv("AI_MODEL_PATH", str(model_path))
    monkeypatch.setenv("AI_LOW_CONFIDENCE", "1.0")
    with TestClient(app) as c:
        [x] = c.post("/categorize", headers=H, json={"items": [item()]}).json()["items"]
    assert x["category"] == "market" and 0 < x["confidence"] < 1 and x["lowConfidence"]


def test_missing_model_is_503_and_health_degraded(tmp_path, monkeypatch):
    monkeypatch.setenv("MODEL_KIND", "tfidf")
    monkeypatch.setenv("AI_MODEL_PATH", str(tmp_path / "yok.joblib"))
    with TestClient(app) as c:
        health = c.get("/health").json()
        r = c.post("/categorize", headers=H, json={"items": [item()]})
    assert health["status"] == "degraded" and "python -m train.train" in health["modelError"]
    assert r.status_code == 503 and r.json()["error"] == "model_not_loaded"


def test_default_model_is_berturk():
    assert Settings.from_env({"AI_SERVICE_KEY": "x"}).model_path.name == "berturk"


def test_missing_service_key_fails_startup(monkeypatch):
    monkeypatch.setenv("AI_SERVICE_KEY", " ")
    with pytest.raises(RuntimeError, match="AI_SERVICE_KEY"):
        with TestClient(app):
            pass


def test_mcc_is_optional_and_ignored_by_the_model(client):
    """İP4-3d-7: sözleşmede isteğe bağlı mcc; model şimdilik kullanmaz (aynı girdi, aynı sonuç)."""
    plain = client.post("/categorize", headers=H, json={"items": [item("a")]}).json()["items"][0]
    with_mcc = client.post("/categorize", headers=H, json={"items": [item("a", mcc="5812")]}).json()["items"][0]
    assert plain == with_mcc
    assert client.post("/categorize", headers=H, json={"items": [item("a", mcc=None)]}).status_code == 200
    assert client.post("/categorize", headers=H, json={"items": [item("a", mcc="54A1")]}).status_code == 422
