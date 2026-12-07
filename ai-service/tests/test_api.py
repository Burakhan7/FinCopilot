import pytest
from fastapi.testclient import TestClient

from app.llm_fallback import LlmResult
from app.main import app

from .conftest import KEY

H = {"X-Service-Key": KEY}


def item(i="1", **kw):
    base = {"id": i, "kind": "card", "description": "MIGROS 4521 KADIKOY TR", "counterparty": None,
            "islTur": "ALISVERIS", "islAmc": None, "direction": "B", "kanal": None, "amount": "520.00"}
    return {**base, **kw}


@pytest.fixture()
def client(model_path, monkeypatch):
    monkeypatch.setenv("AI_MODEL_PATH", str(model_path))
    monkeypatch.setenv("AI_ML_THRESHOLD", "0.60")
    monkeypatch.delenv("AI_LLM_ENABLED", raising=False)
    with TestClient(app) as c:
        yield c


def test_health(client):
    body = client.get("/health").json()
    assert body == {"status": "ok", "modelVersion": "cat-test", "modelError": None, "llmEnabled": False,
                    "mlThreshold": 0.6}


def test_contract(client):
    r = client.post("/categorize", headers=H, json={"items": [item("a"), item("b", description="SHELL 4412 KADIKOY")]})
    assert r.status_code == 200
    body = r.json()
    assert body["modelVersion"] == "cat-test"
    assert [x["id"] for x in body["items"]] == ["a", "b"]
    first = body["items"][0]
    assert set(first) == {"id", "category", "confidence", "stage", "merchantName", "mlCategory", "mlConfidence"}
    assert first["stage"] == "ml" and first["category"] == "market" and first["confidence"] >= 0.6
    assert body["items"][1]["mlCategory"] == "akaryakit"


def test_empty_list(client):
    r = client.post("/categorize", headers=H, json={"items": []})
    assert r.status_code == 200 and r.json() == {"modelVersion": "cat-test", "items": []}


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


def test_below_threshold_without_llm_is_none_with_direction_fallback(model_path, monkeypatch):
    monkeypatch.setenv("AI_MODEL_PATH", str(model_path))
    monkeypatch.setenv("AI_ML_THRESHOLD", "1.0")
    with TestClient(app) as c:
        items = c.post("/categorize", headers=H, json={"items": [
            item("b"), item("a", kind="account", direction="A", islTur="EFT", description="EFT - X - Y")]}).json()["items"]
    assert [(x["stage"], x["category"], x["confidence"]) for x in items] == [
        ("none", "diger", 0.0), ("none", "diger-gelir", 0.0)]
    assert items[0]["mlCategory"] == "market" and 0 < items[0]["mlConfidence"] < 1


class FakeLlm:
    enabled = True

    def __init__(self, results):
        self.results, self.calls = results, []

    def classify(self, items):
        self.calls.append([i["id"] for i in items])
        return self.results


def test_llm_used_only_below_threshold(model_path, monkeypatch):
    monkeypatch.setenv("AI_MODEL_PATH", str(model_path))
    monkeypatch.setenv("AI_ML_THRESHOLD", "0.60")
    with TestClient(app) as c:
        fake = FakeLlm({"x": LlmResult("egitim", 0.85, "KITAPYURDU")})
        c.app.state.llm = fake
        items = c.post("/categorize", headers=H, json={"items": [
            item("m"), item("x", description="ZQXW KLMN PRST"), item("y", description="ZQXW KLMN VBNM")]}).json()["items"]
    by_id = {x["id"]: x for x in items}
    assert by_id["m"]["stage"] == "ml"
    assert fake.calls == [["x", "y"]]  # yalnız eşik altı, tek çağrı
    assert (by_id["x"]["stage"], by_id["x"]["category"], by_id["x"]["confidence"], by_id["x"]["merchantName"]) == (
        "llm", "egitim", 0.85, "KITAPYURDU")
    assert by_id["y"]["stage"] == "none"  # LLM yanıt vermedi


def test_missing_model_is_503_and_health_degraded(tmp_path, monkeypatch):
    monkeypatch.setenv("AI_MODEL_PATH", str(tmp_path / "yok.joblib"))
    with TestClient(app) as c:
        health = c.get("/health").json()
        r = c.post("/categorize", headers=H, json={"items": [item()]})
    assert health["status"] == "degraded" and "python -m train.train" in health["modelError"]
    assert r.status_code == 503 and r.json()["error"] == "model_not_loaded"


def test_missing_service_key_fails_startup(monkeypatch):
    monkeypatch.setenv("AI_SERVICE_KEY", " ")
    with pytest.raises(RuntimeError, match="AI_SERVICE_KEY"):
        with TestClient(app):
            pass
