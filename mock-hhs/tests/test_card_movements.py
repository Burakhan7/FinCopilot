"""Kart hareketleri (09) ÖHVPS v2.0.0 Tablo 24/25'e uygun mu: dönem değeri, zarf, alanlar, MCC, taksit, provizyon."""
from datetime import datetime, timedelta
from decimal import Decimal as D

import pytest

from app import config
from app.config import TR_TZ
from app.generator.engine import Simulator
from app.generator.personas import PERSONAS
from app.generator.store import PURCHASE_KINDS, _provisional_view, card_period, dataset, map_card_tx, mask, simulate

from .test_consent_flow import client  # noqa: F401
from .test_data_endpoints import AMOUNT, connect, hdr

MEHMET, AYSE = "10000000214", "10000000146"
TX_FIELDS = {"islemNo", "islemTutari", "orijinalIslemTutari", "islemTarihi", "borcAlacak", "islemAciklamasi",
             "islemPuanBilgileri", "toplamTaksitTutari", "toplamTaksitSayisi", "taksitDonemi", "saticiKategoriKodu"}
ENVELOPE = {"kartRef", "donemDegeri", "donemBaslangicTarihi", "donemBitisTarihi", "ekstreTuru", "ekstreBorcu",
            "asgariOdemeTutari", "donemTaksitTutari", "hesapKesimTarihi", "sonOdemeTarihi", "hareketBilgileri"}


def get(client, tok, ref="K9001-MK-01", hhs="9001", **params):
    return client.get(f"/kartlar/{ref}/kart-hareketleri", headers=hdr(tok, hhs=hhs), params=params)


def test_envelope_and_fields_follow_table_25(client):
    tok = connect(client)
    for donem in (-1, -3, 0):
        r = get(client, tok, donemDegeri=donem)
        assert r.status_code == 200, r.text
        body = r.json()
        assert set(body) <= ENVELOPE and body["donemDegeri"] == donem and body["ekstreTuru"] == "TRY"
        for m in body["hareketBilgileri"]:
            assert set(m) <= TX_FIELDS
            assert {"islemNo", "islemTutari", "islemTarihi", "borcAlacak", "islemAciklamasi"} <= set(m)
            assert AMOUNT.match(m["islemTutari"]["tutar"]) and not m["islemTutari"]["tutar"].startswith("-")
            assert m["borcAlacak"] in ("B", "A", "N")
    past = get(client, tok, donemDegeri=-1).json()
    assert past["ekstreBorcu"]["tutar"].startswith("-") and "hesapKesimTarihi" in past and "sonOdemeTarihi" in past


def test_removed_fields_and_date_window_not_used(client):
    tok = connect(client)
    body = get(client, tok, donemDegeri=-1).json()
    keys = {k for m in body["hareketBilgileri"] for k in m}
    assert not keys & {"islemTuru", "uyeIsyeri", "referansNo", "islemAciklama", "brcAlc", "taksitSayisi"}
    assert get(client, tok).status_code == 400  # donemDegeri zorunlu (doğrulama hatası 400)


@pytest.mark.parametrize("donem", [19, -13, 50, 100])
def test_invalid_period(client, donem):
    tok = connect(client)
    r = get(client, tok, donemDegeri=donem)
    assert r.status_code == 400 and r.json()["errorCode"] == "TR.OHVPS.Field.Invalid"


def test_statement_not_created():
    sim = Simulator(MEHMET, PERSONAS[MEHMET], datetime.now(TR_TZ).date(), days=45).run()
    card = sim.cards["K9001-MK-01"]
    card_period(card, -len(card.statements), datetime.now(TR_TZ))
    with pytest.raises(Exception) as e:
        card_period(card, -len(card.statements) - 1, datetime.now(TR_TZ))
    assert e.value.error_code == "TR.OHVPS.Business.StatementNotCreated"


def test_purchases_have_mcc_and_description_is_merchant_only():
    for tckn in PERSONAS:
        for card in dataset(tckn).cards.values():
            for mv in card.movements:
                out = map_card_tx(mv)
                if mv["_kind"] in PURCHASE_KINDS | {"IADE"}:  # iade alışverişin MCC'si ve işyeri adıyla gelir
                    assert len(out["saticiKategoriKodu"]) == 4 and out["saticiKategoriKodu"].isdigit()
                    assert out["islemAciklamasi"] == mv["islemAciklama"]
                else:
                    assert "saticiKategoriKodu" not in out


