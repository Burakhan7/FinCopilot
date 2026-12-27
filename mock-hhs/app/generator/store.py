"""Üretilen veriyi önbellekler ve ÖHVPS alan adlarına çevirir.

Veri (D17, `history.py`) doğum gününden 365 gün önce başlar ve kişinin veri saatine (`clock.data_now`, varsayılan bugün)
kadar üretilir; önceki günler her gün aynıdır. `simulate()` eski davranıştır (son 365 gün, tohum bitiş günü): yalnız
eğitim verisi dışa aktarımı ve üretecin kendi testleri kullanır.
Alan adları tek yerde (bu dosya) olduğu için spesifikasyonla farklılık
bulunursa sadece burası değişir.
"""
from __future__ import annotations

import calendar
import hashlib
import random
import re
from datetime import date, datetime, time, timedelta, timezone
from decimal import Decimal as D
from functools import lru_cache

from .. import clock
from ..config import TR_TZ
from . import history
from .engine import Simulator
from .personas import PERSONAS


@lru_cache(maxsize=16)
def simulate(tckn: str, end: date) -> Simulator:
    """Eski tohum (tckn + bitiş günü), son 365 gün: eğitim verisi bu tohumla üretildi (labels_synthetic.csv aynı kalır)."""
    return Simulator(tckn, PERSONAS[tckn], end).run()


@lru_cache(maxsize=64)
def simulate_history(tckn: str, birthday: date, attempt: int, end: date) -> Simulator:
    """Sabit geçmiş (D17): `birthday - 365`'ten `end`'e."""
    return Simulator(tckn, PERSONAS[tckn], end, birthday=birthday, attempt=attempt).run()


def dataset(tckn: str, end: date | None = None) -> Simulator:
    """Kişinin sabit geçmişi, veri saatinin gününe kadar (`end` verilirse o güne kadar)."""
    h = history.load()
    return simulate_history(tckn, h.birthday, h.attempts[tckn], end or clock.data_now(tckn).date())


class AccountView:
    """Sentetik hesap + elle eklenen (demo) hareketlerin birleşik görünümü."""

    def __init__(self, state, injected: list):
        self.meta = state.meta
        self.kmh_limit = state.kmh_limit
        if not injected:
            self.txs = state.txs
            return
        txs = [dict(t) for t in state.txs] + injected
        txs.sort(key=lambda t: t["islGrckZaman"])
        bal = state.meta["initial"]
        for tx in txs:
            bal += tx["islTtr"] if tx["brcAlc"] == "A" else -tx["islTtr"]
            tx["gnclBky"] = bal
        self.txs = txs

    def balance_at(self, when: datetime) -> D:
        last = self.meta["initial"]
        for tx in self.txs:
            if tx["islGrckZaman"] > when:
                break
            last = tx["gnclBky"]
        return last


def account_view(tckn: str, ref: str, db) -> AccountView:
    from ..db import InjectedTx
    state = dataset(tckn).accounts[ref]
    rows = db.query(InjectedTx).filter(InjectedTx.tckn == tckn, InjectedTx.hsp_ref == ref).all()
    injected = []
    for r in rows:
        z = r.zaman.replace(tzinfo=timezone.utc) if r.zaman.tzinfo is None else r.zaman
        injected.append({
            "islNo": f"{z.astimezone(TR_TZ):%Y%m%d}DEMO{r.id:05d}", "refNo": f"DEMO{r.id:06d}", "islTtr": D(r.tutar),
            "prBrm": state.meta["currency"], "islGrckZaman": z.astimezone(TR_TZ), "kanal": "D", "brcAlc": r.brc_alc,
            "islTur": r.isl_tur, "islAmc": r.isl_amc, "islAcklm": r.aciklama, "ohkMsj": None,
            "karsiUnvan": r.karsi_unvan, "karsiIban": None,
        })
    return AccountView(state, injected)


def amt(x: D) -> str:
    return f"{x:.2f}"


def iso(dt: datetime | date) -> str:
    if isinstance(dt, datetime):
        return dt.astimezone(TR_TZ).isoformat(timespec="seconds")
    return datetime(dt.year, dt.month, dt.day, tzinfo=TR_TZ).isoformat(timespec="seconds")


