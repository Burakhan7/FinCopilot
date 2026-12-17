"""Varsayılan modeli eğitir: BERTurk uncased + bizim eğitim verimiz → models/berturk/.

    cd ai-service
    python -m train.train_bert                  # ekran kartında ~3 dk (2,5 GB VRAM), işlemcide saatler

Temel model ilk çalıştırmada Hugging Face'ten iner (~445 MB, sürümü sabit); sonrası çevrimdışıdır. Ayarlar sabittir ve
geliştirme setine göre seçilmedi. Ekran kartı hesabı bit düzeyinde tekrarlanabilir değildir: aynı tohum çok yakın ama
birebir aynı olmayan ağırlık verir. Bu yüzden eval/evaluate.py üç tohumun ortalamasını ve aralığını raporlar.
"""
from __future__ import annotations

import argparse
import json
from collections import Counter
from datetime import datetime, timezone
from pathlib import Path

from app import bert  # USE_HUB_KERNELS=NO, transformers'tan önce

import torch
from transformers import AutoModelForSequenceClassification, AutoTokenizer, get_linear_schedule_with_warmup

from app.features import to_record
from train import dataset

BASE = "dbmdz/bert-base-turkish-uncased"
REVISION = "6cb8cd880acc6f7d9723161b573fce0dfd23b39b"
EPOCHS, BATCH, LR, WEIGHT_DECAY = 4, 32, 3e-5, 0.01
SEED = 1
DEFAULT_OUT = dataset.ROOT / "models" / "berturk"


def class_weights(labels: list[str], classes: list[str]) -> torch.Tensor:
    """Az örnekli kategoriler ezilmesin (scikit-learn 'balanced' ile aynı)."""
    count = Counter(labels)
    return torch.tensor([len(labels) / (len(classes) * count[c]) for c in classes], dtype=torch.float32)


def fine_tune(model, tokenizer, rows: list[dict], classes: list[str], seed: int, epochs: int = EPOCHS):
    device = next(model.parameters()).device
    cuda = device.type == "cuda"
    enc = bert.encode(tokenizer, [to_record(i) for i in dataset.items(rows)])
    labels = dataset.labels(rows)
    index = {c: i for i, c in enumerate(classes)}
    target = torch.tensor([index[v] for v in labels])
    weight = class_weights(labels, classes).to(device)

    torch.manual_seed(seed)
    optimizer = torch.optim.AdamW(model.parameters(), lr=LR, weight_decay=WEIGHT_DECAY)
    steps = epochs * -(-len(rows) // BATCH)
    schedule = get_linear_schedule_with_warmup(optimizer, steps // 10, steps)
    scaler = torch.amp.GradScaler(device.type, enabled=cuda)
    model.train()
    for _ in range(epochs):
        for idx in torch.randperm(len(rows)).split(BATCH):
            with torch.autocast(device.type, dtype=torch.float16, enabled=cuda):
                logits = model(**{k: v[idx].to(device) for k, v in enc.items()}).logits
            loss = torch.nn.functional.cross_entropy(logits.float(), target[idx].to(device), weight=weight)
            scaler.scale(loss).backward()
            scaler.unscale_(optimizer)
            torch.nn.utils.clip_grad_norm_(model.parameters(), 1.0)
            scale = scaler.get_scale()
            scaler.step(optimizer)
            scaler.update()
            if scaler.get_scale() >= scale:  # taşma nedeniyle adım atlanmadıysa
                schedule.step()
            optimizer.zero_grad()
    return model.eval()


def train(rows: list[dict], seed: int = SEED):
    """(model, tokenizer, kategoriler)"""
    torch.manual_seed(seed)  # sınıflandırma katmanının başlangıç ağırlıkları
    classes = sorted(set(dataset.labels(rows)))
    tokenizer = AutoTokenizer.from_pretrained(BASE, revision=REVISION)
    model = AutoModelForSequenceClassification.from_pretrained(
        BASE, revision=REVISION, num_labels=len(classes), use_safetensors=False).float()
    model.to("cuda" if torch.cuda.is_available() else "cpu")
    return fine_tune(model, tokenizer, rows, classes, seed), tokenizer, classes


def manifest(rows: list[dict], classes: list[str], seed: int) -> dict:
    now, sha = datetime.now(timezone.utc), dataset.rows_sha256(rows)
    return {"version": f"berturk-{now:%Y-%m-%d}-{sha[:8]}", "labels": classes, "base": BASE, "revision": REVISION,
            "seed": seed, "epochs": EPOCHS, "trained_at": now.isoformat(timespec="seconds"),
            "train_rows": len(rows), "data_sha256": sha}


def save(model, tokenizer, meta: dict, out: Path) -> None:
    model.save_pretrained(out)
    tokenizer.save_pretrained(out)
    # En son yazılır: yarım kalmış klasör geçerli model sayılmaz.
    (out / bert.MANIFEST).write_text(json.dumps(meta, ensure_ascii=False, indent=1), encoding="utf-8")


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description="BERTurk kategorizasyon modelini eğitir.")
    ap.add_argument("--out", type=Path, default=DEFAULT_OUT)
    ap.add_argument("--seed", type=int, default=SEED)
    args = ap.parse_args(argv)
    if not torch.cuda.is_available():
        print("Uyarı: CUDA yok, eğitim işlemcide saatler sürebilir (README: ekran kartı kurulumu).")
    rows = dataset.training_rows()
    model, tokenizer, classes = train(rows, args.seed)
    (args.out / bert.MANIFEST).unlink(missing_ok=True)
    meta = manifest(rows, classes, args.seed)
    save(model, tokenizer, meta, args.out)
    print(f"{meta['version']}: {len(rows)} satır, {len(classes)} kategori -> {args.out}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
