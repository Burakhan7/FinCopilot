"""Etiketli veri setlerinin okunması ve doğrulanması.

- data/labels_synthetic.csv: Mock HHS üreteci (`mock-hhs/scripts/export_labels.py`), sütun `group` = şablon.
- Çoğaltma (train/augment.py): sektör sözlüğü, data/augment_names.csv (bir kerelik), kişi ve kurum transferleri.
- data/dev_manual.csv: geliştirme seti; elle yazılmış 279 açıklama. Eğitime girmez ama hataları incelendi, kurallar
  ona bakılarak iyileştirildi: skoru bağımsız kanıt değildir.
- data/test_real.csv: bağımsız test seti; gerçek ekstrelerden, anonim (eval/test_set.py). Git'e girmez.
"""
from __future__ import annotations

import csv
import hashlib
import json
from pathlib import Path

from app.categories import SLUGS

ROOT = Path(__file__).resolve().parents[1]
SYNTHETIC = ROOT / "data" / "labels_synthetic.csv"
DEV = ROOT / "data" / "dev_manual.csv"
TEST = ROOT / "data" / "test_real.csv"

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
    """Eğitim verisi: Mock üreteci + çoğaltma (sözlük, adlar, transferler). Geliştirme ve test seti girmez."""
    from train import augment
    return load(synthetic) + validate(augment.build(), "augment")


def rows_sha256(rows: list[dict]) -> str:
    """Eğitim satırlarının karması (model sürüm etiketi): veri, sözlük ya da ad listesi değişince değişir."""
    h = hashlib.sha256()
    for r in rows:
        h.update(json.dumps([r.get(c) or "" for c in REQUIRED], ensure_ascii=False).encode("utf-8"))
    return h.hexdigest()


# Eğitim CSV'sinde kart satırının taksit sayısı yok; Mock'un iç türü (`islTur` sütunu, ÖHVPS'te yok) taksitliyi gösterir.
_INSTALLMENT_KIND = "TAKSITLI_ALISVERIS"


def items(rows: list[dict]) -> list[dict]:
    """CSV satırı → modelin gördüğü kalem (API isteğiyle aynı alanlar). Kartta `installmentCount` CSV'deki iç türden
    türetilir (taksitliyse 2: yalnız > 1 olması kullanılır); kart `islTur`'u modele girmez (features.meta_of)."""
    out = []
    for r in rows:
        item = {k: (r.get(k) or None) for k in REQUIRED if k != "label"}
        if item["kind"] == "card":
            item["installmentCount"] = 2 if r.get("islTur") == _INSTALLMENT_KIND else None
        out.append(item)
    return out


def labels(rows: list[dict]) -> list[str]:
    return [r["label"] for r in rows]
