"""Kategorizasyonun değerlendirmesi (K7). Hedef: tam kaskadda (kurallar + ML + LLM) doğruluk ≥ 0,90.

Setler:
1. Sentetik (Mock üreteci): şablon grubuna göre 5 katlı çapraz doğrulama (GroupKFold). Her satır, kendi şablonunu
   hiç görmemiş bir modelle tahmin edilir; çoğaltma verisi (train/augment.py) her katta eğitime eklenir.
2. Elle set (data/holdout_manual.csv): bütün eğitim verisiyle eğitilmiş model. Eğitime hiç girmez.
   Etiketi kontrol edilmiş (checked=evet) satırlar ayrıca raporlanır.

Skorlar (ayrı ayrı):
- Yalnız ML: eşiksiz ve eşikli (eşik altı → diger / diger-gelir).
- Kurallar + ML: önce gerçek .NET kural aşamaları (api/tools/FinCopilot.RuleEval: kendi hesapları arası, islAmc,
  islTur, işyeri eşleştirme), karar veremedikleri ML'e, eşik altı → diger / diger-gelir.
- Kurallar + ML + LLM: `--llm` ile eşik altı kalemler gerçekten Gemini'ye gider (AI_LLM_ENABLED=true, GEMINI_API_KEY).

Kural aracı için .NET SDK gerekir (`dotnet run`); yoksa ya da `--no-rules` verilirse kural skorları atlanır.

    cd ai-service
    python -m eval.evaluate                      # → eval/report.md, eval/confusion_*.csv
    python -m eval.evaluate --llm
"""
from __future__ import annotations

import argparse
import csv
import os
import shutil
import subprocess
import tempfile
from collections import Counter
from pathlib import Path

from sklearn.metrics import accuracy_score, classification_report, confusion_matrix, f1_score
from sklearn.model_selection import GroupKFold

from app import llm_fallback
from app.categories import fallback_for
from app.config import Settings
from app.features import text_of, to_record
from app.normalizer import normalize
from train import augment, dataset
from train.train import train

HERE = Path(__file__).resolve().parent
RULE_TOOL = dataset.ROOT.parent / "api" / "tools" / "FinCopilot.RuleEval" / "FinCopilot.RuleEval.csproj"
THRESHOLDS = [0.3, 0.4, 0.5, 0.6, 0.7, 0.8, 0.9]
TARGET = 0.90


# ---------------------------------------------------------------- aşamalar
def predict(pipeline, rows):
    proba = pipeline.predict_proba([to_record(i) for i in dataset.items(rows)])
    classes = list(pipeline.classes_)
    return [(classes[j], float(proba[k, j])) for k, j in enumerate(proba.argmax(axis=1))]


def run_rules(rows: list[dict]) -> list[str | None] | None:
    """Her satır için kuralın kategorisi (karar yoksa None). Araç çalışmazsa None."""
    if shutil.which("dotnet") is None or not RULE_TOOL.exists():
        print("Kural aracı çalıştırılamıyor (dotnet ya da api/tools yok); kural skorları atlanıyor.")
        return None
    with tempfile.TemporaryDirectory() as tmp:
        src, dst = Path(tmp) / "in.csv", Path(tmp) / "out.csv"
        with src.open("w", encoding="utf-8", newline="") as f:
            w = csv.writer(f, lineterminator="\n")
            w.writerow(["id", "kind", "description", "counterparty", "islTur", "islAmc", "direction", "owner"])
            for i, r in enumerate(rows):
                w.writerow([i, r["kind"], r["description"], r["counterparty"], r["islTur"], r["islAmc"],
                            r["direction"], r.get("persona", "")])
        proc = subprocess.run(["dotnet", "run", "--project", str(RULE_TOOL), "-c", "Release", "--", str(src), str(dst)],
                              capture_output=True, text=True, encoding="utf-8", errors="replace")
        if proc.returncode != 0:
            print(f"Kural aracı hata verdi ({proc.returncode}); kural skorları atlanıyor.\n{proc.stdout[-2000:]}"
                  f"{proc.stderr[-2000:]}")
            return None
        with dst.open(encoding="utf-8", newline="") as f:
            out = {int(r["id"]): (r["rule_category"] or None) for r in csv.DictReader(f)}
    return [out[i] for i in range(len(rows))]


def cascade(rows, preds, threshold, rules=None, llm_results=None) -> list[str]:
    out = []
    for k, ((p, c), r) in enumerate(zip(preds, rows)):
        if rules is not None and rules[k] is not None:
            out.append(rules[k])
        elif c >= threshold:
            out.append(p)
        elif llm_results is not None and str(k) in llm_results:
            out.append(llm_results[str(k)].category)
        else:
            out.append(fallback_for(r["direction"]))
    return out


