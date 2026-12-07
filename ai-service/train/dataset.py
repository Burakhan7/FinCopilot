"""Etiketli veri setlerinin okunması ve doğrulanması.

- data/labels_synthetic.csv: Mock HHS üreteci (`mock-hhs/scripts/export_labels.py`), sütun `group` = şablon.
- data/holdout_manual.csv: şablonlarda olmayan elle yazılmış açıklamalar (K7); sadece değerlendirmede kullanılır,
  eğitime hiç girmez. `checked` = evet olan satırların etiketi Mehmet tarafından kontrol edilmiştir.
"""
from __future__ import annotations

import csv
import hashlib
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
    bad = sorted({r["label"] for r in rows} - SLUGS)
    if bad:
        raise ValueError(f"{path}: K1 listesinde olmayan etiket {bad}")
    for r in rows:
        if r["kind"] not in ("account", "card") or r["direction"] not in ("A", "B", "N"):
            raise ValueError(f"{path}: geçersiz kind/direction: {r}")
    return rows


def sha256(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def items(rows: list[dict]) -> list[dict]:
    """CSV satırı → modelin gördüğü kalem (API isteğiyle aynı alanlar)."""
    return [{k: (r.get(k) or None) for k in REQUIRED if k != "label"} for r in rows]


def labels(rows: list[dict]) -> list[str]:
    return [r["label"] for r in rows]
