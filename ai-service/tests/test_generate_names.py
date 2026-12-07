"""Gemini ad üretimi betiği (ağ yok: sahte istemci)."""
import csv
import json

from google.genai import errors

from train import generate_names


class FakeResponse:
    def __init__(self, text):
        self.text = text


class FakeModels:
    def __init__(self, fail=False):
        self.fail = fail

    def generate_content(self, *, model, contents, config):
        if self.fail:
            raise errors.ClientError(404, {"error": {"code": 404, "message": "model yok", "status": "NOT_FOUND"}})
        return FakeResponse(json.dumps(["YILDIZ PASTANESI 0412", "yildiz pastanesi", "SHELL PETROL A.S.", ""]))


def fake_client(fail=False):
    return lambda api_key: type("C", (), {"models": FakeModels(fail)})()


def test_writes_deduplicated_names_and_drops_holdout_matches(tmp_path, monkeypatch, capsys):
    monkeypatch.setenv("GEMINI_API_KEY", "x")
    monkeypatch.setattr("google.genai.Client", fake_client())
    out = tmp_path / "names.csv"
    assert generate_names.main(["--out", str(out), "--per-category", "4"]) == 0
    rows = list(csv.DictReader(out.open(encoding="utf-8")))
    # Kategoriler arası da tekrar atılır: yalnızca ilk kategoride bir ad kalır.
    assert [(r["category"], r["name"]) for r in rows] == [("market", "YILDIZ PASTANESI 0412")]
    assert "SHELL PETROL A.S." not in {r["name"] for r in rows}  # elle sette birebir var
    assert "atılan: " in capsys.readouterr().out


def test_api_error_is_reported_without_writing(tmp_path, monkeypatch, capsys):
    monkeypatch.setenv("GEMINI_API_KEY", "x")
    monkeypatch.setattr("google.genai.Client", fake_client(fail=True))
    out = tmp_path / "names.csv"
    assert generate_names.main(["--out", str(out)]) == 1
    assert not out.exists()
    assert "404 model yok" in capsys.readouterr().err


def test_missing_key(monkeypatch):
    monkeypatch.delenv("GEMINI_API_KEY", raising=False)
    assert generate_names.main([]) == 2