def ask_llm(llm, rows, preds, threshold, rules) -> dict:
    items = dataset.items(rows)
    low = [dict(items[k], id=str(k)) for k, (_, c) in enumerate(preds)
           if c < threshold and (rules is None or rules[k] is None)]
    return llm.classify(low) if low else {}


# ---------------------------------------------------------------- rapor
def macro_f1(y_true, y_pred) -> float:
    return f1_score(y_true, y_pred, labels=sorted(set(y_true)), average="macro", zero_division=0)


def score_row(name, y, pred) -> str:
    return f"| {name} | {accuracy_score(y, pred):.3f} | {macro_f1(y, pred):.3f} |"


def section(title, rows, preds, threshold, rules, llm) -> list[str]:
    y = dataset.labels(rows)
    ml = [p for p, _ in preds]
    lines = [f"## {title}", "", f"{len(rows)} satır, {len(set(y))} kategori.", "",
             "| Skor | Doğruluk | Macro-F1 |", "|---|---|---|",
             score_row("Yalnız ML (eşiksiz)", y, ml),
             score_row(f"Yalnız ML (eşik {threshold:.2f}, altı → diğer)", y, cascade(rows, preds, threshold))]
    if rules is not None:
        lines.append(score_row(f"**Kurallar + ML** (eşik {threshold:.2f})", y, cascade(rows, preds, threshold, rules)))
        lines.append(score_row("Kurallar + ML (eşiksiz)", y, cascade(rows, preds, 0.0, rules)))
    llm_results = None
    if llm is not None:
        llm_results = ask_llm(llm, rows, preds, threshold, rules)
        lines.append(score_row(f"**Kurallar + ML + LLM** (eşik {threshold:.2f})", y,
                               cascade(rows, preds, threshold, rules, llm_results)))
    else:
        lines.append("| Kurallar + ML + LLM | – | – |")
    lines.append("")
    if llm is None:
        lines += ["LLM skoru için: `AI_LLM_ENABLED=true`, `GEMINI_API_KEY` ve `python -m eval.evaluate --llm`.", ""]
    else:
        st = getattr(llm, "last_stats", {})
        lines += [f"LLM: gönderilen {st.get('sent', '?')}, yanıt alınan {st.get('answered', len(llm_results))}, "
                  f"hata nedeniyle yanıtsız {st.get('failed', '?')}, kişi/kimlik nedeniyle gönderilmeyen "
                  f"{st.get('ineligible', '?')}.", ""]
        if st.get("failed"):
            lines += ["**Uyarı: bazı LLM çağrıları başarısız oldu; bu LLM skoru eksik ölçümdür.**", ""]

    if rules is not None:
        decided = [k for k, r in enumerate(rules) if r is not None]
        correct = sum(rules[k] == y[k] for k in decided)
        lines += [f"Kurallar {len(decided)} satıra ({len(decided) / len(rows):.1%}) karar verdi, "
                  f"doğruluğu {correct / max(1, len(decided)):.3f}. Kalan {len(rows) - len(decided)} satır ML'e gitti.", ""]
    rest = [k for k in range(len(rows)) if rules is None or rules[k] is None]
    lines += ["Eşik tablosu (ML'e giden satırlarda kapsama ve doğruluk; son sütun kurallar + ML kaskadı):", "",
              "| Eşik | ML kapsama | ML kapsanan doğruluk | Kaskad doğruluk |", "|---|---|---|---|"]
    for t in THRESHOLDS:
        covered = [k for k in rest if preds[k][1] >= t]
        acc = sum(preds[k][0] == y[k] for k in covered) / len(covered) if covered else 0
        full = accuracy_score(y, cascade(rows, preds, t, rules))
        lines.append(f"| {t:.1f} | {len(covered) / max(1, len(rest)):.1%} | {acc:.3f} | {full:.3f} |")

    final = cascade(rows, preds, threshold, rules, llm_results)
    errors = Counter((yt, p) for yt, p in zip(y, final) if yt != p).most_common(12)
    if errors:
        lines += ["", "En sık hatalar, son kaskad (gerçek → tahmin):", ""]
        lines += [f"- {a} → {b}: {n}" for (a, b), n in errors]
    lines += ["", "<details><summary>Sınıf bazında (son kaskad)</summary>", "", "```",
              classification_report(y, final, labels=sorted(set(y)), zero_division=0), "```", "</details>", ""]
    return lines


def write_confusion(path: Path, y, pred):
    labels = sorted(set(y) | set(pred))
    m = confusion_matrix(y, pred, labels=labels)
    with path.open("w", encoding="utf-8", newline="") as f:
        w = csv.writer(f, lineterminator="\n")
        w.writerow(["gercek\\tahmin", *labels])
        for label, row in zip(labels, m):
            w.writerow([label, *row])


