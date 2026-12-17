"""Karşılaştırma modeli: TÜBİTAK Bilge-embedding-1B, LoRA ile aynı eğitim verisinde eğitilir. Serviste kullanılmaz.

Gerekenler: `pip install -r requirements-compare.txt`, ~5 GB boş VRAM ve model sayfasındaki lisansın (bilge-community-1.0)
Hugging Face hesabıyla kabulü. Model kendi Python kodunu getirir: kod okundu, incelenen sürüme sabitlendi.
Bilge ile geliştirilmiştir — https://bilge.gov.tr/license
"""
from __future__ import annotations

from app import bert  # noqa: F401  (USE_HUB_KERNELS=NO, transformers'tan önce)

import torch
import torch.nn.functional as F
from transformers import AutoModel, AutoTokenizer, get_linear_schedule_with_warmup

from app.features import to_record
from train import dataset
from train.train_bert import BATCH, EPOCHS, class_weights

BASE = "BILGEM-AI/Bilge-embedding-1B"
REVISION = "fe80faa4a8fbf0844916e9e6933da7984f9ec229"
PROMPT = "Yönerge: Verilen metni sınıflandırın\nSorgu: "  # model kartındaki sınıflandırma yönergesi
MICRO = 16  # 6 GB VRAM: 2×16 biriktirme, etkin parti 32


def _text(row: dict) -> str:
    r = to_record(row)
    return f"{PROMPT}{r['text'].lower()} | {r['meta']}"


def fit_predict(train_rows: list[dict], test_sets: list[list[dict]], seed: int) -> list[list[tuple[str, float]]]:
    from peft import LoraConfig, get_peft_model

    torch.manual_seed(seed)
    classes = sorted(set(dataset.labels(train_rows)))
    tokenizer = AutoTokenizer.from_pretrained(BASE, revision=REVISION, trust_remote_code=True)
    base = AutoModel.from_pretrained(BASE, revision=REVISION, trust_remote_code=True, dtype=torch.bfloat16).cuda()
    model = get_peft_model(base, LoraConfig(r=16, lora_alpha=32, lora_dropout=0.05,
                                            target_modules=["q_proj", "k_proj", "v_proj", "o_proj"]))
    head = torch.nn.Linear(base.config.hidden_size, len(classes)).cuda()
    lora = [p for p in model.parameters() if p.requires_grad]
    for p in lora:
        p.data = p.data.float()

    def logits(texts: list[str]) -> torch.Tensor:
        enc = {k: v.cuda() for k, v in tokenizer(texts, truncation=True, max_length=128, padding=True,
                                                 return_tensors="pt").items()}
        with torch.autocast("cuda", dtype=torch.bfloat16):
            hidden = model(**enc).last_hidden_state.float()
        mask = enc["attention_mask"].unsqueeze(-1).float()
        return head((hidden * mask).sum(1) / mask.sum(1))

    texts = [_text(i) for i in dataset.items(train_rows)]
    labels = dataset.labels(train_rows)
    target = torch.tensor([classes.index(v) for v in labels])
    weight = class_weights(labels, classes).cuda()
    optimizer = torch.optim.AdamW([{"params": lora, "lr": 2e-4}, {"params": head.parameters(), "lr": 1e-3}],
                                  weight_decay=0.01)
    steps = EPOCHS * -(-len(texts) // BATCH)
    schedule = get_linear_schedule_with_warmup(optimizer, steps // 10, steps)
    model.train()
    for _ in range(EPOCHS):
        for idx in torch.randperm(len(texts)).split(BATCH):
            for part in idx.split(MICRO):
                loss = F.cross_entropy(logits([texts[i] for i in part.tolist()]), target[part].cuda(), weight=weight)
                (loss * len(part) / len(idx)).backward()
            torch.nn.utils.clip_grad_norm_([*lora, *head.parameters()], 1.0)
            optimizer.step()
            schedule.step()
            optimizer.zero_grad()
    model.eval()
    out = []
    with torch.inference_mode():
        for rows in test_sets:
            tests = [_text(i) for i in dataset.items(rows)]
            best = torch.cat([logits(tests[i:i + 32]).softmax(-1).cpu() for i in range(0, len(tests), 32)]).max(dim=1)
            out.append([(classes[j], float(p)) for p, j in zip(best.values, best.indices)])
    return out
