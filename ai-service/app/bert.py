"""Varsayılan kategorizasyon modeli: kendi verimizle eğitilmiş BERTurk (dbmdz/bert-base-turkish-uncased, MIT).

Model klasörü (`python -m train.train_bert` üretir): ağırlıklar (safetensors), tokenizer ve `fincopilot.json`
(sürüm, etiketler, temel model, veri karması). Yükleme tamamen yereldir: servis hiçbir zaman internete çıkmaz.
"""
from __future__ import annotations

import json
import os
from pathlib import Path

# Transformers, bazı katmanlar için Hugging Face'ten ek "kernel" kodu indirip çalıştırabiliyor; kapalı.
os.environ["USE_HUB_KERNELS"] = "NO"

import torch  # noqa: E402
from transformers import AutoModelForSequenceClassification, AutoTokenizer  # noqa: E402

from .features import to_record  # noqa: E402

MANIFEST = "fincopilot.json"
MAX_LENGTH = 96
BATCH = 64


def encode(tokenizer, records: list[dict]):
    """Metin ve yapısal alanlar iki ayrı bölüm olarak verilir. Eğitim ve tahmin aynı fonksiyonu kullanır."""
    return tokenizer([r["text"].lower() for r in records], [r["meta"] for r in records], truncation=True,
                     max_length=MAX_LENGTH, padding=True, return_tensors="pt")


@torch.inference_mode()
def probabilities(model, tokenizer, records: list[dict]) -> torch.Tensor:
    """Her kayıt için sınıf olasılıkları (girdi sırasıyla). Benzer uzunluklar birlikte işlenir: daha az dolgu."""
    device = next(model.parameters()).device
    order = sorted(range(len(records)), key=lambda i: len(records[i]["text"]))
    out = torch.empty(len(records), model.config.num_labels)
    for start in range(0, len(order), BATCH):
        idx = order[start:start + BATCH]
        batch = {k: v.to(device) for k, v in encode(tokenizer, [records[i] for i in idx]).items()}
        out[idx] = model(**batch).logits.float().softmax(-1).cpu()
    return out


class BertCategoryModel:
    def __init__(self, model, tokenizer, manifest: dict):
        self._model, self._tokenizer = model.eval(), tokenizer
        self.version: str = manifest["version"]
        self.labels: list[str] = manifest["labels"]
        self.meta = manifest

    @staticmethod
    def load(path: Path) -> "BertCategoryModel":
        manifest = json.loads((path / MANIFEST).read_text(encoding="utf-8"))
        tokenizer = AutoTokenizer.from_pretrained(path, local_files_only=True)
        model = AutoModelForSequenceClassification.from_pretrained(path, local_files_only=True, use_safetensors=True)
        if model.config.num_labels != len(manifest["labels"]):
            raise ValueError(f"{path}: etiket sayısı modelle uyuşmuyor")
        return BertCategoryModel(model.float(), tokenizer, manifest)

    def predict(self, items: list[dict]) -> list[tuple[str, float]]:
        if not items:
            return []
        best = probabilities(self._model, self._tokenizer, [to_record(i) for i in items]).max(dim=1)
        return [(self.labels[j], float(p)) for p, j in zip(best.values, best.indices)]
