"""K4: ML güveni eşiğin altında kalan kalemler için Gemini yedeği.

Kapalıyken (`AI_LLM_ENABLED=false` ya da anahtar yok) `NoopLlm` kullanılır: hiçbir kalem gönderilmez.
Gönderilen: maskelenmiş normalize açıklama (app/pii.py), şirketse karşı taraf, tür/yön/kanal ve tutar kovası.
Gönderilmeyen: işlem kimliği (yerine sıra no), tam tutar, kişi adı, TCKN, IBAN, hesap/kart no.
Havale/EFT/FAST'ta karşı taraf kişi ya da bilinmiyorsa kalem LLM'e hiç gitmez (açıklamada ad olabilir).
"""
from __future__ import annotations

import json
import logging
import time
from dataclasses import dataclass
from typing import Protocol

from .categories import CATEGORIES, SLUGS
from .features import amount_bucket
from .pii import is_organization, mask

log = logging.getLogger("ai-service.llm")

TRANSFER_TYPES = {"HAVALE", "EFT", "FAST"}
BATCH = 50


@dataclass(frozen=True)
class LlmResult:
    category: str
    confidence: float
    merchant_name: str | None


class LlmFallback(Protocol):
    enabled: bool

    def classify(self, items: list[dict]) -> dict[str, LlmResult]: ...


class NoopLlm:
    enabled = False

    def classify(self, items: list[dict]) -> dict[str, LlmResult]:
        return {}


def eligible(item: dict) -> bool:
    if item.get("islTur") in TRANSFER_TYPES and not is_organization(item.get("counterparty")):
        return False
    text, _ = mask(item.get("description"), item.get("counterparty"))
    return bool(text.replace("[KISI]", "").strip())


def to_prompt_item(index: int, item: dict) -> dict:
    text, cp = mask(item.get("description"), item.get("counterparty"))
    out = {"i": index, "aciklama": text, "tur": item.get("kind"), "islemTuru": item.get("islTur"),
           "yon": item.get("direction"), "tutarKovasi": amount_bucket(item.get("amount"))}
    if cp:
        out["karsiTaraf"] = cp
    return out


SYSTEM = (
    "Türkiye'deki banka hesap ve kredi kartı hareketlerini kategorilere ayırıyorsun. Her kalem için listedeki "
    "kategorilerden tam olarak birini seç. yon B: para çıkışı/harcama, A: para girişi/iade. "
    "tutarKovasi=amt=k tutarın yaklaşık 2^k TL olduğunu gösterir. [KISI] gizlenmiş bir kişi adıdır. "
    "confidence 0 ile 1 arasında, emin değilsen düşük ver. merchantName: açıklamadaki işyerinin/markanın "
    "sade adı (ör. MIGROS, SHELL); işyeri yoksa ya da bir kişiyse boş metin. Kişi adı asla yazma.\n"
    "Kategoriler (slug: ad):\n" + "\n".join(f"- {c.slug}: {c.name}" for c in CATEGORIES)
)

RESPONSE_SCHEMA = {
    "type": "array",
    "items": {
        "type": "object",
        "properties": {
            "i": {"type": "integer"},
            "category": {"type": "string", "enum": sorted(SLUGS)},
            "confidence": {"type": "number"},
            "merchantName": {"type": "string"},
        },
        "required": ["i", "category", "confidence", "merchantName"],
    },
}


def parse_response(raw: str, batch: list[dict]) -> dict[str, LlmResult]:
    """LLM yanıtını doğrular: bilinmeyen sıra no, listede olmayan kategori, bozuk güven atlanır."""
    out: dict[str, LlmResult] = {}
    try:
        rows = json.loads(raw)
    except (json.JSONDecodeError, TypeError):
        log.warning("LLM yanıtı JSON değil")
        return out
    if not isinstance(rows, list):
        return out
    for row in rows:
        if not isinstance(row, dict):
            continue
        i, category = row.get("i"), row.get("category")
        if not isinstance(i, int) or not 0 <= i < len(batch) or category not in SLUGS:
            continue
        try:
            confidence = min(1.0, max(0.0, float(row.get("confidence", 0))))
        except (TypeError, ValueError):
            continue
        name = (row.get("merchantName") or "").strip() or None
        out[batch[i]["id"]] = LlmResult(category, confidence, name)
    return out


RETRYABLE = {429, 500, 502, 503, 504}
SERVICE_RETRY_WAITS = (1.0, 3.0)  # istek içinde: kısa (çağıran .NET'in zaman aşımı var)


class GeminiLlm:
    """Geçici hatalarda (429, 5xx) `retry_waits` saniye bekleyip tekrar dener; diğer hatalarda parti `none` kalır.

    `last_stats`: son `classify` çağrısının sayıları (gönderilen, yanıt alınan, başarısız kalem, uygun olmayan).
    """
    enabled = True

    def __init__(self, api_key: str, model: str, timeout_ms: int, retry_waits=SERVICE_RETRY_WAITS):
        from google import genai
        from google.genai import types

        self._types = types
        self._model = model
        self._client = genai.Client(api_key=api_key, http_options=types.HttpOptions(timeout=timeout_ms))
        self.retry_waits = tuple(retry_waits)
        self.sleep = time.sleep
        self.last_stats = {"sent": 0, "answered": 0, "failed": 0, "ineligible": 0}

    def _call(self, prompt: str):
        from google.genai import errors

        for attempt in range(len(self.retry_waits) + 1):
            try:
                return self._client.models.generate_content(
                    model=self._model,
                    contents=prompt,
                    config=self._types.GenerateContentConfig(
                        system_instruction=SYSTEM,
                        temperature=0,
                        response_mime_type="application/json",
                        response_json_schema=RESPONSE_SCHEMA,
                    ),
                )
            except errors.APIError as exc:
                if exc.code not in RETRYABLE or attempt == len(self.retry_waits):
                    raise
                log.info("LLM geçici hata %s, %.0f sn sonra tekrar", exc.code, self.retry_waits[attempt])
                self.sleep(self.retry_waits[attempt])
        raise AssertionError("ulaşılamaz")

    def classify(self, items: list[dict]) -> dict[str, LlmResult]:
        results: dict[str, LlmResult] = {}
        candidates = [i for i in items if eligible(i)]
        stats = {"sent": len(candidates), "answered": 0, "failed": 0, "ineligible": len(items) - len(candidates)}
        for start in range(0, len(candidates), BATCH):
            batch = candidates[start:start + BATCH]
            prompt = json.dumps([to_prompt_item(k, it) for k, it in enumerate(batch)], ensure_ascii=False)
            try:
                results.update(parse_response(self._call(prompt).text, batch))
            except Exception as exc:  # ağ, kota, yetki: yedek düşer, kalemler `none` kalır
                stats["failed"] += len(batch)
                log.warning("LLM çağrısı başarısız (%d kalem): %s %s", len(batch), type(exc).__name__,
                            getattr(exc, "code", ""))
        stats["answered"] = len(results)
        self.last_stats = stats
        return results


def build(settings, retry_waits=SERVICE_RETRY_WAITS) -> LlmFallback:
    if not settings.llm_enabled:
        return NoopLlm()
    if not settings.gemini_api_key:
        log.warning("AI_LLM_ENABLED=true ama GEMINI_API_KEY yok; LLM yedeği kapalı çalışıyor.")
        return NoopLlm()
    return GeminiLlm(settings.gemini_api_key, settings.llm_model, settings.llm_timeout_ms, retry_waits)
