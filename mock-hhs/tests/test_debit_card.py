"""Banka kartı 08/09 (ÖHVPS v2.0.0 Tablo 23–25) ve 2b eşleştirmesinin test verisi."""
import re
from datetime import datetime, timedelta
from decimal import Decimal as D
from types import SimpleNamespace

from app import config
from app.config import TR_TZ
from app.generator.engine import Simulator
from app.generator.store import dataset, debit_period

from .test_consent_flow import client  # noqa: F401
from .test_data_endpoints import connect, hdr, win

TCKN, REF, ACC = "10000000214", "K9003-MK-02", "A9003-MK-01"


def sim():
    return dataset(TCKN)


def test_card_rows_match_account_rows():
    s = sim()
    moves = s.debit_movements[REF]
    acc_ids = {id(t) for t in s.accounts[ACC].txs}
    pos = [t for t in s.accounts[ACC].txs if t["islTur"] == "UYE_ISYERI_ISLEMLERI"]
    # Mehmet banka kartını az kullanıyor (yılda ~30–40 alışveriş; 12 aylık pencere bugüne göre kayar).
    assert len(pos) >= 20
    matched = [m for m in moves if m["_hesap"]]
    for m in matched:
        a = m["_hesap"]
        assert id(a) in acc_ids
        assert (a["islTtr"], a["brcAlc"]) == (m["islemTutari"], "B")
        assert timedelta(0) <= a["islGrckZaman"] - m["islemTarihi"] <= timedelta(days=1)
        # Hesapta bankanın metni, 09'da yalnız işyeri adı (Tablo 25).
        assert m["mcc"] and f"İŞYERİ : {m['islemAciklama']} MUTABAKAT : " in a["islAcklm"]
    assert len(matched) >= 0.9 * len(pos)
    assert all(re.fullmatch(r"(SANAL )?POS ALIŞVERİŞ \(YURTİÇİ\) KART NO : \*{4} İŞYERİ : .+ MUTABAKAT : \d{6}", t["islAcklm"])
               for t in pos)


def test_unmatched_rate_and_lags():
    """Oran, gerçek veride az satır olduğu için 2.000 sentetik hesap satırıyla ölçülür."""
    fake = SimpleNamespace(debit_movements={REF: []}, debit_cards={REF: {"last4": "5580"}})
    t0 = datetime(2026, 6, 1, 12, tzinfo=TR_TZ)
    rows = [{"islNo": f"N{i}", "islTtr": D("10.00"), "islGrckZaman": t0 + timedelta(hours=i)} for i in range(2000)]
    for row in rows:
        Simulator.debit_movement(fake, REF, row, "MIGROS", "market", None)
    moves = fake.debit_movements[REF]
    lags = [(row["islGrckZaman"] - m["islemTarihi"]).days
            for m in moves for row in [next(r for r in rows if r["islTtr"] == m["islemTutari"] and
                                            r["islGrckZaman"] - m["islemTarihi"] in
                                            {timedelta(days=k) for k in (0, 1, 3)})]]
    account_only = 1 - len(moves) / len(rows)
    shifted = sum(m["_hesap"] is None for m in moves) / len(rows)
    total = account_only + shifted
    assert 0.03 <= total <= 0.05, total
    assert account_only > 0.01 and shifted > 0.01
    assert set(lags) <= {0, 1, 3} and 0 in lags and 1 in lags


def test_periods_are_calendar_months():
    now = datetime.now(TR_TZ)
    moves = sim().debit_movements[REF]
    cur, prev = (debit_period(moves, REF, d, now) for d in (0, -1))
    assert cur["env"]["donemBaslangicTarihi"][:10] == now.date().replace(day=1).isoformat()
    assert prev["env"]["donemBitisTarihi"][:10] == (now.date().replace(day=1) - timedelta(days=1)).isoformat()
    assert all(m["islemTarihi"] <= now for m in cur["items"])
    ids = [m["islemNo"] for m in cur["items"] + prev["items"]]
    assert len(ids) == len(set(ids))


def test_api_movements_and_periods(client):
    # Mehmet banka kartını seyrek kullanır, son iki takvim ayı boş olabilir; Ece (yoğun banka kartı) her ay kullanır.
    tok = connect(client, tckn="10000000696", hhs="9003")
    url = "/kartlar/K9003-EK-02/kart-hareketleri"
    assert client.get(url, headers=hdr(tok, hhs="9003"), params={"donemDegeri": -1}).status_code == 200
    rows = []
    for d in (0, -1):  # ayın başında dönem içi boş olabilir: iki dönem birlikte denetlenir
        r = client.get(url, headers=hdr(tok, hhs="9003"), params={"donemDegeri": d})
        assert r.status_code == 200, r.text
        body = r.json()
        assert set(body) == {"kartRef", "donemDegeri", "donemBaslangicTarihi", "donemBitisTarihi", "ekstreTuru",
                             "hareketBilgileri"}  # ekstre/asgari/son ödeme alanı yok
        rows += body["hareketBilgileri"]
    assert rows and all(m["borcAlacak"] == "B" and len(m["saticiKategoriKodu"]) == 4 for m in rows)
    assert all("taksitDonemi" not in m for m in rows)
    for d in (-2, 1, 99):
        bad = client.get(url, headers=hdr(tok, hhs="9003"), params={"donemDegeri": d})
        assert bad.status_code == 400 and bad.json()["errorCode"] == "TR.OHVPS.Field.Invalid", d


def test_api_detail_has_only_debit_fields(client):
    tok = connect(client, hhs="9003")
    det = client.get(f"/kartlar/{REF}/kart-detay", headers=hdr(tok, hhs="9003")).json()
    assert set(det) == {"rizaNo", "kartRef", "ekstreTuru", "donemIciHareketToplami", "hesapKesimTarihi",
                        "sonrakiHesapKesimTarihi"}
    now = datetime.now(TR_TZ)
    cur = debit_period(sim().debit_movements[REF], REF, 0, now)["items"]
    assert -float(det["donemIciHareketToplami"]["tutar"]) == float(sum(m["islemTutari"] for m in cur))
    assert det["hesapKesimTarihi"][:7] == now.strftime("%Y-%m") and det["sonrakiHesapKesimTarihi"] > det["hesapKesimTarihi"]


def test_account_sort_direction(client):
    tok = connect(client)
    ref = "A9001-MK-01"
    w = win(30)
    def times(**p):
        r = client.get(f"/hesaplar/{ref}/islemler", headers=hdr(tok), params={**w, **p})
        assert r.status_code == 200, r.text
        return [t["islTml"]["islGrckZaman"] for t in r.json()["isller"]]
    default, desc, asc = times(), times(srlmYon="A"), times(srlmYon="Y")
    assert default == desc == sorted(desc, reverse=True) and asc == sorted(asc) and len(asc) > 1
    r = client.get(f"/hesaplar/{ref}/islemler", headers=hdr(tok), params={**w, "srlmKrtr": "islTtr"})
    assert r.status_code == 400


def test_card_sort_direction(client):
    tok = connect(client, hhs="9003")
    url = f"/kartlar/{REF}/kart-hareketleri"
    def times(**p):
        return [m["islemTarihi"] for m in client.get(url, headers=hdr(tok, hhs="9003"),
                                                       params={"donemDegeri": 0, **p}).json()["hareketBilgileri"]]
    assert times() == times(srlmYon="A") == sorted(times(), reverse=True)
    assert times(srlmYon="Y") == sorted(times())