# ---------------------------------------------------------------- IBAN
def _iban(bank_code: str, account_no: str) -> str:
    """Geçerli kontrol basamaklı kurgusal TR IBAN üretir (TRkk + 5 banka + 1 rezerv + 16 hesap)."""
    bban = f"{int(bank_code):05d}0{account_no:0>16}"
    numeric = "".join(str(int(ch, 36)) for ch in bban + "TR00")
    check = 98 - int(numeric) % 97
    return f"TR{check:02d}{bban}"


def account_number(acc_meta: dict) -> str:
    digits = str(int(hashlib.sha256(acc_meta["ref"].encode()).hexdigest(), 16))[:16]
    return _iban(acc_meta["bank"], digits)


# ---------------------------------------------------------------- dönüştürücüler
def map_account(acc_meta: dict, persona: dict, riza_no: str, detailed: bool) -> dict:
    out = {
        "rizaNo": riza_no,
        "hspTml": {
            "hspRef": acc_meta["ref"],
            "hspNo": account_number(acc_meta),
            "hspShb": persona["name"].upper(),
            "subeAdi": acc_meta["sube"],
            "kisaAd": acc_meta["product"],
            "prBrm": acc_meta["currency"],
            "hspTur": "B",
            "hspTip": acc_meta["hspTip"],
            "hspUrunAdi": acc_meta["product"],
            "hspDrm": "AKTIF",
        },
    }
    if detailed:
        out["hspDty"] = {"hspAclsTrh": iso(date.fromisoformat(acc_meta["opened"]))}
    return out


def map_balance(acc_state, now: datetime) -> dict:
    bal = acc_state.balance_at(now)
    out = {
        "hspRef": acc_state.meta["ref"],
        "bky": {"bkyTtr": amt(bal), "blkTtr": "0.00", "prBrm": acc_state.meta["currency"], "bkyZmn": iso(now)},
    }
    if acc_state.kmh_limit > 0:
        out["krdHsp"] = {"kulKrdTtr": amt(max(D("0"), -bal)), "krdDhlGstr": "0"}
    return out


def map_tx(tx: dict, detailed: bool) -> dict:
    tml = {
        "islNo": tx["islNo"], "refNo": tx["refNo"], "islTtr": amt(tx["islTtr"]), "prBrm": tx["prBrm"],
        "islGrckZaman": iso(tx["islGrckZaman"]), "kanal": tx["kanal"], "brcAlc": tx["brcAlc"], "islTur": tx["islTur"],
    }
    out = {"islTml": tml}
    if detailed:
        if tx["islAmc"]:
            tml["islAmc"] = tx["islAmc"]
        tml["islAcklm"] = tx["islAcklm"]
        if tx["ohkMsj"]:
            tml["ohkMsj"] = tx["ohkMsj"]
        dty = {}
        if tx["karsiUnvan"]:
            dty["odmKsnm"] = tx["karsiUnvan"]
        if tx["karsiIban"]:
            dty["odmHsbNo"] = tx["karsiIban"]
        if dty:
            out["islDty"] = dty
    return out


def map_card(card_meta: dict, persona: dict, riza_no: str) -> dict:
    return {
        "rizaNo": riza_no,
        "kartRef": card_meta["ref"],
        "kartSonNo": card_meta["last4"],
        "kartSh": persona["name"].upper(),
        "kartTipi": card_meta["kartTipi"],
        "altKartTipi": "A",
        "kartFormu": "F",
        "kartTuru": "B",
        "kartStatu": "A",
        "kartSema": card_meta["kartSema"],
        "kartUrunAdi": card_meta["product"],
    }


def _month_end(d: date) -> date:
    return _cut(d.year, d.month, 31)


def debit_period(moves: list, ref: str, donem: int, now: datetime) -> dict:
    """Banka kartı `donemDegeri`: 0 = bu takvim ayı (bugüne kadar), -1 = önceki takvim ayı (Tablo 24)."""
    first = _shift(now.date(), donem, 1)
    last = _month_end(first)
    items = [m for m in moves if first <= m["islemTarihi"].date() <= last and m["islemTarihi"] <= now]
    env = {"kartRef": ref, "donemDegeri": donem, "donemBaslangicTarihi": iso(first), "donemBitisTarihi": iso(last),
           "ekstreTuru": "TRY"}
    return {"env": env, "items": items, "provisional": False}


