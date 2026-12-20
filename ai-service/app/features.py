"""Modelin girdisi: bir işlemden metin ve yapısal alanlar.

Eğitim (train/train.py) ve tahmin (app/categorizer.py) aynı fonksiyonları kullanır. Pipeline joblib ile
saklandığı için buradaki fonksiyonlar adıyla (modül yolu) kaydedilir: yeniden adlandırma eski modeli bozar.
"""
from __future__ import annotations

import math
from decimal import Decimal, InvalidOperation

from .normalizer import normalize


def text_of(description: str | None, counterparty: str | None) -> str:
    """Normalize açıklama + karşı taraf. Karşı taraf açıklamada zaten geçiyorsa tekrar eklenmez."""
    desc = normalize(description)
    cp = normalize(counterparty)
    if cp and cp not in desc:
        return f"{desc} {cp}".strip()
    return desc


def amount_bucket(amount: str | Decimal | float | None) -> str:
    """Tutarın büyüklük sınıfı (log2 kovası): 15 TL kahve ile 30.000 TL kira ayrışsın, tam tutar ezberlenmesin."""
    try:
        value = abs(Decimal(str(amount)))
    except (InvalidOperation, ValueError, TypeError):
        return "amt=?"
    if value <= 0:
        return "amt=0"
    return f"amt={int(math.log2(float(value)))}"


def meta_of(item: dict) -> str:
    """Yapısal alanlar boşlukla ayrılmış token'lar olarak (CountVectorizer ile bire bir kodlanır).

    Kart hareketinde ÖHVPS 09'da işlem türü alanı yok (Tablo 25): `islTur` gelse bile (eğitim CSV'sinde Mock'un iç türü)
    kullanılmaz, `tur=-`. Kartta ÖHVPS'te olan alanlar: tür (`kind=card`), yön (`borcAlacak`) ve taksitli mi
    (`toplamTaksitSayisi` > 1, `taksit=1`). Hesap hareketinde taksit yok: `taksit=-`.
    """
    card = item.get("kind") == "card"
    installments = item.get("installmentCount") or 0
    return " ".join([
        f"kind={item.get('kind') or '?'}",
        f"tur={'-' if card else item.get('islTur') or '-'}",
        f"amc={item.get('islAmc') or '-'}",
        f"dir={item.get('direction') or '?'}",
        f"kanal={item.get('kanal') or '-'}",
        f"taksit={(1 if int(installments) > 1 else 0) if card else '-'}",
        amount_bucket(item.get("amount")),
    ])


def to_record(item: dict) -> dict:
    return {"text": text_of(item.get("description"), item.get("counterparty")), "meta": meta_of(item)}


# Pipeline içinde FunctionTransformer'ın kullandığı seçiciler (modül düzeyinde: pickle edilebilsin).
def select_text(records: list[dict]) -> list[str]:
    return [r["text"] for r in records]


def select_meta(records: list[dict]) -> list[str]:
    return [r["meta"] for r in records]
