"""Karşılaştırma modelini (TF-IDF) bütün eğitim verisiyle (sentetik + çoğaltma, train/augment.py) eğitir ve kaydeder.

    cd ai-service
    python -m train.train                       # → models/categorizer.joblib (MODEL_KIND=tfidf)
    python -m train.train --out x.joblib --c 4

Servisin varsayılan modeli BERTurk'tür: train/train_bert.py. Ölçüm: eval/evaluate.py.
"""
from __future__ import annotations

import argparse
from datetime import datetime, timezone
from pathlib import Path

import joblib
import sklearn

from app.features import to_record
from app.model import build_pipeline
from train import dataset

DEFAULT_OUT = dataset.ROOT / "models" / "categorizer.joblib"


def train(rows: list[dict], c: float):
    pipeline = build_pipeline(c)
    pipeline.fit([to_record(i) for i in dataset.items(rows)], dataset.labels(rows))
    return pipeline


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description="Kategorizasyon modelini eğitir.")
    ap.add_argument("--data", type=Path, default=dataset.SYNTHETIC, help="sentetik CSV (çoğaltma her zaman eklenir)")
    ap.add_argument("--out", type=Path, default=DEFAULT_OUT)
    ap.add_argument("--c", type=float, default=4.0, help="LogisticRegression C (düzenlileştirme tersi)")
    ap.add_argument("--tag", default="", help="sürüm etiketi: tfidf-<tag>-<tarih>-<karma> (ör. Docker'da ci)")
    args = ap.parse_args(argv)

    rows = dataset.training_rows(args.data)
    pipeline = train(rows, args.c)
    now = datetime.now(timezone.utc)
    data_sha = dataset.rows_sha256(rows)
    bundle = {
        "pipeline": pipeline,
        "version": "-".join(p for p in ["tfidf", args.tag, f"{now:%Y-%m-%d}", data_sha[:8]] if p),
        "trained_at": now.isoformat(timespec="seconds"),
        "train_rows": len(rows),
        "data_sha256": data_sha,
        "c": args.c,
        "sklearn": sklearn.__version__,
    }
    args.out.parent.mkdir(parents=True, exist_ok=True)
    joblib.dump(bundle, args.out, compress=3)
    print(f"{bundle['version']}: {len(rows)} satır, {len(pipeline.classes_)} kategori -> {args.out}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
