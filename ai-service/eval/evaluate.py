"""Modelin genelleme ölçümü (K7).

1. Sentetik veri, şablon grubuna göre 5 katlı çapraz doğrulama (GroupKFold): her satır, kendi şablonunu hiç
   görmemiş bir modelle tahmin edilir (katlar dışı tahmin). Şablon sayısı az olduğu için tek bölme yanıltıcı oynar.
2. Elle yazılmış set (data/holdout_manual.csv): bütün sentetik veriyle eğitilen model, şablon dışı açıklamalarda.
   Etiketi kontrol edilmiş (checked=evet) satırlar ayrıca raporlanır.

Her ikisinde: yalnız ML (eşiksiz) macro-F1 ve doğruluk; eşik tablosu (kapsama = ML'in karar verdiği pay, o paydaki
doğruluk); ML → none kaskadı (eşik altı `diger`/`diger-gelir`). `--llm` ile eşik altı kalemler gerçekten Gemini'ye
gider (AI_LLM_ENABLED=true ve GEMINI_API_KEY gerekir) ve ML → LLM → none kaskadı da raporlanır.
Kural aşamaları (.NET) dahil bütün kaskadın ölçümü İP4-7'dedir.

    cd ai-service
    python -m eval.evaluate                      # → eval/report.md, eval/confusion_*.csv
"""
from __future__ import annotations

import argparse
import csv
import os
from collections import Counter
from pathlib import Path

from sklearn.metrics import accuracy_score, classification_report, confusion_matrix, f1_score
from sklearn.model_selection import GroupKFold

from app import llm_fallback
from app.categories import fallback_for
from app.config import Settings
from app.features import to_record
from train import dataset
from train.train import train

HERE = Path(__file__).resolve().parent
THRESHOLDS = [0.3, 0.4, 0.5, 0.6, 0.7, 0.8, 0.9]


def predict(pipeline, rows):
    proba = pipeline.predict_proba([to_record(i) for i in dataset.items(rows)])
    classes = list(pipeline.classes_)
    return [(classes[j], float(proba[k, j])) for k, j in enumerate(proba.argmax(axis=1))]


def macro_f1(y_true, y_pred) -> float:
    return f1_score(y_true, y_pred, labels=sorted(set(y_true)), average="macro", zero_division=0)


def section(title, rows, preds, threshold, llm=None) -> list[str]:
    y = dataset.labels(rows)
    ml = [p for p, _ in preds]
    lines = [f"## {title}", "", f"{len(rows)} satır, {len(set(y))} kategori.", ""]
    lines += ["| Aşama | Doğruluk | Macro-F1 |", "|---|---|---|",
              f"| Yalnız ML (eşiksiz) | {accuracy_score(y, ml):.3f} | {macro_f1(y, ml):.3f} |"]
    cascade = [p if c >= threshold else fallback_for(r["direction"]) for (p, c), r in zip(preds, rows)]
    lines.append(f"| ML → none (eşik {threshold:.2f}) | {accuracy_score(y, cascade):.3f} | {macro_f1(y, cascade):.3f} |")
    if llm is not None:
        low = [dict(it, id=str(k)) for k, (it, (_, c)) in enumerate(zip(dataset.items(rows), preds)) if c < threshold]
        res = llm.classify(low)
        with_llm = [p if c >= threshold else (res[str(k)].category if str(k) in res else fallback_for(r["direction"]))
                    for k, ((p, c), r) in enumerate(zip(preds, rows))]
        lines.append(f"| ML → LLM → none | {accuracy_score(y, with_llm):.3f} | {macro_f1(y, with_llm):.3f} |")
        lines.append(f"\nLLM'e giden: {len(low)}, yanıt alınan: {len(res)}.")
    lines += ["", "| Eşik | Kapsama | Kapsanan doğruluk |", "|---|---|---|"]
    for t in THRESHOLDS:
        covered = [(p, yt) for (p, c), yt in zip(preds, y) if c >= t]
        acc = sum(p == yt for p, yt in covered) / len(covered) if covered else 0
        lines.append(f"| {t:.1f} | {len(covered) / len(y):.1%} | {acc:.3f} |")
    errors = Counter((yt, p) for yt, p in zip(y, ml) if yt != p).most_common(10)
    if errors:
        lines += ["", "En sık karışanlar (gerçek → tahmin):", ""]
        lines += [f"- {a} → {b}: {n}" for (a, b), n in errors]
    lines += ["", "<details><summary>Sınıf bazında (yalnız ML)</summary>", "", "```",
              classification_report(y, ml, labels=sorted(set(y)), zero_division=0), "```", "</details>", ""]
    return lines


