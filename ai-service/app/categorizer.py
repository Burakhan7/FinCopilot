"""Modelin tahminini yanıta çevirir. Kesin kurallar .NET'te çalışır (K2); buraya yalnızca onların karar veremediği gelir.

Kategori her zaman modelin en olası tahminidir. Güveni eşiğin altındaysa `lowConfidence` işaretlenir: uygulama tahmini
gösterir ama kullanıcıdan onay ister. ("Emin değilsen diğer de" yaklaşımı elle sette daha düşük skor veriyordu.)
"""
from __future__ import annotations

from .schemas import CategorizeItem, CategorizeResult


def categorize(items: list[CategorizeItem], model, threshold: float) -> list[CategorizeResult]:
    predictions = model.predict([i.model_dump() for i in items])
    return [CategorizeResult(id=item.id, category=label, confidence=round(conf, 4), lowConfidence=conf < threshold)
            for item, (label, conf) in zip(items, predictions)]