def overlap_note(training: list[dict], manual: list[dict]) -> list[str]:
    """Birebir kesişim 0 olmalı (testle denetlenir); ilk sözcük ortaklığı yalnızca bilgi için."""
    train_texts = {text_of(r["description"], None) for r in training}
    exact = sum(text_of(r["description"], None) in train_texts for r in manual)
    first = {t.split()[0] for t in train_texts if t}
    shared = sum((normalize(r["description"]).split() or [""])[0] in first for r in manual)
    return [f"Eğitim–elle set kesişimi: normalize açıklama birebir {exact}; ilk sözcüğü eğitimde geçen "
            f"{shared}/{len(manual)} (marka ya da sektör sözcüğü olabilir, bilgi amaçlı).", ""]


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description="Kategorizasyonu değerlendirir.")
    ap.add_argument("--c", type=float, default=4.0)
    ap.add_argument("--threshold", type=float, default=float(os.environ.get("AI_ML_THRESHOLD", "0.60")))
    ap.add_argument("--folds", type=int, default=5)
    ap.add_argument("--llm", action="store_true", help="eşik altını gerçekten Gemini'ye gönder")
    ap.add_argument("--no-rules", action="store_true", help=".NET kural aracını çalıştırma")
    ap.add_argument("--out", type=Path, default=HERE / "report.md")
    args = ap.parse_args(argv)

    llm = None
    if args.llm:
        # Değerlendirmede geçici hatalara uzun bekleme: ölçüm yarım kalmasın.
        llm = llm_fallback.build(Settings.from_env({**os.environ, "AI_SERVICE_KEY": "eval"}),
                                 retry_waits=(10, 20, 40, 60, 60))
        if not llm.enabled:
            print("LLM kapalı (AI_LLM_ENABLED / GEMINI_API_KEY); --llm yok sayıldı.")
            llm = None

    synthetic = dataset.load(dataset.SYNTHETIC)
    extra = augment.build()
    training = synthetic + extra
    groups = [r["group"] for r in synthetic]

    preds: list = [None] * len(synthetic)
    for train_idx, test_idx in GroupKFold(n_splits=args.folds).split(synthetic, groups=groups):
        model = train([synthetic[i] for i in train_idx] + extra, args.c)
        for i, p in zip(test_idx, predict(model, [synthetic[i] for i in test_idx])):
            preds[i] = p

    names = "var" if augment.NAMES.exists() else "yok (python -m train.generate_names ile üretilir)"
    report = ["# Kategorizasyon değerlendirmesi", "",
              f"Hedef: tam kaskadda doğruluk ≥ {TARGET:.2f}. Model: TF-IDF (karakter 2–5 + kelime 1–2) + yapısal alanlar "
              f"→ LogisticRegression (C={args.c}). ML eşiği {args.threshold:.2f}.", "",
              f"Eğitim verisi: sentetik {len(synthetic)} satır ({len(set(groups))} şablon) + çoğaltma {len(extra)} satır "
              f"(sözlük, kişi transferleri; LLM ad listesi {names}). Karma `{dataset.rows_sha256(training)[:12]}`.", ""]

    rules = None if args.no_rules else run_rules(synthetic)
    report += section(f"1. Sentetik, şablon bazlı {args.folds} katlı çapraz doğrulama", synthetic, preds,
                      args.threshold, rules, llm)
    write_confusion(HERE / "confusion_synthetic.csv", dataset.labels(synthetic),
                    cascade(synthetic, preds, args.threshold, rules))

    if dataset.HOLDOUT.exists():
        manual = dataset.load(dataset.HOLDOUT)
        model = train(training, args.c)
        preds = predict(model, manual)
        rules = None if args.no_rules else run_rules(manual)
        report += section("2. Elle yazılmış set (bütün eğitim verisiyle eğitilmiş model)", manual, preds,
                          args.threshold, rules, llm)
        report += overlap_note(training, manual)
        checked = [k for k, r in enumerate(manual) if r.get("checked", "").strip().lower() == "evet"]
        if checked:
            report += section("2b. Elle set, etiketi kontrol edilmiş satırlar", [manual[k] for k in checked],
                              [preds[k] for k in checked], args.threshold,
                              None if rules is None else [rules[k] for k in checked], None)
        else:
            report += ["Elle setin etiketleri henüz kontrol edilmedi (checked=evet satır yok).", ""]
        write_confusion(HERE / "confusion_manual.csv", dataset.labels(manual),
                        cascade(manual, preds, args.threshold, rules))

    args.out.write_text("\n".join(report), encoding="utf-8")
    print(f"Rapor: {args.out}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