def map_debit_card_detail(moves: list, ref: str, now: datetime, riza_no: str, ekstre: str = "TRY") -> dict:
    """Banka kartı detayı (Tablo 23): limit, ekstre, asgari/son ödeme, nakit ve taksit alanları dönülmez.
    `donemIciHareketToplami` ay başından bugüne; `hesapKesimTarihi` sorgulanan ayın son takvim günü."""
    items = debit_period(moves, ref, 0, now)["items"]
    net = sum((m["islemTutari"] if m["borcAlacak"] == "A" else -m["islemTutari"] for m in items), D("0"))
    this_end = _month_end(now.date())
    return {"rizaNo": riza_no, "kartRef": ref, "ekstreTuru": ekstre, "donemIciHareketToplami": tutar_signed(net),
            "hesapKesimTarihi": iso(this_end), "sonrakiHesapKesimTarihi": iso(_month_end(_shift(this_end, 1, 1)))}


def map_card_detail(card_state, now: datetime, riza_no: str, ekstre: str = "TRY") -> dict:
    """Kredi kartı detayı, ÖHVPS v2.0.0 Tablo 23. Tutarlar {tutar, paraBirimi}; borçlar eksi, limitler işaretsiz.

    09 ile tutarlı: `ekstreBorcu` = 09'da -1 döneminin ekstre borcu; `donemTaksitTutarBilgisi[j]` = 09'da j. dönemin
    `donemTaksitTutari`; `kalanToplamTaksitTutari` = dönem içi + ileriki dönem taksitleri.
    """
    from .. import config
    day = card_state.meta["statement_day"]
    sts = [st for st in card_state.statements if st["hesapKesimTarihi"] <= now.date()]
    st = sts[-1] if sts else None
    current = card_period(card_state, 0, now)
    nxt = date.fromisoformat(current["env"]["donemBitisTarihi"][:10])
    pending = card_period(card_state, 99, now)["items"]
    signed = lambda m: m["islemTutari"] if m["borcAlacak"] == "A" else -m["islemTutari"]  # noqa: E731
    # `donemIciHareketToplami` yalnız son kesimden sonraki görünen (kesin) hareketler: `kalanEkstreBorcu`'nu içermez; ekstre
    # ödemeleri kalan ekstre borcunu düşürdüğü için dönem içi toplama girmez (iki kez sayılmasın; anlamı doğrulanmalı).
    net = sum((signed(m) for m in current["items"] if m["_kind"] != "ODEME"), D("0"))
    remaining = (st["donemBorcu"] - st["odenen"]) if st else D("0")
    remaining_min = max(D("0"), st["asgariOdeme"] - st["odenen"]) if st else D("0")
    future = []
    for j in range(1, 19):
        env = card_period(card_state, j, now)["env"]
        if "donemTaksitTutari" in env:
            future.append({"donemDegeri": j, "donemTaksitTutari": env["donemTaksitTutari"]})
    current_inst = sum((m["islemTutari"] for m in current["items"] if m["toplamTaksitSayisi"]), D("0"))
    all_inst = current_inst + sum((-D(f["donemTaksitTutari"]["tutar"]) for f in future), D("0"))
    cash = q2(card_state.limit * D(str(config.CASH_ADVANCE_LIMIT_RATIO)))
    # `kullanilabilirLimit` görünen verilerle tutarlı (İP5-3): toplamLimit − kullanilabilirLimit = kalanEkstreBorcu
    # + dönem içi hareket + 99'daki her provizyon bir kez (olağan, bekleyen ön provizyon, iptal adayı; .NET ayrıca düşmez)
    # + ileriki dönem taksitleri. Üretecin iç `used` değeri kullanılmaz: bugünün `now`'dan sonraki hareketlerini de içerir.
    held = -sum((signed(m) for m in pending), D("0"))
    future_inst = sum((-D(f["donemTaksitTutari"]["tutar"]) for f in future), D("0"))
    available = card_state.limit - remaining + net - held - future_inst
    out = {
        "rizaNo": riza_no,
        "kartRef": card_state.meta["ref"],
        "ekstreTuru": ekstre,
        "toplamLimit": tutar(card_state.limit, ekstre),
        "kullanilabilirLimit": tutar(available, ekstre),
        "donemIciHareketToplami": tutar_signed(net, ekstre),
        "kalanEkstreBorcu": tutar(remaining, ekstre, negative=True),
        "asgariOdemeTutari": tutar(st["asgariOdeme"] if st else D("0"), ekstre, negative=True),
        "kalanAsgariOdemeTutari": tutar(remaining_min, ekstre, negative=True),
        "hesapKesimTarihi": iso(st["hesapKesimTarihi"] if st else NO_STATEMENT),
        "sonrakiHesapKesimTarihi": iso(nxt),
        "sonOdemeTarihi": iso(st["sonOdemeTarihi"] if st else NO_STATEMENT),
        "sonrakiSonOdemeTarihi": iso(nxt + timedelta(days=_due_days())),
        "nakitCekimLimiti": tutar(cash, "TRY"),
        "kullanilabilirNakitCekimLimiti": tutar_signed(min(cash, available), "TRY"),
        "kalanToplamTaksitTutari": tutar(all_inst, ekstre, negative=True),
    }
    if st:
        out["ekstreBorcu"] = tutar(st["donemBorcu"], ekstre, negative=True)
    if future:
        out["donemTaksitTutarBilgisi"] = future
    return out


