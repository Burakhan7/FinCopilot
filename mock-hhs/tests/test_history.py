"""D17: Mock geçmişi sabittir, her gün yalnız yeni gün eklenir.

Doğum günü B ile üretilen geçmiş, bugün B+1, B+7, B+60 olduğunda B ve önceki günlerde aynı kalmalı (hesap hareketi:
islNo, refNo, tutar, açıklama, bakiye; kart ve banka kartı hareketi: islemNo ve bütün alanlar; gün sonu bakiyeleri;
kesilmiş ekstreler). Doğal değişimler kesin kuralla hariç tutulur (`_natural_additions`):

1. B kart kesim günüyse ekstre B bitince kesilir: B tarihli ekstre satırları (faiz, BSMV, KKDF, yıllık ücret; 23:59)
   yalnız sonraki günlerin üretiminde vardır. 23:59'da oldukları için önceki satırların islemNo'su değişmez.
2. Banka kartı 09 satırı hesap satırından 1 ya da 3 gün önce tarihlidir (`debit_movement`, `lag`): hesap satırı B'den
   sonraki bir günde oluşunca B ve öncesine tarihli 09 satırı eklenir. Var olan 09 satırı değişmez.

Uç düzeyinde (ÖHVPS biçimi) ayrıca şimdiye göre hesaplanan görünümler zamanla doğal olarak değişir; bunlar
karşılaştırmaya alınmaz: 99 provizyonun kesinleşmesi/iptali, 08 kart detayı (dönem içi, kalan borç, ödenen), 09
`donemDegeri` etiketi (yeni kesimde 0 → -1). Karşılaştırılan: `map_tx` ve `map_card_tx` çıktısı.
"""
from collections import Counter
from datetime import date, datetime, time, timedelta

import pytest

from app import clock
from app.config import TR_TZ
from app.generator import history, store
from app.generator.engine import Simulator
from app.generator.history import KMH_ACCRUAL, choose_attempt, problems
from app.generator.personas import PERSONAS

from .test_consent_flow import client  # noqa: F401
from .test_data_endpoints import connect, hdr

ECE, ZEYNEP = "10000000696", "10000000382"


def _end_of(d: date) -> datetime:
    return datetime.combine(d, time.max, TR_TZ)


def _cut_days(p: dict) -> set[int]:
    return {c["statement_day"] for c in p["cards"] if c.get("kartTipi") == "K"}


def _birthdays(p: dict) -> dict[str, date]:
    """Sıradan gün, kesim günü (kredi kartı yoksa yine sıradan), ay sonu."""
    cuts = _cut_days(p)
    ordinary = next(date(2026, 11, d) for d in range(12, 28) if d not in cuts)
    cut = date(2026, 11, min(cuts)) if cuts else date(2026, 11, 3)
    return {"sıradan": ordinary, "kesim": cut, "ay sonu": date(2026, 11, 30)}


def _sim(tckn: str, birthday: date, attempt: int, end: date) -> Simulator:
    return store.simulate_history(tckn, birthday, attempt, end)


def _upto(rows, key, limit):
    return [r for r in rows if r[key] <= limit]


def _natural_additions(base: list, later: list, kind: str, b: date, later_sim: Simulator) -> list:
    """`later`'da olup `base`'de olmayan satırlar; doğal olmayan bir ek varsa hata."""
    ids = {r["islemNo"] for r in base}
    extra = [r for r in later if r["islemNo"] not in ids]
    for r in extra:
        if kind == "card":
            assert r["islemTarihi"].date() == b and r["islemTarihi"].time() == time(23, 59), r
            assert r["_kind"] in {"FAIZ", "VERGI", "UCRET"}, r
        else:  # 09: karşılığı olan hesap satırı B'den sonra, 1 ya da 3 gün sonra
            acc_rows = [t for a in later_sim.accounts.values() for t in a.txs
                        if t["islTur"] == "UYE_ISYERI_ISLEMLERI" and t["islTtr"] == r["islemTutari"]
                        and (t["islGrckZaman"] - r["islemTarihi"]) in (timedelta(days=1), timedelta(days=3))]
            assert any(t["islGrckZaman"] > _end_of(b) for t in acc_rows), r
    return extra


