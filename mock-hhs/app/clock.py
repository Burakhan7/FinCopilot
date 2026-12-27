"""Veri saati: veri uçlarının (hesap, bakiye, işlem, kart) "şimdi"si.

Varsayılan gerçek saat. Yalnız test ayarıyla (`MOCK_HHS_TEST_CLOCK=1`) kişi başına sabit bir ana çekilebilir (E2E: "dün
bağlan, bugün yeniden senkronla"). Rıza, token, GKD ve sistem sorgu kotası her zaman gerçek saati kullanır.
"""
from __future__ import annotations

from datetime import datetime

from .config import TR_TZ

_frozen: dict[str, datetime] = {}


def real_now() -> datetime:
    return datetime.now(TR_TZ)


def data_now(tckn: str) -> datetime:
    return _frozen.get(tckn) or real_now()


def freeze(tckn: str, when: datetime) -> None:
    _frozen[tckn] = when.astimezone(TR_TZ)


def release(tckn: str) -> None:
    _frozen.pop(tckn, None)


def frozen(tckn: str) -> datetime | None:
    return _frozen.get(tckn)
