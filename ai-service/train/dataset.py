"""Etiketli veri setlerinin okunması ve doğrulanması.

- data/labels_synthetic.csv: Mock HHS üreteci (`mock-hhs/scripts/export_labels.py`), sütun `group` = şablon.
- Çoğaltma (train/augment.py): sektör sözlüğü, data/augment_names.csv (Gemini, bir kerelik), kişi transferleri.
- data/holdout_manual.csv: şablonlarda olmayan elle yazılmış açıklamalar (K7); sadece değerlendirmede kullanılır,
  eğitime hiç girmez. `checked` = evet olan satırların etiketi Mehmet tarafından kontrol edilmiştir.
"""
from __future__ import annotations

import csv
import hashlib
import json
from pathlib import Path

from app.categories import SLUGS

ROOT = Path(__file__).resolve().parents[1]
SYNTHETIC = ROOT / "data" / "labels_synthetic.csv"
HOLDOUT = ROOT / "data" / "holdout_manual.csv"

REQUIRED = ["kind", "description", "counterparty", "islTur", "islAmc", "direction", "kanal", "amount", "label"]


def load(path: Path) -> list[dict]:
    with path.open(encoding="utf-8", newline="") as f:
        rows = list(csv.DictReader(f))
    if not rows:
        raise ValueError(f"{path} boş")
    missing = [c for c in REQUIRED if c not in rows[0]]
    if missing:
        raise ValueError(f"{path}: eksik sütun {missing}")
    validate(rows, str(path))
    for r in rows:
        if r["kind"] not in ("account", "card") or r["direction"] not in ("A", "B", "N"):
            raise ValueError(f"{path}: geçersiz kind/direction: {r}")
    return rows


def sha256(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def validate(rows: list[dict], source: str) -> list[dict]:
    bad = sorted({r["label"] for r in rows} - SLUGS)
    if bad:
        raise ValueError(f"{source}: K1 listesinde olmayan etiket {bad}")
    return rows


def training_rows(synthetic: Path = SYNTHETIC) -> list[dict]:
    """Eğitim verisi: Mock üreteci + çoğaltma (sözlük, LLM adları, transferler). Elle set girmez."""
    from train import augment
    return load(synthetic) + validate(augment.build(), "augment")


def rows_sha256(rows: list[dict]) -> str:
    """Eğitim satırlarının karması (model sürüm etiketi): veri, sözlük ya da ad listesi değişince değişir."""
    h = hashlib.sha256()
    for r in rows:
        h.update(json.dumps([r.get(c) or "" for c in REQUIRED], ensure_ascii=False).encode("utf-8"))
    return h.hexdigest()


def items(rows: list[dict]) -> list[dict]:
    """CSV satırı → modelin gördüğü kalem (API isteğiyle aynı alanlar)."""
    return [{k: (r.get(k) or None) for k in REQUIRED if k != "label"} for r in rows]


def labels(rows: list[dict]) -> list[str]:
    return [r["label"] for r in rows]