@pytest.mark.parametrize("tckn", list(PERSONAS))
def test_history_before_today_never_changes(tckn):
    p = PERSONAS[tckn]
    excluded = Counter()
    for label, b in _birthdays(p).items():
        attempt = choose_attempt(tckn, b)
        base = _sim(tckn, b, attempt, b)
        lim = _end_of(b)
        for k in (1, 7, 60):
            later = _sim(tckn, b, attempt, b + timedelta(days=k))
            assert later.start == base.start == b - timedelta(days=365)
            for ref, acc in base.accounts.items():
                old = _upto(acc.txs, "islGrckZaman", lim)
                new = _upto(later.accounts[ref].txs, "islGrckZaman", lim)
                assert new == old, f"{label} {b}+{k} {ref}: hesap hareketi değişti"
                assert [store.map_tx(t, True) for t in new] == [store.map_tx(t, True) for t in old]
                days = [d for d in acc.daily_balance if d <= b]
                assert [later.accounts[ref].daily_balance[d] for d in days] == [acc.daily_balance[d] for d in days]
            for ref, card in base.cards.items():
                old = _upto(card.movements, "islemTarihi", lim)
                new = _upto(later.cards[ref].movements, "islemTarihi", lim)
                for r in _natural_additions(old, new, "card", b, later):
                    assert b.day == card.meta["statement_day"], r
                    excluded[f"{label}: ekstre satırı {r['_kind']} {r['islemAciklama']}"] += 1
                kept = [r for r in new if r["islemNo"] in {o["islemNo"] for o in old}]
                assert kept == old, f"{label} {b}+{k} {ref}: kart hareketi değişti"
                assert [store.map_card_tx(m) for m in kept] == [store.map_card_tx(m) for m in old]
                cut = [s for s in card.statements if s["hesapKesimTarihi"] < b]
                fixed = ("hesapKesimTarihi", "sonOdemeTarihi", "donemBorcu", "asgariOdeme")
                assert [{f: s[f] for f in fixed} for s in later.cards[ref].statements[:len(cut)]] \
                    == [{f: s[f] for f in fixed} for s in cut]
            for ref, moves in base.debit_movements.items():
                old = _upto(moves, "islemTarihi", lim)
                new = _upto(later.debit_movements[ref], "islemTarihi", lim)
                for r in _natural_additions(old, new, "debit", b, later):
                    excluded["09 satırı, hesap satırı B'den sonra (lag 1/3 gün)"] += 1
                kept = [r for r in new if r["islemNo"] in {o["islemNo"] for o in old}]
                assert kept == old, f"{label} {b}+{k} {ref}: banka kartı hareketi değişti"
                assert [store.map_card_tx(m) for m in kept] == [store.map_card_tx(m) for m in old]
    print(f"\n{p['name']}: hariç tutulan doğal ekler {dict(excluded) or 'yok'}")


def test_birthday_does_not_depend_on_today():
    """Tohum bugünü içermez: aynı doğum günü + deneme, farklı bitiş günlerinde aynı başlangıç durumunu verir."""
    b = date(2026, 6, 1)
    a = Simulator(ZEYNEP, PERSONAS[ZEYNEP], b, birthday=b, attempt=0)
    c = Simulator(ZEYNEP, PERSONAS[ZEYNEP], b + timedelta(days=30), birthday=b, attempt=0)
    assert a.rng.getstate() == c.rng.getstate() and a.start == c.start
    legacy = Simulator(ZEYNEP, PERSONAS[ZEYNEP], b)
    assert legacy.start == a.start and legacy.rng.getstate() != a.rng.getstate()  # eğitim verisinin tohumu ayrı


def test_fx_path_is_fixed_to_365_days():
    b = date(2026, 6, 1)
    short = Simulator(ZEYNEP, PERSONAS[ZEYNEP], b, birthday=b)
    long = Simulator(ZEYNEP, PERSONAS[ZEYNEP], b + timedelta(days=90), birthday=b)
    for d in (short.start, b - timedelta(days=100), b):
        assert short.fx("USD", d) == long.fx("USD", d)
    assert long.fx("USD", b + timedelta(days=60)) != long.fx("USD", b)  # aynı eğimle sürer