NO_STATEMENT = date(1900, 1, 1)  # spesifikasyon: henüz ekstre yoksa varsayılan tarih gelebilir


def _due_days() -> int:
    from . import params
    return params.STATEMENT_TO_DUE_DAYS


def q2(x: D) -> D:
    return x.quantize(D("0.01"))


def tutar_signed(x: D, ccy: str = "TRY") -> dict:
    """İşaretli tutar (eksi olabilir): kullanılabilir limit aşımı, dönem içi hareket toplamı."""
    return {"tutar": ("-" if x < 0 else "") + amt(abs(x)), "paraBirimi": ccy}


def tutar(x, ccy: str = "TRY", negative: bool = False) -> dict:
    """ÖHVPS tutar nesnesi {tutar, paraBirimi}; kart detay/ekstre alanlarında borç eksi (sıfır işaretsiz)."""
    return {"tutar": ("-" if negative and x else "") + amt(x), "paraBirimi": ccy}


def mask(desc: str) -> str:
    """Hassas kelimeleri maskeler (ÖHVPS: faiz, komisyon vb.). Biçim config.MASK_STYLE; gerçek biçim doğrulanmalı."""
    from .. import config

    def one(word: str) -> str:
        if word.upper() not in config.MASK_WORDS:
            return word
        return "*" * len(word) if config.MASK_STYLE == "tam" else "***" + word[3:]
    return re.sub(r"[A-Za-zÇĞİÖŞÜçğıöşü]+", lambda m: one(m.group(0)), desc)


def map_card_tx(mv: dict, islem_no: str | None = None) -> dict:
    """Tablo 25 hareketi. Alışverişte açıklama yalnız işyeri adı; işlem türü, üye işyeri, referans no alanı yoktur."""
    out = {
        "islemNo": islem_no or mv["islemNo"], "islemTutari": tutar(mv["islemTutari"], mv["islemParaBirimi"]),
        "islemTarihi": iso(mv["islemTarihi"]), "borcAlacak": mv["borcAlacak"],
        "islemAciklamasi": mask(mv["islemAciklama"]),
    }
    if mv["dovizBilgisi"]:
        fx = mv["dovizBilgisi"]
        out["orijinalIslemTutari"] = {"tutar": amt(fx["orijinalTutar"]), "paraBirimi": fx["orijinalParaBirimi"]}
    if mv["toplamTaksitSayisi"]:
        out["toplamTaksitTutari"] = tutar(mv["toplamTaksitTutari"], mv["islemParaBirimi"])
        out["toplamTaksitSayisi"] = mv["toplamTaksitSayisi"]
        out["taksitDonemi"] = mv["taksitDonemi"]
    if mv["mcc"]:
        out["saticiKategoriKodu"] = mv["mcc"]
    return out


PURCHASE_KINDS = {"ALISVERIS", "YURTDISI_ALISVERIS", "TAKSITLI_ALISVERIS"}


def _cut(y: int, m: int, day: int) -> date:
    y, m = y + (m - 1) // 12, (m - 1) % 12 + 1
    return date(y, m, min(day, calendar.monthrange(y, m)[1]))


def _shift(d: date, months: int, day: int) -> date:
    return _cut(d.year, d.month + months, day)


def is_provisional(mv: dict, last_cut: date | None, now: datetime) -> bool:
    from .. import config
    if mv["_kind"] not in PURCHASE_KINDS or (mv["taksitDonemi"] or 1) > 1:
        return False
    when = mv["islemTarihi"]
    return (now - timedelta(days=config.PROVISION_DAYS) < when <= now
            and (last_cut is None or when.date() > last_cut))


