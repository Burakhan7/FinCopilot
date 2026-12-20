"""Mock üretecinin bildiği gerçek kategorilerle etiketli işlem CSV'si üretir (ai-service eğitim verisi, K7).

Etiket (`label`) ve şablon grubu (`group`) üretecin iç alanlarından gelir (engine.py `_label`, `_group`);
API yanıtları değişmez. Aynı bitiş günleri → aynı CSV (üreteç deterministik).

    cd mock-hhs
    .venv\\Scripts\\activate
    python scripts/export_labels.py                       # → ../ai-service/data/labels_synthetic.csv
    python scripts/export_labels.py --ends 2026-12-01 2026-06-01 --out labels.csv
    python scripts/export_labels.py --mcc --out labels_mcc.csv  # + kart MCC'si (RuleEval MCC karşılaştırması)

Eğitim dosyasında banka kartı harcamasının açıklaması çıplak işyeri adıdır (.NET modele ayrıştırılmış adı gönderir);
banka metniyle gelen satırlar (Marmara, `pos_text`) ayrıca `labels_bankformat.csv`'ye (çıktının yanına) banka metniyle
yazılır: ayrıştırıcı ve kurallar için değerlendirme dosyası, eğitimde kullanılmaz. Senaryo kullanıcıları
(`scenario`, ör. iade senaryosu) eğitim dosyasına girmez; iade satırları `labels_refunds.csv`'ye (etiket: eşleşen iadede
orijinal alışverişin kategorisi, alışverişi olmayanda `iade`). Yoğun banka kartı senaryosunun alışverişleri
`labels_debit_dense.csv`'ye (İP4-3d-9b baraj kalibrasyonu, RuleEval `--calibrate-threshold`): kullanıcı (persona +
bitiş günü), tarih, banka metni, gerçek kategori; `mcc` yalnız backend'in 09'dan görebildiği satırlarda (banka kartı
dönemi 0/-1 ve 09 eşleşmesi var), `window` = 1 bu dönemlerde.

Sütunlar: persona, kind (account/card), description, counterparty, islTur, islAmc, direction, kanal, amount,
label, group (`--mcc` ile sonuna `mcc`: kart hareketinin satıcı kategori kodu; eğitim verisi varsayılan biçimde kalır). Kartta islTur = üretecin iç hareket türü (`_kind`; ÖHVPS kart hareketinde işlem türü alanı yok), kanal boş; banka kartı harcaması hesap hareketi olarak gelir
(UYE_ISYERI_ISLEMLERI, ÖHVPS'deki gibi).
"""
from __future__ import annotations

import argparse
import csv
import sys
from datetime import date, timedelta
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))

from app.generator.merchants import mcc_for  # noqa: E402
from app.generator.personas import PERSONAS  # noqa: E402
from app.generator.store import amt, simulate  # noqa: E402

COLUMNS = ["persona", "kind", "description", "counterparty", "islTur", "islAmc", "direction", "kanal", "amount",
           "label", "group"]
DEFAULT_ENDS = ["2026-12-01", "2026-06-01"]
DEFAULT_OUT = ROOT.parent / "ai-service" / "data" / "labels_synthetic.csv"


def rows_for(tckn: str, end: date):
    sim = simulate(tckn, end)
    persona = PERSONAS[tckn]["name"]
    for acc in sim.accounts.values():
        for tx in acc.txs:
            yield {
                "persona": persona, "kind": "account", "description": tx["_plain"], "_bank": tx["islAcklm"],
                "counterparty": tx["karsiUnvan"] or "", "islTur": tx["islTur"], "islAmc": tx["islAmc"] or "",
                "direction": tx["brcAlc"], "kanal": tx["kanal"], "amount": amt(tx["islTtr"]),
                "label": tx["_label"], "group": tx["_group"], "mcc": "",
            }
    for card in sim.cards.values():
        for mv in card.movements:
            if (mv["taksitDonemi"] or 1) > 1:
                continue  # sonraki taksit satırları aynı alışverişin tekrarı
            yield {
                "persona": persona, "kind": "card", "description": mv["islemAciklama"],
                "counterparty": "", "islTur": mv["_kind"], "islAmc": "", "direction": mv["borcAlacak"],
                "kanal": "", "amount": amt(mv["toplamTaksitTutari"] or mv["islemTutari"]), "label": mv["_label"],
                "group": mv["_group"], "mcc": mv["mcc"] or "",
            }