def test_validation_holds_for_120_consecutive_birthdays():
    """Her doğum gününde her kişi için denetimi geçen deneme bulunur; dağılım raporlanır."""
    dist: dict[str, Counter] = {t: Counter() for t in PERSONAS}
    start = date(2026, 9, 1)
    for i in range(120):
        b = start + timedelta(days=i)
        for tckn, p in PERSONAS.items():
            attempt = choose_attempt(tckn, b)
            dist[tckn][attempt] += 1
            sim = Simulator(tckn, p, b, birthday=b, attempt=attempt).run()
            assert problems(sim) == []
            if tckn == ZEYNEP:
                assert sum(1 for t in sim.accounts["A9003-ZD-01"].txs if t["islAcklm"] == KMH_ACCRUAL) >= 3
                rent = [t for t in sim.accounts["A9002-ZD-01"].txs if t["karsiUnvan"] == "SELIN AKSOY"]
                assert len({(t["islGrckZaman"].year, t["islGrckZaman"].month) for t in rent}) >= 12
    print("\nDeneme no dağılımı (120 doğum günü, 2026-09-01'den):")
    for tckn, c in dist.items():
        print(f"  {PERSONAS[tckn]['name']}: {dict(sorted(c.items()))}, en çok {max(c)}")


def test_regular_incomes_are_never_skipped():
    """Gelir (alacak) bakiyeye bakmaz: düzenli gelirler her ay vardır (denetim yalnız giderleri izler)."""
    b = date(2026, 11, 17)
    for tckn, p in PERSONAS.items():
        sim = Simulator(tckn, p, b, birthday=b, attempt=choose_attempt(tckn, b)).run()
        for inc in (i for i in p["incomes"] if not i.get("irregular") and "months_active" not in i):
            got = [t for t in sim.accounts[inc["account"]].txs
                   if t["brcAlc"] == "A" and t["islAcklm"] == f"{inc['islTur']} - {inc['from']} - {inc['desc']}"]
            assert len(got) >= 12, (p["name"], inc["desc"], len(got))


def test_attempts_are_exhausted_with_a_clear_error():
    with pytest.raises(history.HistoryError, match="denemede geçmiş denetimi geçmedi"):
        # Zeynep'in kirası 0. denemede bu günde atlanıyorsa 1 deneme yetmez; atlanmıyorsa başka güne bak.
        for i in range(60):
            b = date(2026, 3, 1) + timedelta(days=i)
            if problems(Simulator(ZEYNEP, PERSONAS[ZEYNEP], b, birthday=b, attempt=0).run()):
                choose_attempt(ZEYNEP, b, max_attempts=1)
        pytest.fail("60 günde 0. denemesi başarısız olan doğum günü bulunamadı")


# ------------------------------------------------------------------ mock_state
def test_birthday_and_attempts_are_stored_once_and_not_rechosen():
    from app.db import MockState, SessionLocal
    h = history.load()
    with SessionLocal() as db:
        rows = {r.key: r.value for r in db.query(MockState)}
    assert rows["birthday"] == h.birthday.isoformat()
    assert {k: int(v) for k, v in rows.items() if k.startswith("attempt:")} == {f"attempt:{t}": a for t, a in h.attempts.items()}

    # Saklanan deneme no açılışta yeniden seçilmez (denetim kuralı değişse de geçmiş aynı kalır).
    key, original = f"attempt:{ECE}", rows[f"attempt:{ECE}"]
    with SessionLocal() as db, db.begin():
        db.get(MockState, key).value = "7"
    try:
        history.reset_cache()
        assert history.load().attempts[ECE] == 7 and history.load().birthday == h.birthday
    finally:
        with SessionLocal() as db, db.begin():
            db.get(MockState, key).value = original
        history.reset_cache()


def test_existing_database_without_birthday_gets_today_and_a_warning(caplog, client):
    from app.db import MockState, SessionLocal
    connect(client)  # var olan rıza: eski veritabanı
    with SessionLocal() as db, db.begin():
        saved = {r.key: r.value for r in db.query(MockState)}
        db.query(MockState).delete()
    try:
        history.reset_cache()
        with caplog.at_level("WARNING", logger="mock_hhs.history"):
            h = history.load()
        assert h.birthday == clock.real_now().date()
        assert any("-Sifirla" in r.getMessage() for r in caplog.records)
    finally:
        with SessionLocal() as db, db.begin():
            db.query(MockState).delete()
            db.add_all(MockState(key=k, value=v) for k, v in saved.items())
        history.reset_cache()


