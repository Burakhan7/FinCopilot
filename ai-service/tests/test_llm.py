import json

import joblib
import pytest

from app import llm_fallback
from app.config import Settings
from app.llm_fallback import GeminiLlm, NoopLlm, eligible, parse_response, to_prompt_item
from app.model import CategoryModel, ModelNotLoaded
from app.pii import PERSON, is_organization, mask


# ---------------------------------------------------------------- PII
def test_person_counterparty_is_masked_and_not_sent():
    text, cp = mask("FAST GIDEN - SELIN AKSOY - kira", "Selin Aksoy")
    assert text == f"FAST GIDEN {PERSON} KIRA" and cp is None


def test_person_name_parts_are_masked():
    text, _ = mask("EFT AKSOY SELIN aidat", "SELIN AKSOY")
    assert "SELIN" not in text and "AKSOY" not in text


def test_organization_counterparty_is_kept():
    text, cp = mask("EFT - PERA YAYINCILIK AS - fatura", "PERA YAYINCILIK AS")
    assert cp == "PERA YAYINCILIK AS" and "PERA" in text


@pytest.mark.parametrize("raw", ["12345678901 ODEME", "TR330006100519786457841326 EFT", "ODEME 5321234567 ABC",
                                 "ali@ornek.com ODEME"])
def test_identifiers_are_dropped(raw):
    text, _ = mask(raw, None)
    assert not any(ch.isdigit() for ch in text.replace("ODEME", "")) and "@" not in text


def test_org_detection():
    assert is_organization("DORUK YAZILIM TEKNOLOJI AS") and is_organization("IGDAS")
    assert not is_organization("AHMET YILMAZ") and not is_organization(None)


def test_person_transfers_are_not_eligible():
    assert not eligible({"islTur": "FAST", "description": "FAST GIDEN - ALI VELI - borc", "counterparty": "ALI VELI"})
    assert not eligible({"islTur": "EFT", "description": "EFT - X", "counterparty": None})
    assert eligible({"islTur": "EFT", "description": "EFT - ACME LTD STI", "counterparty": "ACME LTD STI"})
    assert eligible({"islTur": "ALISVERIS", "description": "KITAPYURDU.COM", "counterparty": None})


def test_prompt_item_has_no_id_or_exact_amount():
    p = to_prompt_item(3, {"id": "gizli-guid", "kind": "card", "description": "KITAPYURDU.COM", "islTur": "ALISVERIS",
                           "direction": "B", "amount": "387.50", "counterparty": None})
    assert p["i"] == 3 and "gizli-guid" not in json.dumps(p) and "387" not in json.dumps(p)


# ---------------------------------------------------------------- yanıt doğrulama
def test_parse_response_validates():
    batch = [{"id": "a"}, {"id": "b"}, {"id": "c"}]
    raw = json.dumps([
        {"i": 0, "category": "market", "confidence": 0.9, "merchantName": "MIGROS"},
        {"i": 1, "category": "uydurma", "confidence": 0.9, "merchantName": ""},
        {"i": 7, "category": "market", "confidence": 0.9, "merchantName": ""},
        {"i": 2, "category": "egitim", "confidence": 3, "merchantName": ""},
    ])
    out = parse_response(raw, batch)
    assert set(out) == {"a", "c"}
    assert out["a"].merchant_name == "MIGROS" and out["c"].confidence == 1.0 and out["c"].merchant_name is None
    assert parse_response("bozuk", batch) == {} and parse_response('{"i": 0}', batch) == {}


# ---------------------------------------------------------------- Gemini istemcisi (ağ yok)
class FakeModels:
    def __init__(self, behaviour):
        self.behaviour, self.calls = behaviour, []

    def generate_content(self, *, model, contents, config):
        self.calls.append(json.loads(contents))
        return self.behaviour(json.loads(contents))


class FakeResponse:
    def __init__(self, text):
        self.text = text


def gemini_with(behaviour) -> tuple[GeminiLlm, FakeModels]:
    llm = GeminiLlm("anahtar", "gemini-test", 1000)
    fake = FakeModels(behaviour)
    llm._client = type("C", (), {"models": fake})()
    return llm, fake