def write_confusion(path: Path, rows, preds):
    y = dataset.labels(rows)
    ml = [p for p, _ in preds]
    labels = sorted(set(y) | set(ml))
    m = confusion_matrix(y, ml, labels=labels)
    with path.open("w", encoding="utf-8", newline="") as f:
        w = csv.writer(f, lineterminator="\n")
        w.writerow(["gercek\\tahmin", *labels])
        for label, row in zip(labels, m):
            w.writerow([label, *row])


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description="Kategorizasyon modelini değerlendirir.")
    ap.add_argument("--c", type=float, default=4.0)
    ap.add_argument("--threshold", type=float, default=float(os.environ.get("AI_ML_THRESHOLD", "0.60")))
    ap.add_argument("--folds", type=int, default=5)
    ap.add_argument("--llm", action="store_true", help="eşik altını gerçekten Gemini'ye gönder")
    ap.add_argument("--out", type=Path, default=HERE / "report.md")
    args = ap.parse_args(argv)

    llm = None
    if args.llm:
        llm = llm_fallback.build(Settings.from_env({**os.environ, "AI_SERVICE_KEY": "eval"}))
        if not llm.enabled:
            print("LLM kapalı (AI_LLM_ENABLED / GEMINI_API_KEY); --llm yok sayıldı.")
            llm = None

    synthetic = dataset.load(dataset.SYNTHETIC)
    groups = [r["group"] for r in synthetic]
    preds: list = [None] * len(synthetic)
    unseen: set[str] = set()
    for train_idx, test_idx in GroupKFold(n_splits=args.folds).split(synthetic, groups=groups):
        tr = [synthetic[i] for i in train_idx]
        te = [synthetic[i] for i in test_idx]
        unseen |= {r["label"] for r in te} - {r["label"] for r in tr}
        for i, p in zip(test_idx, predict(train(tr, args.c), te)):
            preds[i] = p

    report = ["# Kategorizasyon modeli değerlendirmesi", "",
              f"Model: TF-IDF (karakter 2–5 + kelime 1–2) + yapısal alanlar → LogisticRegression (C={args.c}). "
              f"Eşik {args.threshold:.2f}. Veri: `{dataset.SYNTHETIC.name}` sha256 `{dataset.sha256(dataset.SYNTHETIC)[:12]}`.", ""]

    report += section(f"1. Sentetik, şablon bazlı {args.folds} katlı çapraz doğrulama ({len(set(groups))} şablon; "
                      "her tahmin, o şablonu görmemiş modelden)", synthetic, preds, args.threshold, llm)
    if unseen:
        report += ["Not: şu kategoriler bazı katlarda eğitim tarafında hiç yoktu (bütün örnekleri tek şablondan), "
                   f"ML o katta bunları bilemez: {', '.join(sorted(unseen))}.", ""]
    write_confusion(HERE / "confusion_synthetic.csv", synthetic, preds)

    if dataset.HOLDOUT.exists():
        manual = dataset.load(dataset.HOLDOUT)
        full = train(synthetic, args.c)
        preds = predict(full, manual)
        report += section("2. Elle yazılmış set (bütün sentetik veriyle eğitilmiş model)", manual, preds,
                          args.threshold, llm)
        checked = [(r, p) for r, p in zip(manual, preds) if r.get("checked", "").strip().lower() == "evet"]
        if checked:
            report += section("2b. Elle set, etiketi kontrol edilmiş satırlar", [r for r, _ in checked],
                              [p for _, p in checked], args.threshold)
        else:
            report += ["Elle setin etiketleri henüz kontrol edilmedi (checked=evet satır yok).", ""]
        write_confusion(HERE / "confusion_manual.csv", manual, preds)

    args.out.write_text("\n".join(report), encoding="utf-8")
    print(f"Rapor: {args.out}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