# ------------------------------------------------------------------ veri saati
def test_test_clock_endpoints_are_404_when_disabled(client):
    assert client.put(f"/_mock/test/saat/{ECE}", json={"zaman": "2026-12-01T10:00:00+03:00"}).status_code == 404
    assert client.delete(f"/_mock/test/saat/{ECE}").status_code == 404
    assert client.get(f"/_mock/test/islemler/{ECE}", params={"bas": "2026-12-01T00:00:00+03:00",
                                                            "bts": "2026-12-02T00:00:00+03:00"}).status_code == 404
    assert "/_mock/test" not in client.get("/openapi.json").text


def test_test_clock_router_when_enabled():
    from fastapi import FastAPI
    from fastapi.testclient import TestClient

    from app.routers import test_clock
    app = FastAPI()
    app.include_router(test_clock.router)
    c = TestClient(app)
    t1 = clock.real_now().replace(microsecond=0) - timedelta(days=1)
    try:
        assert c.put(f"/_mock/test/saat/{ECE}", json={"zaman": t1.isoformat()}).json()["zaman"] == store.iso(t1)
        r = c.get(f"/_mock/test/islemler/{ECE}", params={"bas": (t1 - timedelta(days=2)).isoformat(),
                                                        "bts": clock.real_now().isoformat()}).json()
        rows = [t for refs in r["hesaplar"].values() for t in refs]
        assert rows and all(datetime.fromisoformat(t["islTml"]["islGrckZaman"]) <= t1 for t in rows)
        assert c.put(f"/_mock/test/saat/{ECE}", json={"zaman": "2026-12-01T10:00:00"}).status_code == 422
        assert c.put("/_mock/test/saat/123", json={"zaman": t1.isoformat()}).status_code == 404
    finally:
        assert c.delete(f"/_mock/test/saat/{ECE}").status_code == 204
    assert clock.frozen(ECE) is None
    assert "/_mock/test" not in c.get("/openapi.json").text


def test_frozen_data_clock_moves_only_data_not_quota(client):
    """Veri saati yalnız veri uçlarını etkiler: dün sabitlenince bugünün hareketleri görünmez, kota bugüne yazılır."""
    from app.db import QueryLog, SessionLocal
    tok = connect(client, tckn=ECE, hhs="9003")
    real = clock.real_now()
    t1 = real - timedelta(days=1)
    params = {"hesapIslemBslTrh": (real - timedelta(hours=24)).isoformat(), "hesapIslemBtsTrh": real.isoformat(),
              "syfKytSayi": 100}
    clock.freeze(ECE, t1)
    try:
        r = client.get("/hesaplar/A9003-EK-01/islemler", headers=hdr(tok, psu="H", hhs="9003"), params=params)
        assert r.status_code == 200, r.text
        times = [datetime.fromisoformat(i["islTml"]["islGrckZaman"]) for i in r.json()["isller"]]
        assert all(t <= t1 for t in times)
        bky = client.get("/hesaplar/A9003-EK-01/bakiye", headers=hdr(tok, hhs="9003")).json()["bky"]
        assert datetime.fromisoformat(bky["bkyZmn"]) == t1.replace(microsecond=0)
        with SessionLocal() as db:
            assert db.query(QueryLog).filter(QueryLog.day == real.date().isoformat()).count() >= 1
    finally:
        clock.release(ECE)
    # Bırakılınca gerçek saate döner: aynı pencerede dünün sabit anından sonraki hareketler de görünür.
    r = client.get("/hesaplar/A9003-EK-01/islemler", headers=hdr(tok, psu="H", hhs="9003"), params=params)
    with SessionLocal() as db:
        expected = [t for t in store.account_view(ECE, "A9003-EK-01", db).txs
                    if real - timedelta(hours=24) <= t["islGrckZaman"] <= real]
    assert int(r.headers["X-Total-Count"]) == len(expected) > len(times)
