"""Ortam değişkenlerinden ayarlar.

| Değişken | Varsayılan | Açıklama |
|---|---|---|
| AI_SERVICE_KEY | (zorunlu) | `X-Service-Key` başlığında beklenen anahtar (.NET: `AiService:Key`) |
| MODEL_KIND | berturk | `berturk` (yerel geliştirme, değerlendirme) ya da `tfidf` (CI ve E2E: imaj kurulurken işlemcide eğitilir) |
| AI_MODEL_PATH | türe göre | Boşsa `berturk` → models/berturk (klasör), `tfidf` → models/categorizer.joblib. Verilirse türle uyumlu olmalı |
| AI_LOW_CONFIDENCE | 0.60 | Güveni bunun altındaki tahminler `lowConfidence` işaretlenir |
"""
from __future__ import annotations

import os
from dataclasses import dataclass
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
MAX_ITEMS = 500


MODEL_KINDS = {"berturk": ROOT / "models" / "berturk", "tfidf": ROOT / "models" / "categorizer.joblib"}


@dataclass(frozen=True)
class Settings:
    service_key: str
    model_path: Path
    low_confidence: float
    model_kind: str = "berturk"

    @staticmethod
    def from_env(env: dict[str, str] | None = None) -> "Settings":
        env = os.environ if env is None else env
        key = (env.get("AI_SERVICE_KEY") or "").strip()
        if not key:
            raise RuntimeError("AI_SERVICE_KEY tanımlı değil (Api'deki AiService:Key ile aynı olmalı).")
        threshold = float(env.get("AI_LOW_CONFIDENCE", "0.60"))
        if not 0 <= threshold <= 1:
            raise RuntimeError(f"AI_LOW_CONFIDENCE 0 ile 1 arasında olmalı: {threshold}")
        kind = (env.get("MODEL_KIND") or "berturk").strip().lower()
        if kind not in MODEL_KINDS:
            raise RuntimeError(f"MODEL_KIND {', '.join(MODEL_KINDS)} olmalı: {kind}")
        path = Path(env.get("AI_MODEL_PATH") or MODEL_KINDS[kind])
        if (path.suffix == ".joblib") != (kind == "tfidf"):
            raise RuntimeError(f"AI_MODEL_PATH ({path}) MODEL_KIND={kind} ile uyumlu değil "
                               "(tfidf → .joblib dosyası, berturk → klasör).")
        return Settings(service_key=key, model_path=path, low_confidence=threshold, model_kind=kind)
