"""Yalnız test (E2E): kişi başına veri saati ve Mock'un kendi işlem listesi.

`MOCK_HHS_TEST_CLOCK=1` değilse bu uçlar kaydedilmez (404) ve /docs'ta hiçbir zaman görünmez. Veri saati yalnız veri
uçlarını (hesap, bakiye, işlem, kart) etkiler; rıza, token, GKD ve kota gerçek saatle çalışır.
"""
from datetime import datetime

from fastapi import APIRouter, Depends, HTTPException
from pydantic import BaseModel
from sqlalchemy.orm import Session

from .. import clock
from ..db import get_db
from ..generator import store
from ..generator.personas import PERSONAS

router = APIRouter(prefix="/_mock/test", include_in_schema=False)


class Saat(BaseModel):
    zaman: datetime


def _persona(tckn: str) -> dict:
    if tckn not in PERSONAS:
        raise HTTPException(404, "Böyle bir test kullanıcısı yok.")
    return PERSONAS[tckn]


@router.put("/saat/{tckn}")
def freeze(tckn: str, body: Saat):
    """Bu kişinin veri saatini verilen ana sabitler (saat dilimi zorunlu)."""
    _persona(tckn)
    if body.zaman.tzinfo is None:
        raise HTTPException(422, "zaman saat dilimiyle verilmeli.")
    clock.freeze(tckn, body.zaman)
    return {"tckn": tckn, "zaman": store.iso(clock.data_now(tckn))}


@router.delete("/saat/{tckn}", status_code=204)
def release(tckn: str):
    _persona(tckn)
    clock.release(tckn)


@router.get("/islemler/{tckn}")
def transactions(tckn: str, bas: datetime, bts: datetime, db: Session = Depends(get_db)):
    """Mock'un kendi verisi: veri saatine göre görünen hesap hareketleri, bas < islGrckZaman <= bts (ÖHVPS biçiminde)."""
    persona = _persona(tckn)
    upto = min(bts, clock.data_now(tckn))
    out = {}
    for acc in persona["accounts"]:
        view = store.account_view(tckn, acc["ref"], db)
        rows = sorted((t for t in view.txs if bas < t["islGrckZaman"] <= upto), key=lambda t: t["islGrckZaman"])
        out[acc["ref"]] = [store.map_tx(t, True) for t in rows]
    return {"veriSaati": store.iso(clock.data_now(tckn)), "hesaplar": out}