VOID_MERCHANTS = [("HILTON OTEL ON PROVIZYON", "7011"), ("SHELL AKARYAKIT ON ODEME", "5542"),
                  ("ENTERPRISE ARAC KIRALAMA", "7512")]


def _provisional_view(m: dict) -> dict:
    """Dövizli provizyonda TL tutarı kesinleşmede kurla değişir: 99'da `PROVISION_FX_DRIFT` kadar farklı gösterilir."""
    from .. import config
    if not m["dovizBilgisi"] or not config.PROVISION_FX_DRIFT:
        return m
    return {**m, "islemTutari": (m["islemTutari"] * D(str(1 + config.PROVISION_FX_DRIFT))).quantize(D("0.01"))}


def voided_provisions(card_state, now: datetime) -> list[dict]:
    """Hiç kesinleşmeyen (iptal edilen) provizyonlar: yalnız 99'da, `PROVISION_DAYS` boyunca görünür; dönem içine,
    ekstreye ve bakiyeye girmez. Gün ve kart başına ayrı rng: ana sentetik veri değişmez."""
    from .. import config
    out = []
    for back in range(config.PROVISION_DAYS + 1):
        d = now.date() - timedelta(days=back)
        prng = random.Random(f"{card_state.meta['ref']}:void:{d.isoformat()}")
        if prng.random() >= config.PROVISION_VOID_RATE:
            continue
        name, mcc = prng.choice(VOID_MERCHANTS)
        when = datetime.combine(d, time(prng.randint(8, 21), prng.randint(0, 59)), TR_TZ)
        if not (now - timedelta(days=config.PROVISION_DAYS) < when <= now):
            continue
        out.append({"islemNo": f"{d:%Y%m%d}{card_state.meta['last4']}V01", "islemTarihi": when,
                    "islemTutari": D(prng.randint(500, 3000)), "islemParaBirimi": "TRY", "_kind": "ALISVERIS",
                    "islemAciklama": name, "internet": False, "dovizBilgisi": None, "mcc": mcc,
                    "toplamTaksitTutari": None, "toplamTaksitSayisi": None, "taksitDonemi": None, "borcAlacak": "B",
                    "_voided": True})
    return out


# (işyeri, MCC, kesinleşme gecikmesi [gün], provizyon tutarı aralığı)
PREAUTH_MERCHANTS = [("OPET AKARYAKIT ISTASYONU", "5542", (1, 2), (500, 1500)),
                     ("DIVAN OTEL REZERVASYON", "7011", (3, 6), (3000, 8000)),
                     ("AVIS ARAC KIRALAMA", "7512", (3, 6), (2000, 6000))]
PREAUTH_LOOKBACK_DAYS = 7


def preauth_overlay(card_state, last_cut: date | None, now: datetime) -> tuple[list[dict], list[dict]]:
    """Kesin tutarı provizyondan düşük gelen ön provizyonlar → (99'da bekleyenler, dönem içine düşen kesin satırlar).

    Yalnız açık dönemde (son kesimden sonra) üretilir; kapanmış ekstreye ve bakiyeye girmez (sentetik sadeleştirme,
    ekstre tutarlarını bozmamak için). Gün ve kart başına ayrı rng: ana sentetik veri ve etiket dışa aktarımı değişmez.
    Numara: kesin satır provizyonla aynı `islemNo`'yu taşır; `PROVISION_SAME_ISLEMNO=0` ise 99'da `P` önekli gelir.
    """
    from .. import config
    pending, settled = [], []
    for back in range(PREAUTH_LOOKBACK_DAYS + 1):
        d = now.date() - timedelta(days=back)
        prng = random.Random(f"{card_state.meta['ref']}:preauth:{d.isoformat()}")
        if prng.random() >= config.PROVISION_PREAUTH_RATE:
            continue
        name, mcc, (lo_lag, hi_lag), (lo, hi) = prng.choice(PREAUTH_MERCHANTS)
        when = datetime.combine(d, time(prng.randint(8, 21), prng.randint(0, 59)), TR_TZ)
        if when > now or (last_cut is not None and d <= last_cut):
            continue
        hold = D(prng.randint(lo, hi))
        final = (hold * D(str(round(prng.uniform(0.5, 0.95), 2)))).quantize(D("0.01"))
        settle_at = when + timedelta(days=prng.randint(lo_lag, hi_lag))
        base = {"islemNo": f"{d:%Y%m%d}{card_state.meta['last4']}R01", "islemParaBirimi": "TRY",
                "_kind": "ALISVERIS", "islemAciklama": name, "internet": False, "dovizBilgisi": None, "mcc": mcc,
                "toplamTaksitTutari": None, "toplamTaksitSayisi": None, "taksitDonemi": None, "borcAlacak": "B",
                "_preauth": True}
        if settle_at <= now:
            settled.append({**base, "islemTarihi": settle_at, "islemTutari": final, "_hold": hold})
        else:
            pending.append({**base, "islemTarihi": when, "islemTutari": hold})
    return pending, settled


