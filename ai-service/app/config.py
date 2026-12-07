"""Ortam değişkenlerinden ayarlar.

| Değişken | Varsayılan | Açıklama |
|---|---|---|
| AI_SERVICE_KEY | (zorunlu) | `X-Service-Key` başlığında beklenen anahtar (.NET: `AiService:Key`) |
| AI_MODEL_PATH | models/categorizer.joblib | `python -m train.train` çıktısı |
| AI_ML_THRESHOLD | 0.60 | ML güveni bunun altındaysa LLM'e (açıksa) gider, yoksa `none` |
| AI_LLM_ENABLED | false | K4: Gemini yedeği |
| GEMINI_API_KEY | (boş) | LLM açık ama anahtar yoksa yedek kapalı çalışır (uyarı loglanır) |
| AI_LLM_MODEL | gemini-3.5-flash-lite | Gemini model adı |
| AI_LLM_TIMEOUT_MS | 20000 | Tek LLM çağrısının zaman aşımı |
"""
from __future__ import annotations

import os
from dataclasses import dataclass
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
MAX_ITEMS = 500


def _bool(value: str | None) -> bool:
    return (value or "").strip().lower() in {"1", "true", "yes", "on"}


@dataclass(frozen=True)
class Settings:
    service_key: str
    model_path: Path
    ml_threshold: float
    llm_enabled: bool
    gemini_api_key: str | None
    llm_model: str
    llm_timeout_ms: int

    @staticmethod
    def from_env(env: dict[str, str] | None = None) -> "Settings":
        env = os.environ if env is None else env
        key = (env.get("AI_SERVICE_KEY") or "").strip()
        if not key:
            raise RuntimeError("AI_SERVICE_KEY tanımlı değil (Api'deki AiService:Key ile aynı olmalı).")
        threshold = float(env.get("AI_ML_THRESHOLD", "0.60"))
        if not 0 <= threshold <= 1:
            raise RuntimeError(f"AI_ML_THRESHOLD 0 ile 1 arasında olmalı: {threshold}")
        model_path = Path(env.get("AI_MODEL_PATH") or ROOT / "models" / "categorizer.joblib")
        return Settings(
            service_key=key,
            model_path=model_path,
            ml_threshold=threshold,
            llm_enabled=_bool(env.get("AI_LLM_ENABLED")),
            gemini_api_key=(env.get("GEMINI_API_KEY") or "").strip() or None,
            llm_model=env.get("AI_LLM_MODEL") or "gemini-3.5-flash-lite",
            llm_timeout_ms=int(env.get("AI_LLM_TIMEOUT_MS", "20000")),
        )
