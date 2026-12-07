"""Gemini ad üretimi betiği (ağ yok: sahte istemci, bekleme yok)."""
import csv
import json

import pytest
from google.genai import errors

from train import generate_names
from train.generate_names import TARGETS

CATEGORIES = list(TARGETS)


def api_error(code):
    return errors.ClientError(code, {"error": {"code": code, "message": f"hata {code}", "status": "X"}}) \
        if code < 500 else errors.ServerError(code, {"error": {"code": code, "message": f"hata {code}", "status": "X"}})


class FakeResponse:
    def __init__(self, text):
        self.text = text


class FakeModels:
    """`script`: her çağrıda sıradaki davranış (hata kodu ya da ad listesi); bitince hep ad listesi döner."""

    def __init__(self, script=()):
        self.script = list(script)
        self.prompts = []

    def generate_content(self, *, model, contents, config):
        self.prompts.append(contents)
        step = self.script.pop(0) if self.script else None
        if isinstance(step, int):
            raise api_error(step)
        category = next(c for c in CATEGORIES if f"({TARGETS[c]})" in contents)
        names = step if step is not None else [f"{category.upper()} ISLETME A", f"{category.upper()} ISLETME B"]
        return FakeResponse(json.dumps(names))


@pytest.fixture()
def run(tmp_path, monkeypatch):
    monkeypatch.setenv("GEMINI_API_KEY", "x")
    waits = []
    monkeypatch.setattr(generate_names, "sleep", waits.append)
    out = tmp_path / "names.csv"

    def go(script=(), extra=()):
        models = FakeModels(script)
        monkeypatch.setattr("google.genai.Client", lambda api_key: type("C", (), {"models": models})())
        code = generate_names.main(["--out", str(out), *extra])
        rows = list(csv.DictReader(out.open(encoding="utf-8"))) if out.exists() else []
        return code, rows, models, waits

    return go


def test_writes_deduplicated_names_and_drops_holdout_matches(run, capsys):
    code, rows, _, _ = run(script=[["YILDIZ PASTANESI 0412", "yildiz pastanesi", "SHELL PETROL A.S.", ""]])
    assert code == 0
    market = [r["name"] for r in rows if r["category"] == "market"]
    assert market == ["YILDIZ PASTANESI 0412"]  # tekrar ve boş atılır; SHELL PETROL A.S. elle sette birebir var
    assert {r["category"] for r in rows} == set(CATEGORIES)
    assert "atılan: 1" in capsys.readouterr().out


def test_transient_errors_are_retried(run):
    code, rows, models, waits = run(script=[503, 429, None])
    assert code == 0 and waits == generate_names.WAITS[:2]
    assert len(models.prompts) == len(CATEGORIES) + 2 and {r["category"] for r in rows} == set(CATEGORIES)


def test_persistent_error_keeps_finished_categories_and_resumes(run, capsys):
    # market biter, yeme-icme hep 503: dosyada market kalır.
    code, rows, _, waits = run(script=[None] + [503] * (len(generate_names.WAITS) + 1))
    assert code == 1 and len(waits) == len(generate_names.WAITS)
    assert {r["category"] for r in rows} == {"market"}
    assert "kaldığı yerden devam" in capsys.readouterr().err

    # Aynı komut: market tekrar istenmez.
    code, rows, models, _ = run()
    assert code == 0 and {r["category"] for r in rows} == set(CATEGORIES)
    assert len(models.prompts) == len(CATEGORIES) - 1
    assert not any(f"({TARGETS['market']})" in p for p in models.prompts)


def test_fresh_starts_over(run):
    run()
    _, rows, models, _ = run(extra=["--fresh"])
    assert len(models.prompts) == len(CATEGORIES) and {r["category"] for r in rows} == set(CATEGORIES)


def test_not_found_is_not_retried_and_hints_model(run, capsys):
    code, rows, _, waits = run(script=[404])
    assert code == 1 and waits == [] and rows == []
    assert "--model" in capsys.readouterr().err


def test_missing_key(monkeypatch):
    monkeypatch.delenv("GEMINI_API_KEY", raising=False)
    assert generate_names.main([]) == 2
