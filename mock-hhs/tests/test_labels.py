"""Etiket dışa aktarımı (ai-service eğitim verisi): her hareket etiketli, etiketler API'ye sızmaz."""
from datetime import date

from app.generator.personas import PERSONAS
from app.generator.store import map_card_tx, map_tx, simulate
from scripts.export_labels import COLUMNS, rows_for

END = date(2026, 12, 1)

# Backend CategoryCatalog slug'ları (api/src/FinCopilot.Domain/Enrichment/CategoryCatalog.cs)
K1 = {
    "market", "yeme-icme", "akaryakit", "ulasim", "giyim", "elektronik", "saglik-kozmetik", "eglence", "ev-yasam",
    "seyahat", "abonelik", "fatura", "kira", "aidat", "egitim", "vergi-sgk", "banka-masrafi", "kredi-karti-odemesi",
    "nakit-cekim", "transfer-giden", "diger", "elektrik", "dogalgaz", "su", "telefon-internet", "maas",
    "burs-harclik", "serbest-gelir", "transfer-gelen", "iade", "diger-gelir", "kendi-hesaplari-arasi",
}


def test_every_movement_has_k1_label_and_group():
    for tckn in PERSONAS:
        sim = simulate(tckn, END)
        moves = [t for a in sim.accounts.values() for t in a.txs] + [m for c in sim.cards.values() for m in c.movements]
        assert moves
        assert all(m["_label"] in K1 for m in moves)
        assert all(m["_group"] for m in moves)


def keys(obj):
    if isinstance(obj, dict):
        for k, v in obj.items():
            yield k
            yield from keys(v)


def test_labels_do_not_leak_into_api():
    sim = simulate("10000000382", END)
    out = [map_tx(t, True) for a in sim.accounts.values() for t in a.txs]
    out += [map_card_tx(m) for c in sim.cards.values() for m in c.movements]
    assert not any(k.startswith("_") for o in out for k in keys(o))


def test_export_rows_match_known_cases():
    rows = list(rows_for("10000000214", END))
    assert set(rows[0]) == set(COLUMNS) | {"mcc", "_bank"}  # mcc yalnız --mcc ile; _bank → labels_bankformat.csv
    cards = [r for r in rows if r["kind"] == "card" and r["islTur"] == "ALISVERIS"]
    assert cards and all(len(r["mcc"]) == 4 for r in cards)
    by_desc = {}
    for r in rows:
        by_desc.setdefault((r["kind"], r["islTur"], r["direction"]), set()).add(r["label"])
    assert by_desc[("account", "KK_ODEMESI", "B")] == {"kredi-karti-odemesi"}
    assert by_desc[("card", "ODEME", "A")] == {"kredi-karti-odemesi"}
    # Banka kartı harcaması hesap hareketi olarak gelir, etiketi harcama kategorisidir.
    debit = [r for r in rows if r["islTur"] == "UYE_ISYERI_ISLEMLERI"]
    assert debit and all(r["kind"] == "account" and r["label"] in K1 - {"kredi-karti-odemesi"} for r in debit)
    own = [r for r in rows if "HESAPLARIM ARASI" in r["description"]]
    assert own and {r["label"] for r in own} == {"kendi-hesaplari-arasi"}


def test_person_rent_purpose_code_is_mostly_set_and_otherwise_99():
    """Kişiye kira (Zeynep → SELIN AKSOY): islAmc çoğunlukla 01, kalanında 99 + açıklamada amaç sözcüğü."""
    zeynep = next(t for t, p in PERSONAS.items() if any(f.get("to") == "SELIN AKSOY" for f in p["fixed"]))
    sim = simulate(zeynep, END)
    rent = [t for a in sim.accounts.values() for t in a.txs if t["karsiUnvan"] == "SELIN AKSOY"]
    codes = [t["islAmc"] for t in rent]
    assert set(codes) == {"01", "99"}
    assert 0.5 <= codes.count("01") / len(codes) <= 0.9
    assert all(t["islAcklm"].endswith("- kira") for t in rent)


def test_training_export_uses_plain_merchant_and_bank_text_only_in_its_own_rows():
    """Eğitim satırında banka kartı harcaması çıplak işyeri adıyla (.NET modele ayrıştırılmış adı gönderir);
    banka metni yalnız `_bank` alanında (labels_bankformat.csv)."""
    rows = [r for t in PERSONAS for r in rows_for(t, END)]
    debit = [r for r in rows if r["islTur"] == "UYE_ISYERI_ISLEMLERI"]
    assert debit and not any("POS ALIŞVERİŞ" in r["description"] for r in rows)
    bank = [r for r in debit if r["_bank"] != r["description"]]
    assert bank and all(f"İŞYERİ : {r['description']} MUTABAKAT : " in r["_bank"] for r in bank)
    assert all(r["_bank"] == r["description"] for r in rows if r["kind"] == "account" and r not in bank)


def test_every_account_movement_has_a_valid_purpose_code():
    """islAmc ÖHVPS'te zorunlu: her hesap hareketinde geçerli bir kod (docs/ohvps-hesap-bilgisi-referans.md)."""
    valid = {f"{i:02d}" for i in range(1, 23)} | {"99"}
    for tckn in PERSONAS:
        txs = [t for a in simulate(tckn, END).accounts.values() for t in a.txs]
        assert txs and all(t["islAmc"] in valid for t in txs)
        assert all(map_tx(t, True)["islTml"]["islAmc"] == t["islAmc"] for t in txs)