def card_period(card_state, donem: int, now: datetime) -> dict:
    """Kredi kartı `donemDegeri` görünümü (Tablo 25 zarfı + hareketler, sırasız).

    -k: k dönem önce kesilen ekstre · 0: dönem içi (kesinleşmiş) · 1…18: ileriki dönemlere yansıyacak taksitler
    (anlamı doğrulanmalı) · 99: provizyondaki alışverişler. İç durum: üreteç bugünü sonuna kadar üretir, `now`'dan
    sonraki hareketler gösterilmez (taksit satırları hariç: yansıyacağı tarihle gelir).
    """
    from .. import config, errors
    day = card_state.meta["statement_day"]
    today = now.date()
    sts = [st for st in card_state.statements if st["hesapKesimTarihi"] <= today]
    last_cut = sts[-1]["hesapKesimTarihi"] if sts else None
    base = last_cut or _shift(today, 0 if _cut(today.year, today.month, day) < today else -1, day)
    future = [_shift(base, j, day) for j in range(0, 20)]  # future[0] = son kesim, future[j] = j. sonraki kesim
    env = {"kartRef": card_state.meta["ref"], "donemDegeri": donem, "ekstreTuru": "TRY"}
    moves = card_state.movements
    inst = lambda ms: sum((m["islemTutari"] for m in ms if m["toplamTaksitSayisi"]), D("0"))  # noqa: E731

    if donem < 0:
        k = -donem
        if k > len(sts):
            raise errors.statement_not_created()
        st = sts[-k]
        end = st["hesapKesimTarihi"]
        start = (sts[-k - 1]["hesapKesimTarihi"] if k < len(sts) else _shift(end, -1, day)) + timedelta(days=1)
        items = [m for m in moves if start <= m["islemTarihi"].date() <= end]
        env.update(donemBaslangicTarihi=iso(start), donemBitisTarihi=iso(end),
                   ekstreBorcu=tutar(st["donemBorcu"], negative=True),
                   asgariOdemeTutari=tutar(st["asgariOdeme"], negative=True),
                   hesapKesimTarihi=iso(end), sonOdemeTarihi=iso(st["sonOdemeTarihi"]))
    elif donem in (0, 99):
        start, end = base + timedelta(days=1), future[1]
        current = [m for m in moves if m["islemTarihi"].date() >= start
                   and (m["islemTarihi"] <= now or (m["taksitDonemi"] or 1) > 1)]
        prov = {id(m) for m in current if is_provisional(m, last_cut, now)}
        items = [m for m in current if (id(m) in prov) == (donem == 99)]
        held, settled = preauth_overlay(card_state, last_cut, now)
        if donem == 99:
            items = [_provisional_view(m) for m in items] + voided_provisions(card_state, now) + held
        else:
            items = items + settled
        env.update(donemBaslangicTarihi=iso(start), donemBitisTarihi=iso(end))
    else:
        start, end = future[donem] + timedelta(days=1), future[donem + 1]
        items = []
        for p in card_state.plans:
            k = p.billed + 1 + donem
            if k <= p.n:
                when = datetime.combine(start, time(0, 5), TR_TZ)
                items.append({"islemNo": f"{p.purchase_date:%Y%m%d}{card_state.meta['last4']}T{k:02d}",
                              "islemTarihi": when, "islemTutari": p.per, "islemParaBirimi": "TRY",
                              "_kind": "TAKSITLI_ALISVERIS", "islemAciklama": p.merchant, "dovizBilgisi": None,
                              "mcc": p.mcc, "toplamTaksitTutari": p.total, "toplamTaksitSayisi": p.n,
                              "taksitDonemi": k, "borcAlacak": "B"})
        env.update(donemBaslangicTarihi=iso(start), donemBitisTarihi=iso(end))
    if inst(items):
        env["donemTaksitTutari"] = tutar(inst(items), negative=True)
    return {"env": env, "items": items, "provisional": donem == 99 and not config.PROVISION_SAME_ISLEMNO}