"""Ortam değişkenlerinden ayarlar.

| Değişken | Varsayılan | Açıklama |
|---|---|---|
| AI_SERVICE_KEY | (zorunlu) | `X-Service-Key` başlığında beklenen anahtar (.NET: `AiService:Key`) |
| AI_MODEL_PATH | models/berturk | Klasör: BERTurk (`train.train_bert`) · `.joblib` dosyası: TF-IDF (`train.train`) |
| AI_LOW_CONFIDENCE | 0.60 | Güveni bunun altındaki tahminler `lowConfidence` işaretlenir |
"""
from __future__ import annotations

import os
from dataclasses import dataclass
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
MAX_ITEMS = 500


@dataclass(frozen=True)
class Settings:
    service_key: str
    model_path: Path
    low_confidence: float

    @staticmethod
    def from_env(env: dict[str, str] | None = None) -> "Settings":
        env = os.environ if env is None else env
        key = (env.get("AI_SERVICE_KEY") or "").strip()
        if not key:
            raise RuntimeError("AI_SERVICE_KEY tanımlı değil (Api'deki AiService:Key ile aynı olmalı).")
        threshold = float(env.get("AI_LOW_CONFIDENCE", "0.60"))
        if not 0 <= threshold <= 1:
            raise RuntimeError(f"AI_LOW_CONFIDENCE 0 ile 1 arasında olmalı: {threshold}")
        return Settings(
            service_key=key,
            model_path=Path(env.get("AI_MODEL_PATH") or ROOT / "models" / "berturk"),
            low_confidence=threshold,
        )