def test_sensitive_words_are_masked(monkeypatch):
    lines = [m for m in dataset(AYSE).cards["K9001-AY-01"].movements if m["_kind"] == "FAIZ"]
    assert lines and all("FAIZ" not in map_card_tx(m)["islemAciklamasi"] for m in lines)
    assert mask("AKDI/GECIKME FAIZI") == "AKDI/GECIKME ***ZI"
    monkeypatch.setattr(config, "MASK_STYLE", "tam")
    assert mask("KOMISYON TAHSILATI") == "******** TAHSILATI"


def collect(card, now):
    seen = []
    for donem in sorted(config.CREDIT_PERIODS - {99}):
        if donem < -len([s for s in card.statements if s["hesapKesimTarihi"] <= now.date()]):
            continue
        seen += [(donem, m) for m in card_period(card, donem, now)["items"]]
    return seen


def mid_month():
    """Ayın 15'inde biten veri: Mehmet'in 12 taksitli planı penceresinin 3. ayında başlar, son taksit ayın 21'inde
    (ekstre 20'si) düşer; ayın 21'inden sonra plan biter. Ayın ortasında plan her zaman sürer."""
    today = datetime.now(TR_TZ).date()
    end = today.replace(day=15)
    return simulate(MEHMET, end), datetime(end.year, end.month, end.day, 12, tzinfo=TR_TZ)


def test_installments_one_line_per_period_until_last():
    s, now = mid_month()
    card = s.cards["K9003-MK-01"]  # 12 taksit, hâlâ süren plan
    lines = [(d, m) for d, m in collect(card, now) if m["toplamTaksitSayisi"] == 12]
    assert sorted(m["taksitDonemi"] for _, m in lines) == list(range(1, 13))
    assert all(m["islemTutari"] == D("3000.00") and m["toplamTaksitTutari"] == D("36000") for _, m in lines)
    periods = [d for d, _ in sorted(lines, key=lambda x: x[1]["taksitDonemi"])]
    assert periods == sorted(periods) and len(set(periods)) == 12 and max(periods) > 0  # her dönemde bir, gelecekte de
    future = card_period(card, max(periods), now)["env"]
    assert future["donemTaksitTutari"]["tutar"] == "-3000.00"


def test_every_movement_in_exactly_one_period():
    now = datetime.now(TR_TZ)
    for tckn in PERSONAS:
        for card in dataset(tckn).cards.values():
            # Ek senaryolar (iptal edilen ve ön provizyon) ana veride yok, ayrı testlerde.
            seen = [m["islemNo"] for _, m in collect(card, now)
                    if m.get("islemNo") and "T" not in m["islemNo"][8:] and not m.get("_preauth")]
            seen += [m["islemNo"] for m in card_period(card, 99, now)["items"]
                     if not m.get("_voided") and not m.get("_preauth")]
            visible = [m for m in card.movements if m["islemTarihi"] <= now or (m["taksitDonemi"] or 1) > 1]
            assert sorted(seen) == sorted(m["islemNo"] for m in visible)


def test_provision_period(client, monkeypatch):
    now = datetime.now(TR_TZ)
    card = dataset(MEHMET).cards["K9001-MK-01"]
    prov = card_period(card, 99, now)["items"]
    assert all(m["_kind"] in PURCHASE_KINDS and now - timedelta(days=config.PROVISION_DAYS) < m["islemTarihi"] <= now
               for m in prov)
    assert not {id(m) for m in prov} & {id(m) for m in card_period(card, 0, now)["items"]}
    monkeypatch.setattr(config, "PROVISION_DAYS", 60)  # dönem içinde mutlaka provizyonda alışveriş olsun
    monkeypatch.setattr(config, "PROVISION_SAME_ISLEMNO", False)
    tok = connect(client)
    body = get(client, tok, donemDegeri=99).json()
    assert body["hareketBilgileri"] and all(m["islemNo"].startswith("P") for m in body["hareketBilgileri"])


