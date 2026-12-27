"""Sabit geçmiş (D17): "Mock geçmişi sabittir, her gün yalnız yeni gün eklenir."

Mock veritabanı ilk oluştuğunda o günün tarihi (`birthday`) ve her kişi için seçilen tohum denemesi (`attempt:{tckn}`)
`mock_state` tablosuna tek işlemde yazılır. Simülasyon `birthday - 365` gününden bugüne koşar; tohum bugünü içermediği
ve üretim gün gün ilerlediği için önceki günlerin hareketleri her gün aynıdır. `-Sifirla` veritabanını siler, yeni
doğum günüyle yeni geçmiş üretilir.

Deneme seçimi (oluşurken denetim): doğum gününe kadarki geçmişte her düzenli kalem (kira, Bağ-Kur, fatura, kendi hesapları
arası…) bakiye yetmediği için hiç atlanmamış olmalı (hesabın simülasyondaki ilk gelirinden önceki gün hariç: geçmişin
başında o ayın geliri simülasyondan önce kalmış, açılış bakiyesi onu içermiyor; ör. Ayşe'nin harçlığı ayın 1'inde, yurt
kirası 3'ünde, doğum günü ayın 2'si ya da 3'üyse ilk kira tohumdan bağımsız yapılamaz), hesabın `min_kmh_accruals` değeri varsa en az o kadar KMH faiz
tahakkuku olmalı. Geçmezse deneme no artırılır; `HISTORY_MAX_ATTEMPTS` aşılırsa açılış hata verir. Bakiye ve force
kuralları değişmez; yalnız tohum seçilir. Seçilen no saklanır, açılışta yeniden seçilmez (denetim kuralı ileride
değişse de var olan geçmiş değişmez).
"""
from __future__ import annotations

import logging
from dataclasses import dataclass
from datetime import date

from .. import config
from ..clock import real_now
from .engine import Simulator
from .personas import PERSONAS

log = logging.getLogger("mock_hhs.history")

KMH_ACCRUAL = "KMH FAIZ TAHAKKUKU"


class HistoryError(RuntimeError):
    pass


@dataclass(frozen=True)
class History:
    birthday: date
    attempts: dict[str, int]


def problems(sim: Simulator) -> list[str]:
    """Denetim: boşsa geçmiş kabul edilir."""
    first_income = {ref: next((t["islGrckZaman"].date() for t in acc.txs if t["brcAlc"] == "A"), None)
                    for ref, acc in sim.accounts.items()}
    out = [f"{d}: {label} ({to}) bakiye yetmediği için yapılmadı" for d, ref, label, to in sim.missed
           if first_income[ref] is not None and d >= first_income[ref]]
    for acc in sim.p["accounts"]:
        need = acc.get("min_kmh_accruals")
        if need:
            n = sum(1 for t in sim.accounts[acc["ref"]].txs if t["islAcklm"] == KMH_ACCRUAL)
            if n < need:
                out.append(f"{acc['ref']}: {n} KMH faiz tahakkuku (en az {need})")
    return out


def choose_attempt(tckn: str, birthday: date, max_attempts: int | None = None) -> int:
    """Denetimi geçen ilk deneme no. Deterministik: aynı kişi + doğum günü her zaman aynı sonucu verir."""
    limit = max_attempts or config.HISTORY_MAX_ATTEMPTS
    last: list[str] = []
    for attempt in range(limit):
        sim = Simulator(tckn, PERSONAS[tckn], birthday, birthday=birthday, attempt=attempt).run()
        last = problems(sim)
        if not last:
            return attempt
    name = PERSONAS[tckn]["name"]
    raise HistoryError(f"{name}: {limit} denemede geçmiş denetimi geçmedi (doğum günü {birthday}). Son deneme: "
                       + "; ".join(last[:5]))


_state: History | None = None


def load() -> History:
    """Doğum gününü ve deneme no'larını okur; yoksa üretip tek işlemde yazar. Süreç başına bir kez."""
    global _state
    if _state is None:
        _state = _ensure()
    return _state


def reset_cache() -> None:
    """Testler: bir sonraki `load()` veritabanından yeniden okur."""
    global _state
    _state = None


def _ensure() -> History:
    from ..db import Consent, MockState, SessionLocal, init_db

    init_db()
    with SessionLocal() as db, db.begin():
        rows = {r.key: r.value for r in db.query(MockState)}
        fresh = "birthday" not in rows
        birthday = real_now().date() if fresh else date.fromisoformat(rows["birthday"])
        if fresh:
            db.add(MockState(key="birthday", value=birthday.isoformat()))
            if db.query(Consent).first() is not None:
                log.warning("Mock geçmişi bugünden (%s) sabitlendi; backend'deki eski senkron verisi uyuşmayabilir, "
                            "`.\\scripts\\dev-baslat.ps1 -Sifirla` önerilir", birthday)
        attempts: dict[str, int] = {}
        for tckn in PERSONAS:
            key = f"attempt:{tckn}"
            if key in rows:
                attempts[tckn] = int(rows[key])
                continue
            attempts[tckn] = choose_attempt(tckn, birthday)
            db.add(MockState(key=key, value=str(attempts[tckn])))
    log.info("Mock geçmişi: doğum günü %s, denemeler %s", birthday, attempts)
    return History(birthday, attempts)