def test_gemini_batches_and_maps_ids():
    items = [{"id": f"t{i}", "kind": "card", "description": f"ISYERI{chr(65 + i % 26)} ODEME", "islTur": "ALISVERIS",
              "direction": "B", "amount": "10", "counterparty": None} for i in range(60)]
    llm, fake = gemini_with(lambda batch: FakeResponse(json.dumps(
        [{"i": b["i"], "category": "diger", "confidence": 0.5, "merchantName": ""} for b in batch])))
    out = llm.classify(items)
    assert [len(c) for c in fake.calls] == [50, 10]
    assert set(out) == {f"t{i}" for i in range(60)}


def test_gemini_error_degrades_to_empty():
    def boom(_):
        raise TimeoutError("ağ")
    llm, _ = gemini_with(boom)
    assert llm.classify([{"id": "a", "kind": "card", "description": "KITAPYURDU", "islTur": "ALISVERIS",
                          "direction": "B", "amount": "1", "counterparty": None}]) == {}


def test_build_without_key_is_noop():
    s = Settings.from_env({"AI_SERVICE_KEY": "k", "AI_LLM_ENABLED": "true"})
    assert isinstance(llm_fallback.build(s), NoopLlm)
    assert isinstance(llm_fallback.build(Settings.from_env({"AI_SERVICE_KEY": "k"})), NoopLlm)
    assert isinstance(llm_fallback.build(Settings.from_env(
        {"AI_SERVICE_KEY": "k", "AI_LLM_ENABLED": "true", "GEMINI_API_KEY": "x"})), GeminiLlm)


# ---------------------------------------------------------------- model dosyası
def test_model_from_other_sklearn_version_is_rejected(tmp_path):
    path = tmp_path / "m.joblib"
    joblib.dump({"pipeline": None, "version": "v", "sklearn": "0.0.1"}, path)
    with pytest.raises(ModelNotLoaded, match="yeniden eğitin"):
        CategoryModel.load(path)


def test_settings_validation():
    with pytest.raises(RuntimeError):
        Settings.from_env({"AI_SERVICE_KEY": "k", "AI_ML_THRESHOLD": "1.5"})
    s = Settings.from_env({"AI_SERVICE_KEY": "k"})
    assert s.ml_threshold == 0.6 and not s.llm_enabled and s.model_path.name == "categorizer.joblib"


# ---------------------------------------------------------------- geçici hatalarda tekrar deneme
def _server_error(code):
    from google.genai import errors
    body = {"error": {"code": code, "message": "yogun", "status": "X"}}
    return errors.ServerError(code, body) if code >= 500 else errors.ClientError(code, body)


ITEM = {"id": "a", "kind": "card", "description": "KITAPYURDU", "islTur": "ALISVERIS", "direction": "B",
        "amount": "1", "counterparty": None}
OK = json.dumps([{"i": 0, "category": "egitim", "confidence": 0.9, "merchantName": "KITAPYURDU"}])


def scripted(steps):
    steps = list(steps)

    def behaviour(_):
        step = steps.pop(0)
        if isinstance(step, int):
            raise _server_error(step)
        return FakeResponse(step)
    return behaviour


def test_gemini_retries_transient_errors():
    llm, fake = gemini_with(scripted([503, 429, OK]))
    waits = []
    llm.sleep = waits.append
    assert llm.classify([ITEM])["a"].category == "egitim"
    assert waits == [1.0, 3.0] and len(fake.calls) == 3
    assert llm.last_stats == {"sent": 1, "answered": 1, "failed": 0, "ineligible": 0}


def test_gemini_gives_up_after_retries_and_reports_failure():
    llm, fake = gemini_with(scripted([503, 503, 503]))
    llm.sleep = lambda s: None
    assert llm.classify([ITEM]) == {}
    assert len(fake.calls) == 3 and llm.last_stats["failed"] == 1


def test_gemini_does_not_retry_client_errors():
    llm, fake = gemini_with(scripted([400]))
    llm.sleep = lambda s: (_ for _ in ()).throw(AssertionError("beklememeli"))
    assert llm.classify([ITEM]) == {} and len(fake.calls) == 1


def test_ineligible_items_are_counted_not_sent():
    llm, fake = gemini_with(scripted([OK]))
    person = {"id": "p", "kind": "account", "description": "FAST GIDEN - ALI VELI", "islTur": "FAST",
              "direction": "B", "amount": "1", "counterparty": "ALI VELI"}
    llm.classify([ITEM, person])
    assert llm.last_stats == {"sent": 1, "answered": 1, "failed": 0, "ineligible": 1}
    assert len(fake.calls[0]) == 1