def test_sort_filter_and_page_size(client):
    tok = connect(client)
    desc = get(client, tok, donemDegeri=-1).json()["hareketBilgileri"]
    asc = get(client, tok, donemDegeri=-1, srlmYon="Y").json()["hareketBilgileri"]
    dates = [m["islemTarihi"] for m in desc]
    assert dates == sorted(dates, reverse=True) and [m["islemTarihi"] for m in asc] == sorted(dates)
    r = get(client, tok, donemDegeri=-1, brcAlc="A")
    assert all(m["borcAlacak"] == "A" for m in r.json()["hareketBilgileri"])
    assert get(client, tok, donemDegeri=-1, syfKytSayi=101).status_code == 400


def test_fx_provision_shows_a_different_try_amount():
    now = datetime.now(TR_TZ)
    fx = next(m for t in PERSONAS for c in dataset(t).cards.values() for m in c.movements if m["dovizBilgisi"])
    view = _provisional_view(fx)
    assert view["islemNo"] == fx["islemNo"] and view["dovizBilgisi"] == fx["dovizBilgisi"]
    drift = view["islemTutari"] / fx["islemTutari"] - 1
    assert abs(drift - D(str(config.PROVISION_FX_DRIFT))) < D("0.001")


def test_voided_provisions_never_settle(monkeypatch):
    monkeypatch.setattr(config, "PROVISION_VOID_RATE", 1.0)
    now = datetime.now(TR_TZ)
    card = dataset(MEHMET).cards["K9001-MK-01"]
    voided = [m for m in card_period(card, 99, now)["items"] if m.get("_voided")]
    assert voided and all(m["mcc"] and m["islemNo"].endswith("V01") for m in voided)
    later = now + timedelta(days=config.PROVISION_DAYS + 1)  # süresi geçince 99'dan düşer, başka döneme de girmez
    assert not [m for m in card_period(card, 99, later)["items"] if m["islemNo"] in {v["islemNo"] for v in voided}]
    settled = {m["islemNo"] for _, m in collect(card, later)}
    assert not settled & {v["islemNo"] for v in voided}
    monkeypatch.setattr(config, "PROVISION_VOID_RATE", 0.0)
    assert not [m for m in card_period(card, 99, now)["items"] if m.get("_voided")]


def test_preauth_settles_with_a_lower_amount(monkeypatch):
    monkeypatch.setattr(config, "PROVISION_PREAUTH_RATE", 1.0)
    card = dataset(MEHMET).cards["K9001-MK-01"]
    now = datetime.now(TR_TZ)
    held = {m["islemNo"]: m for m in card_period(card, 99, now)["items"] if m.get("_preauth")}
    assert held
    # Aynı işlem kesinleşme gününden sonra 99'dan düşer, dönem içine provizyondan düşük tutarla gelir.
    for no, p in held.items():
        later = p["islemTarihi"] + timedelta(days=7)
        final = [m for m in card_period(card, 0, later)["items"] if m["islemNo"] == no]
        if not final:  # arada kesim olduysa kapanmış dönemde üretilmez
            continue
        f = final[0]
        assert f["mcc"] == p["mcc"] and f["islemAciklama"] == p["islemAciklama"]
        assert f["islemTutari"] < p["islemTutari"] and f["_hold"] == p["islemTutari"]
        assert no not in {m["islemNo"] for m in card_period(card, 99, later)["items"]}
    monkeypatch.setattr(config, "PROVISION_PREAUTH_RATE", 0.0)
    assert not [m for m in card_period(card, 99, now)["items"] if m.get("_preauth")]


def test_statement_is_cut_at_the_end_of_the_cut_day():
    """Kesim günü (K9003-MK-01: 20) ekstre henüz yok, günün hareketleri dönem içinde; ertesi gün ekstre o günü kapsar."""
    from datetime import date
    from app.generator.store import simulate
    cut = date(2026, 12, 20)
    assert dataset(MEHMET).cards["K9003-MK-01"].meta["statement_day"] == cut.day
    on_cut = simulate(MEHMET, cut).cards["K9003-MK-01"]
    after = simulate(MEHMET, cut + timedelta(days=1)).cards["K9003-MK-01"]
    assert on_cut.statements[-1]["hesapKesimTarihi"] < cut
    assert after.statements[-1]["hesapKesimTarihi"] == cut


DENIZ = "10000000528"


