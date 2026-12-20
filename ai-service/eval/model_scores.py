"""Bir CSV'ye modelin tahminini ekler: `model_category`, `model_probability` (İP4-3d-9b baraj kalibrasyonu).

Kanıt birleştirmede model = olasılık × 0,8 (D5); RuleEval `--calibrate-threshold` bu iki sütunu varsa kanıta katar.
Girdi banka kartı alışverişi satırlarıdır (`labels_debit_dense.csv`): modele .NET'in göndereceği gibi çıplak işyeri adı
(`plain`, banka metninden ayrıştırılan ad), hesap hareketi, UYE_ISYERI_ISLEMLERI, islAmc 99, B, kanal D verilir.

    cd ai-service
    .venv\\Scripts\\python -m eval.model_scores data/labels_debit_dense.csv eval/cache/debit_dense_scored.csv
"""
from __future__ import annotations

import argparse
import csv
import os
from pathlib import Path

from app.model import load_model


def items_of(rows: list[dict]) -> list[dict]:
    return [{"kind": "account", "description": r["plain"], "counterparty": "", "islTur": "UYE_ISYERI_ISLEMLERI",
             "islAmc": "99", "direction": "B", "kanal": "D", "amount": r["amount"]} for r in rows]


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("input", type=Path)
    ap.add_argument("output", type=Path)
    ap.add_argument("--model", type=Path, default=None, help="varsayılan: AI_MODEL_PATH (models/berturk)")
    args = ap.parse_args(argv)

    root = Path(__file__).resolve().parents[1]
    model = load_model(args.model or Path(os.environ.get("AI_MODEL_PATH") or root / "models" / "berturk"))
    with args.input.open(encoding="utf-8", newline="") as f:
        rows = list(csv.DictReader(f))
    preds = model.predict(items_of(rows))
    args.output.parent.mkdir(parents=True, exist_ok=True)
    with args.output.open("w", encoding="utf-8", newline="") as f:
        w = csv.DictWriter(f, fieldnames=[*rows[0].keys(), "model_category", "model_probability"], lineterminator="\n")
        w.writeheader()
        for r, (category, p) in zip(rows, preds):
            w.writerow({**r, "model_category": category, "model_probability": f"{p:.4f}"})
    print(f"{len(rows)} satır, model {getattr(model, 'version', '?')}: {args.output}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
