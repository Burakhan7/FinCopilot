"""POST /categorize sözleşmesi (docs/ip4-ip5-plan.md İP4-3)."""
from __future__ import annotations

from typing import Literal

from pydantic import BaseModel, Field

from .config import MAX_ITEMS


class CategorizeItem(BaseModel):
    id: str = Field(min_length=1, max_length=64)
    kind: Literal["account", "card"]
    description: str | None = Field(default=None, max_length=1000)
    counterparty: str | None = Field(default=None, max_length=500)
    islTur: str | None = Field(default=None, max_length=64)
    islAmc: str | None = Field(default=None, max_length=8)
    direction: Literal["A", "B", "N"]
    kanal: str | None = Field(default=None, max_length=8)
    # ÖHVPS'deki gibi metin ("520.00"); sadece büyüklük kovası için kullanılır.
    amount: str | None = Field(default=None, max_length=32)
    # Satıcı kategori kodu (ISO 18245, 4 hane). İP4-3d-7: sözleşmede var, model şimdilik kullanmıyor.
    mcc: str | None = Field(default=None, pattern=r"^\d{4}$")
    # Kart hareketinin taksit sayısı (ÖHVPS 09 `toplamTaksitSayisi`); > 1 → taksitli. Hesap hareketinde boş.
    installmentCount: int | None = Field(default=None, ge=0, le=99)


class CategorizeRequest(BaseModel):
    items: list[CategorizeItem] = Field(max_length=MAX_ITEMS)


class CategorizeResult(BaseModel):
    id: str
    category: str
    confidence: float
    # Güven AI_LOW_CONFIDENCE altında: kategori gösterilir, kullanıcıdan onay istenir.
    lowConfidence: bool


class CategorizeResponse(BaseModel):
    modelVersion: str
    items: list[CategorizeResult]