DENSE_COLUMNS = ["user", "date", "hhsKod", "description", "plain", "amount", "label", "window", "mcc", "mcc_true"]


def dense_rows(tckn: str, end: date):
    """Yoğun banka kartı senaryosu: hesaptaki her banka kartı alışverişi; MCC, backend'in 09'dan görebildiği kadar."""
    sim = simulate(tckn, end)
    window_start = (end.replace(day=1) - timedelta(days=1)).replace(day=1)  # donemDegeri -1'in ilk günü
    linked = {id(m["_hesap"]): m for moves in sim.debit_movements.values() for m in moves if m["_hesap"] is not None}
    for acc in sim.accounts.values():
        for tx in acc.txs:
            if tx["islTur"] != "UYE_ISYERI_ISLEMLERI" or tx["brcAlc"] != "B":
                continue
            move = linked.get(id(tx))
            day = tx["islGrckZaman"].date()
            window = window_start <= day <= end
            yield {
                "user": f"{tckn}:{end.isoformat()}", "date": day.isoformat(), "hhsKod": acc.meta["bank"],
                "description": tx["islAcklm"], "plain": tx["_plain"], "amount": amt(tx["islTtr"]), "label": tx["_label"],
                "window": "1" if window else "0", "mcc": move["mcc"] if window and move else "",
                "mcc_true": mcc_for(tx["_group"], tx["_label"]),
            }


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--ends", nargs="+", default=DEFAULT_ENDS, help="simülasyon bitiş günleri (YYYY-AA-GG)")
    ap.add_argument("--out", type=Path, default=DEFAULT_OUT)
    ap.add_argument("--mcc", action="store_true", help="kart MCC sütununu ekle")
    args = ap.parse_args(argv)

    main_personas = [t for t, p in PERSONAS.items() if not p.get("scenario")]
    rows = [r for end in args.ends for tckn in main_personas for r in rows_for(tckn, date.fromisoformat(end))]
    missing = [r for r in rows if not r["label"]]
    if missing:
        print(f"Etiketsiz {len(missing)} hareket var, örnek: {missing[0]}", file=sys.stderr)
        return 1

    args.out.parent.mkdir(parents=True, exist_ok=True)
    with args.out.open("w", encoding="utf-8", newline="") as f:
        w = csv.DictWriter(f, fieldnames=COLUMNS + (["mcc"] if args.mcc else []), lineterminator="\n",
                           extrasaction="ignore")
        w.writeheader()
        w.writerows(rows)
    bank = [{**r, "description": r["_bank"]} for r in rows if r.get("_bank", r["description"]) != r["description"]]
    bank_out = args.out.with_name("labels_bankformat.csv")
    with bank_out.open("w", encoding="utf-8", newline="") as f:
        w = csv.DictWriter(f, fieldnames=COLUMNS + (["mcc"] if args.mcc else []), lineterminator="\n",
                           extrasaction="ignore")
        w.writeheader()
        w.writerows(bank)
    print(f"banka metinli {len(bank)} satır: {bank_out}")
    refunds = [r for end in args.ends for t, p in PERSONAS.items() if p.get("scenario")
               for r in rows_for(t, date.fromisoformat(end)) if r["kind"] == "card" and r["islTur"] == "IADE"]
    refund_out = args.out.with_name("labels_refunds.csv")
    with refund_out.open("w", encoding="utf-8", newline="") as f:
        w = csv.DictWriter(f, fieldnames=COLUMNS + (["mcc"] if args.mcc else []), lineterminator="\n",
                           extrasaction="ignore")
        w.writeheader()
        w.writerows(refunds)
    print(f"iade {len(refunds)} satır: {refund_out}")
    dense = [r for end in args.ends for t, p in PERSONAS.items() if p.get("scenario") == "yogun-banka-karti"
             for r in dense_rows(t, date.fromisoformat(end))]
    dense_out = args.out.with_name("labels_debit_dense.csv")
    with dense_out.open("w", encoding="utf-8", newline="") as f:
        w = csv.DictWriter(f, fieldnames=DENSE_COLUMNS, lineterminator="\n")
        w.writeheader()
        w.writerows(dense)
    print(f"yoğun banka kartı {len(dense)} satır ({sum(r['mcc'] != '' for r in dense)} MCC'li): {dense_out}")
    labels = sorted({r["label"] for r in rows})
    print(f"{len(rows)} satır, {len(labels)} kategori, {len({r['group'] for r in rows})} grup: {args.out}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
