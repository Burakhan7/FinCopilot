"""ML → (LLM) → none kaskadı. Kesin kurallar .NET'te çalışır (K2); buraya yalnızca onların karar veremediği gelir.

- ML güveni ≥ eşik → `ml`.
- Değilse LLM açıksa ve listedeki bir kategoriyi döndürdüyse → `llm`.
- Hiçbiri → `none`, kategori yöne göre `diger` / `diger-gelir`, güven 0.
"""
from __future__ import annotations

from .categories import fallback_for
from .llm_fallback import LlmFallback
from .model import CategoryModel
from .schemas import CategorizeItem, CategorizeResult


def _round(x: float) -> float:
    return round(x, 4)


def categorize(items: list[CategorizeItem], model: CategoryModel, llm: LlmFallback,
               threshold: float) -> list[CategorizeResult]:
    raw = [i.model_dump() for i in items]
    predictions = model.predict(raw)

    low = [r for r, (_, conf) in zip(raw, predictions) if conf < threshold]
    llm_results = llm.classify(low) if low and llm.enabled else {}

    out: list[CategorizeResult] = []
    for item, (label, conf) in zip(raw, predictions):
        common = {"id": item["id"], "mlCategory": label, "mlConfidence": _round(conf)}
        if conf >= threshold:
            out.append(CategorizeResult(category=label, confidence=_round(conf), stage="ml", **common))
        elif (res := llm_results.get(item["id"])) is not None:
            out.append(CategorizeResult(category=res.category, confidence=_round(res.confidence), stage="llm",
                                        merchantName=res.merchant_name, **common))
        else:
            out.append(CategorizeResult(category=fallback_for(item["direction"]), confidence=0.0, stage="none",
                                        **common))
    return out
