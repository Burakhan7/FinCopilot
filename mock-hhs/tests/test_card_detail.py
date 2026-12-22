"""Kart detayı (08) ÖHVPS v2.0.0 Tablo 23'e uygun mu ve kart hareketleriyle (09) tutarlı mı."""
from datetime import datetime
from decimal import Decimal as D

import pytest

from app.config import TR_TZ
from app.generator.personas import PERSONAS
from app.generator.store import card_period, dataset, map_card_detail

from .test_consent_flow import client  # noqa: F401
from .test_card_movements import mid_month
from .test_data_endpoints import AMOUNT, connect, hdr

FIELDS = {"rizaNo", "kartRef", "ekstreTuru", "toplamLimit", "kullanilabilirLimit", "donemIciHareketToplami",
          "ekstreBorcu", "kalanEkstreBorcu", "asgariOdemeTutari", "kalanAsgariOdemeTutari", "hesapKesimTarihi",
          "sonrakiHesapKesimTarihi", "sonOdemeTarihi", "sonrakiSonOdemeTarihi", "puanBilgisi", "nakitCekimLimiti",
          "kullanilabilirNakitCekimLimiti", "kalanToplamTaksitTutari", "donemTaksitTutarBilgisi"}
CREDIT_REQUIRED = {"rizaNo", "kartRef", "ekstreTuru", "toplamLimit", "kullanilabilirLimit", "donemIciHareketToplami",
                   "kalanEkstreBorcu", "asgariOdemeTutari", "kalanAsgariOdemeTutari", "hesapKesimTarihi",
                   "sonrakiHesapKesimTarihi", "sonOdemeTarihi", "sonrakiSonOdemeTarihi", "nakitCekimLimiti",
                   "kullanilabilirNakitCekimLimiti", "kalanToplamTaksitTutari"}
CARDS = [(t, r) for t in PERSONAS for r in dataset(t).cards]


def money(obj) -> D:
    assert set(obj) == {"tutar", "paraBirimi"} and AMOUNT.match(obj["tutar"])
    return D(obj["tutar"])


def test_api_fields_and_old_fields_removed(client):
    tok = connect(client)
    r = client.get("/kartlar/K9001-MK-01/kart-detay", headers=hdr(tok))
    assert r.status_code == 200, r.text
    det = r.json()
    assert CREDIT_REQUIRED <= set(det) <= FIELDS
    assert not set(det) & {"donemBorcu", "asgariOdeme", "limitTutari", "kullanilanLimit", "prBrm"}
    assert det["ekstreTuru"] == "TRY" and det["rizaNo"]
    assert client.get("/kartlar/K9001-MK-01/kart-detay", headers=hdr(tok), params={"ekstreTuru": "USD"}).status_code == 400


@pytest.mark.parametrize("tckn,ref", CARDS)
def test_signs_and_relations(tckn, ref):
    now = datetime.now(TR_TZ)
    card = dataset(tckn).cards[ref]
    det = map_card_detail(card, now, "R")
    assert money(det["toplamLimit"]) > 0 and money(det["nakitCekimLimiti"]) > 0  # işaretsiz
    for k in ("ekstreBorcu", "kalanEkstreBorcu", "asgariOdemeTutari", "kalanAsgariOdemeTutari", "kalanToplamTaksitTutari"):
        if k in det:
            assert money(det[k]) <= 0, k  # borç eksi, asla artı değil
    assert money(det["kalanEkstreBorcu"]) >= money(det["ekstreBorcu"])  # kalan ≤ ekstre (mutlak)
    assert money(det["kullanilabilirNakitCekimLimiti"]) <= money(det["nakitCekimLimiti"])
    assert det["sonrakiHesapKesimTarihi"] > det["hesapKesimTarihi"]
    assert det["sonrakiSonOdemeTarihi"] > det["sonrakiHesapKesimTarihi"]


@pytest.mark.parametrize("tckn,ref", CARDS)
def test_consistent_with_card_movements(tckn, ref):
    now = datetime.now(TR_TZ)
    card = dataset(tckn).cards[ref]
    det = map_card_detail(card, now, "R")
    last = card_period(card, -1, now)["env"]
    assert det["ekstreBorcu"] == last["ekstreBorcu"] and det["hesapKesimTarihi"] == last["hesapKesimTarihi"]
    assert det["sonrakiHesapKesimTarihi"] == card_period(card, 0, now)["env"]["donemBitisTarihi"]
    for f in det.get("donemTaksitTutarBilgisi", []):
        assert f["donemDegeri"] >= 1
        assert card_period(card, f["donemDegeri"], now)["env"]["donemTaksitTutari"] == f["donemTaksitTutari"]
    remaining = sum((p.per * (p.n - p.billed) for p in card.plans), D("0"))
    assert -money(det["kalanToplamTaksitTutari"]) == remaining


def test_installment_card_lists_future_periods():
    s, now = mid_month()  # ayın 21'inden sonra Mehmet'in planı biter (test_card_movements.mid_month)
    det = map_card_detail(s.cards["K9003-MK-01"], now, "R")
    future = det["donemTaksitTutarBilgisi"]
    assert future and all(money(f["donemTaksitTutari"]) == D("-3000.00") for f in future)
    assert [f["donemDegeri"] for f in future] == list(range(1, len(future) + 1))


@pytest.mark.parametrize("tckn,ref", CARDS)
def test_available_limit_holds_every_provision_once(tckn, ref):
    """İP5-3: `kullanilabilirLimit` = limit − kullanılan − her provizyon bir kez (olağan provizyon `used`'da; ön provizyon
    ve 99'da görünen iptal adayı ayrıca). .NET bekleyen provizyonları bu değerden bir daha düşmez."""
    from app.generator.store import voided_provisions
    now = datetime.now(TR_TZ)
    card = dataset(tckn).cards[ref]
    det = map_card_detail(card, now, "R")
    pending = card_period(card, 99, now)["items"]
    held = sum((m["islemTutari"] for m in pending if m.get("_preauth") or m.get("_voided")), D("0"))
    settled_preauth = sum((m["islemTutari"] for m in card_period(card, 0, now)["items"] if m.get("_preauth")), D("0"))
    assert held == sum((m["islemTutari"] for m in pending if m.get("_preauth")), D("0")) + sum(
        (m["islemTutari"] for m in voided_provisions(card, now)), D("0"))
    assert money(det["kullanilabilirLimit"]) == card.limit - card.used - held - settled_preauth