def test_refund_scenario():
    """İade senaryosu (İP4-3d-10): tam, iki parça kısmi, sonraki aya düşen, taksitlinin 2. ayında tam iade ve
    alışverişi olmayan iade; iade alışverişin adı ve MCC'siyle, tutarı dönem borcundan düşer."""
    card = dataset(DENIZ).cards["K9002-DA-01"]
    refunds = [m for m in card.movements if m["_kind"] == "IADE"]
    assert all(m["borcAlacak"] == "A" and m["mcc"] for m in refunds)
    by = {}
    for m in refunds:
        by.setdefault(m["islemAciklama"], []).append(m["islemTutari"])
    buys = {m["islemAciklama"]: m for m in card.movements if m["borcAlacak"] == "B" and m["islemAciklama"] in by}
    assert by["BOYNER KONAK"] == [D("1200"), D("800")]
    assert sum(by["LC WAIKIKI ALSANCAK"]) == buys["LC WAIKIKI ALSANCAK"]["islemTutari"]
    assert "AMAZON.COM.TR" not in buys
    koctas = next(m for m in refunds if m["islemAciklama"] == "KOCTAS BORNOVA")
    assert koctas["islemTarihi"].month != buys["KOCTAS BORNOVA"]["islemTarihi"].month
    # Taksitli: yansımış iki taksit iade edildi, kalan dört taksit hiçbir dönemde yok, plan kalktı.
    teknosa = [m for m in card.movements if m["islemAciklama"] == "TEKNOSA KARSIYAKA"]
    assert sorted(m["taksitDonemi"] for m in teknosa if m["borcAlacak"] == "B") == [1, 2]
    assert by["TEKNOSA KARSIYAKA"] == [D("4000.00")]
    assert [p.merchant for p in card.plans] == ["IKEA BORNOVA"]
    now = datetime.now(TR_TZ)
    future = [m for j in range(1, 19) for m in card_period(card, j, now)["items"]]
    assert future and all(m["islemAciklama"] == "IKEA BORNOVA" for m in future)


def test_card_paid_by_fast_from_another_bank():
    acc = dataset(DENIZ).accounts["A9001-DA-01"]
    pays = [t for t in acc.txs if t["_label"] == "kredi-karti-odemesi"]
    assert pays and all(t["islTur"] == "FAST" and t["karsiUnvan"] == "EGE BANK A.S." for t in pays)
    card = dataset(DENIZ).cards["K9002-DA-01"]
    lines = {m["islemTutari"] for m in card.movements if m["_kind"] == "ODEME"}
    assert {t["islTtr"] for t in pays} == lines


def test_transfer_fee_collected_by_reference_without_counterparty():
    """Kişiye havalenin masrafı transferin türüyle (HAVALE), karşı tarafsız, transferin referansıyla iki satır."""
    txs = dataset(DENIZ).accounts["A9001-DA-01"].txs
    transfers = [t for t in txs if t["islTur"] == "HAVALE" and t["karsiUnvan"] == "SELIN ARSLAN"]
    assert len(transfers) >= 11
    for t in transfers:
        fees = [f for f in txs if f["islAcklm"].startswith(f"{t['refNo']} REFERANSLI HAVALE")]
        assert [f["islAcklm"].split(" REFERANSLI ")[1] for f in fees] == ["HAVALE KOMISYONU TAHSILATI", "HAVALE - BSMV TAHSILATI"]
        assert all(f["islTur"] == "HAVALE" and f["karsiUnvan"] is None and f["brcAlc"] == "B"
                   and f["_label"] == "banka-masrafi" for f in fees)
        assert [f["islTtr"] for f in fees] == [D("3.99"), D("0.20")]
    assert all(t["_label"] == "transfer-giden" for t in transfers)


def test_personal_loan_installments_fixed_and_ended():
    """İP4-5: 12 taksitli kredi, her ay aynı gün sabit tutar, KREDI_ODEMESI; pencerede son taksitler görünür, plan biter."""
    txs = [t for t in dataset(DENIZ).accounts["A9001-DA-01"].txs if t["islTur"] == "KREDI_ODEMESI"]
    nos = [int(t["islAcklm"].rsplit(" ", 1)[1].split("/")[0]) for t in txs]
    assert len(txs) >= 8 and nos == list(range(nos[0], 13)) and nos[-1] == 12
    assert {t["islTtr"] for t in txs} == {D("4250.00")} and len({t["islGrckZaman"].day for t in txs}) == 1
    assert all(t["brcAlc"] == "B" and t["karsiUnvan"] is None and t["_label"] == "kredi-odemesi" for t in txs)
