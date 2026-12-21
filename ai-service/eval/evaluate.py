"""Kategorizasyonun değerlendirmesi (K7) → docs/degerlendirme/ip4-sonuclar.md

Sistem: gerçek .NET kuralları (api/tools/FinCopilot.RuleEval) karar verir, veremediklerini model tahmin eder.
Karşılaştırılan modeller: `berturk` (varsayılan), `tfidf` (önceki ML), `bilge` (isteğe bağlı, requirements-compare.txt).

Setler:
- Geliştirme (data/dev_manual.csv): eğitime girmez ama hataları incelendi; iyileştirmeleri izlemek için.
- Test (data/test_real.csv): gerçek ekstrelerden bağımsız set. Başarı kararı yalnızca buna göre verilir.

Skorlar: (a) bütün satırlar (gerçek dağılım, zincirler dahil), hedef macro-F1 ≥ 0,90; katı (etiket = satırın gerçekte
             ne olduğu) ve D10 skoru (kişi transferinde etiket ve tahmin yöne göre transfer-gelen/giden'e toplanır);
             aradaki fark "D10'un bedeli";
         (b) yalnızca işyeri listede olmayan harcamalar (modelin kendi başarısı).

    cd ai-service
    python -m eval.evaluate                                # berturk + tfidf
    python -m eval.evaluate --models berturk,tfidf,bilge
    python -m eval.evaluate --baseline d0792f05a425       # önceki modelle yan yana (önbellekteki tahminleri)

Eğitim üç tohumla yapılır; tahminler eval/cache/ altında saklanır (anahtar: eğitim verisi + modelin girdi kodu
[`app/features.py`, `train/dataset.py`] + set karması), bunlar değişmedikçe yeniden eğitilmez. `--baseline` önceki
eğitimin anahtarıyla önbellekteki tahminleri okur (yeniden eğitmez): kurallar güncel ve aynı, fark yalnız model.
"""
from __future__ import annotations

import argparse
import csv
import hashlib
import json
import shutil
import subprocess
import tempfile
from collections import Counter
from datetime import date
from pathlib import Path

import numpy as np
from sklearn.metrics import accuracy_score, classification_report, confusion_matrix, f1_score

from app.categories import fallback_for
from app.features import text_of
from eval import test_set
from train import dataset

HERE = Path(__file__).resolve().parent
REPO = dataset.ROOT.parent
RULE_TOOL = REPO / "api" / "tools" / "FinCopilot.RuleEval" / "FinCopilot.RuleEval.csproj"
REPORT = REPO / "docs" / "degerlendirme" / "ip4-sonuclar.md"
CACHE = HERE / "cache"
TARGET = 0.90
LOW_CONFIDENCE = 0.60
THRESHOLDS = [0.5, 0.6, 0.7, 0.8, 0.9, 0.95]
PERSON_TRANSFER = "transfer_person"  # RuleEval hareket tipi (MovementTypeClassifier)
D10_KEEP = {"kendi-hesaplari-arasi"}  # D10 kişi transferi içindir; kendi hesapları arası ayrı kalır
MODELS = {"berturk": "BERTurk uncased (varsayılan)", "tfidf": "TF-IDF + LogisticRegression",
          "bilge": "Bilge-embedding-1B + LoRA"}
Prediction = tuple[str, float]
MODEL_INPUT_CODE = [dataset.ROOT / "app" / "features.py", dataset.ROOT / "train" / "dataset.py"]


def model_key(training: list[dict]) -> str:
    """Önbellek anahtarı: eğitim verisi + modelin girdisini kuran kod (özellik değişince model yeniden eğitilir)."""
    h = hashlib.sha256(dataset.rows_sha256(training).encode())
    for path in MODEL_INPUT_CODE:
        h.update(path.read_bytes().replace(b"\r\n", b"\n"))
    return h.hexdigest()[:12]


# ---------------------------------------------------------------- tahminler
def _fit_predict(name: str, training: list[dict], sets: list[list[dict]], seed: int) -> list[list[Prediction]]:
    if name == "tfidf":
        from app.model import CategoryModel
        from train.train import train
        model = CategoryModel({"pipeline": train(training, 4.0), "version": "eval"})
    elif name == "berturk":
        from app.bert import BertCategoryModel
        from train import train_bert
        net, tokenizer, classes = train_bert.train(training, seed)
        model = BertCategoryModel(net, tokenizer, train_bert.manifest(training, classes, seed))
    else:
        from eval import bilge
        return bilge.fit_predict(training, sets, seed)
    return [model.predict(dataset.items(rows)) for rows in sets]


def predictions(name: str, training: list[dict] | None, sets: dict[str, list[dict]], seeds: list[int],
                cache: Path = CACHE, fit=_fit_predict, train_key: str | None = None) -> dict[str, list[list[Prediction]]]:
    """set adı → tohum başına tahminler. TF-IDF deterministiktir, tek kez eğitilir. `train_key` verilirse (önceki
    model) yalnız önbellekten okunur; eksik tahmin varsa hata."""
    key = train_key or model_key(training)
    out: dict[str, list[list[Prediction]]] = {k: [] for k in sets}
    for seed in (seeds[:1] if name == "tfidf" else seeds):
        paths = {k: cache / f"{name}-s{seed}-{key}-{dataset.rows_sha256(rows)[:12]}.json"
                 for k, rows in sets.items()}
        missing = [k for k, p in paths.items() if not p.exists()]
        if missing and train_key:
            raise SystemExit(f"Önceki model ({name}, {train_key}, tohum {seed}) önbellekte yok: {', '.join(missing)}")
        if missing:
            print(f"{name}, tohum {seed}: eğitiliyor ({', '.join(missing)})", flush=True)
            cache.mkdir(parents=True, exist_ok=True)
            for k, preds in zip(missing, fit(name, training, [sets[k] for k in missing], seed)):
                # Önce geçici dosya, sonra yeniden adlandırma: yazarken durdurulursa yarım dosya önbellekte kalmaz.
                tmp = paths[k].with_suffix(".tmp")
                tmp.write_text(json.dumps(preds), encoding="utf-8")
                tmp.replace(paths[k])
        for k, p in paths.items():
            out[k].append([(c, float(x)) for c, x in json.loads(p.read_text(encoding="utf-8"))])
    return out


# ---------------------------------------------------------------- kurallar
def run_rules(rows: list[dict]) -> tuple[list[str | None], list[bool], list[str]]:
    """Satır başına (kuralın kategorisi ya da None, işyeri listede mi, hareket tipi)."""
    if shutil.which("dotnet") is None:
        raise SystemExit("Değerlendirme gerçek .NET kurallarını çalıştırır: .NET SDK gerekli.")
    with tempfile.TemporaryDirectory() as tmp:
        src, dst = Path(tmp) / "in.csv", Path(tmp) / "out.csv"
        with src.open("w", encoding="utf-8", newline="") as f:
            w = csv.writer(f, lineterminator="\n")
            w.writerow(["id", "kind", "description", "counterparty", "islTur", "islAmc", "direction", "owner"])
            for i, r in enumerate(rows):
                w.writerow([i, r["kind"], r["description"], r["counterparty"], r["islTur"], r["islAmc"],
                            r["direction"], r.get("owner") or r.get("persona", "")])
        proc = subprocess.run(["dotnet", "run", "--project", str(RULE_TOOL), "-c", "Release", "--", str(src), str(dst)],
                              capture_output=True, text=True, encoding="utf-8", errors="replace")
        if proc.returncode != 0:
            raise SystemExit(f"Kural aracı hata verdi:\n{proc.stdout[-2000:]}{proc.stderr[-2000:]}")
        with dst.open(encoding="utf-8", newline="") as f:
            out = {int(r["id"]): r for r in csv.DictReader(f)}
    return ([out[i]["rule_category"] or None for i in range(len(rows))],
            [bool(out[i]["merchant"]) for i in range(len(rows))],
            [out[i]["type"] for i in range(len(rows))])


def d10(categories: list[str], rows: list[dict], types: list[str]) -> list[str]:
    """D10 skoru için: kişi transferi tipindeki satırda kategori (etiket ya da tahmin) yöne göre transfer-gelen/giden.
    Kişi transferinin amacı (burs-harçlık, kira, diğer…) sorulmaz; kendi hesapları arası toplanmaz."""
    return [("transfer-gelen" if r["direction"] == "A" else "transfer-giden")
            if t == PERSON_TRANSFER and c not in D10_KEEP else c for c, r, t in zip(categories, rows, types)]


def cascade(rules: list[str | None], preds: list[Prediction]) -> list[str]:
    return [r if r is not None else p for r, (p, _) in zip(rules, preds)]


def is_purchase(row: dict) -> bool:
    """İşyeri harcaması: kart alışverişi ya da banka kartı (hesapta UYE_ISYERI_ISLEMLERI)."""
    if row["direction"] != "B":
        return False
    return row["islTur"] == "UYE_ISYERI_ISLEMLERI" if row["kind"] == "account" else row["islTur"].endswith("ALISVERIS")


# ---------------------------------------------------------------- skorlar
def macro_f1(y: list[str], pred: list[str]) -> float:
    return float(f1_score(y, pred, labels=sorted(set(y)), average="macro", zero_division=0))


def interval(y: list[str], pred: list[str], samples: int = 1000) -> tuple[float, float]:
    """Macro-F1'in %95 bootstrap aralığı: set küçük, tek sayı yanıltır."""
    rng = np.random.default_rng(0)
    ya, pa = np.array(y), np.array(pred)
    scores = []
    for _ in range(samples):
        i = rng.integers(0, len(ya), len(ya))
        scores.append(macro_f1(list(ya[i]), list(pa[i])))
    low, high = np.percentile(scores, [2.5, 97.5])
    return float(low), float(high)


def num(x: float) -> str:
    return f"{x:.3f}".replace(".", ",")


def signed(x: float) -> str:
    return ("+" if x >= 0 else "−") + num(abs(x))


def spread(values: list[float]) -> str:
    mean = num(float(np.mean(values)))
    return mean if len(values) == 1 else f"{mean} ({num(min(values))}–{num(max(values))})"


def score_table(y: list[str], systems: list[tuple[str, list[list[str]]]], index: list[int]) -> list[str]:
    yy = [y[i] for i in index]
    lines = ["| Sistem | Doğruluk | Macro-F1 |", "|---|---|---|"]
    for name, runs in systems:
        sub = [[run[i] for i in index] for run in runs]
        lines.append(f"| {name} | {spread([accuracy_score(yy, s) for s in sub])} | "
                     f"{spread([macro_f1(yy, s) for s in sub])} |")
    return lines


def section(title: str, intro: str, rows: list[dict], preds: dict[str, list[list[Prediction]]], is_test: bool,
            baseline: dict[str, list[list[Prediction]]] | None = None) -> list[str]:
    y = dataset.labels(rows)
    rules, listed, types = run_rules(rows)
    everything = list(range(len(rows)))
    unlisted = [i for i in everything if is_purchase(rows[i]) and not listed[i]]
    systems = [("Yalnız kurallar (kalanı diğer)",
                [[r if r is not None else fallback_for(t["direction"]) for r, t in zip(rules, rows)]])]
    for m in preds:
        systems.append((f"Kurallar + {MODELS[m]}", [cascade(rules, p) for p in preds[m]]))
        if baseline and m in baseline:
            systems.append((f"Kurallar + {MODELS[m]}, önceki model", [cascade(rules, p) for p in baseline[m]]))

    decided = [i for i in everything if rules[i] is not None]
    correct = sum(rules[i] == y[i] for i in decided)
    lines = [f"## {title}", "", intro, "",
             f"{len(rows)} satır, {len(set(y))} kategori. Kurallar {len(decided)} satıra karar verdi, "
             f"{correct} tanesi doğru; kalan {len(rows) - len(decided)} satır modele gitti.", "",
             "### (a) Bütün satırlar (katı)", "", *score_table(y, systems, everything), ""]
    y10 = d10(y, rows, types)
    systems10 = [(name, [d10(run, rows, types) for run in runs]) for name, runs in systems]
    changed = sum(a != b for a, b in zip(y, y10))
    persons = sum(t == PERSON_TRANSFER for t in types)
    lines += ["### (a) D10 skoru", "",
              f"Kişi transferi tipindeki {persons} satırda (kural motorunun hareket tipi) etiket ve tahmin yöne göre "
              f"transfer-gelen/giden'e toplanır (D10: kişi transferinin amacı sorulmaz; kendi-hesaplari-arasi toplanmaz). "
              f"{changed} satırın etiketi değişti.", "", *score_table(y10, systems10, everything), "",
              "**D10'un bedeli** (D10 skoru − katı skor, tohum ortalaması):", "",
              "| Sistem | Doğruluk farkı | Macro-F1 farkı |", "|---|---|---|"]
    for (name, runs), (_, runs10) in zip(systems, systems10):
        acc = [accuracy_score(y10, b) - accuracy_score(y, a) for a, b in zip(runs, runs10)]
        f1 = [macro_f1(y10, b) - macro_f1(y, a) for a, b in zip(runs, runs10)]
        lines.append(f"| {name} | {signed(float(np.mean(acc)))} | {signed(float(np.mean(f1)))} |")
    lines.append("")
    default = next(iter(preds))
    final = cascade(rules, preds[default][0])
    f1, (low, high) = macro_f1(y, final), interval(y, final)
    verdict = ""
    if is_test:
        verdict = f" Hedef (macro-F1 ≥ {num(TARGET)}) " + ("**tuttu**." if f1 >= TARGET else "**tutmadı**.")
    lines += [f"{MODELS[default]}, ilk tohum: macro-F1 {num(f1)}, %95 güven aralığı {num(low)}–{num(high)}.{verdict}", "",
              f"### (b) İşyeri listede olmayan harcamalar ({len(unlisted)} satır)", ""]
    lines += score_table(y, systems[1:], unlisted) if unlisted else ["Böyle satır yok."]

    to_model = [i for i in everything if rules[i] is None]
    first = preds[default][0]
    lines += ["", f"### Güven ({MODELS[default]}, ilk tohum, modele giden satırlar)", "",
              "| Güven ≥ | Satır payı | Bu satırlarda doğruluk |", "|---|---|---|"]
    for t in THRESHOLDS:
        kept = [i for i in to_model if first[i][1] >= t]
        acc = num(sum(first[i][0] == y[i] for i in kept) / len(kept)) if kept else "–"
        lines.append(f"| {num(t)[:4]} | %{100 * len(kept) / max(1, len(to_model)):.0f} | {acc} |")

    errors = Counter((a, b) for a, b in zip(y, final) if a != b).most_common(12)
    lines += ["", "### En sık hatalar (gerçek → tahmin)", "", *[f"- {a} → {b}: {n}" for (a, b), n in errors]]
    single = sorted(c for c, n in Counter(y).items() if n < 5)
    if single:
        lines += ["", f"5'ten az örneği olan kategoriler macro-F1'i çok oynatır: {', '.join(single)}."]
    lines += ["", "<details><summary>Kategori bazında</summary>", "", "```",
              classification_report(y, final, labels=sorted(set(y)), zero_division=0).rstrip(), "```", "", "</details>", ""]
    write_confusion(HERE / f"confusion_{'test' if is_test else 'dev'}.csv", y, final)
    return lines


def write_confusion(path: Path, y: list[str], pred: list[str]) -> None:
    labels = sorted(set(y) | set(pred))
    with path.open("w", encoding="utf-8", newline="") as f:
        w = csv.writer(f, lineterminator="\n")
        w.writerow(["gercek\\tahmin", *labels])
        for label, row in zip(labels, confusion_matrix(y, pred, labels=labels)):
            w.writerow([label, *row])


def overlap(training: list[dict], rows: list[dict]) -> int:
    seen = {text_of(r["description"], None) for r in training}
    return sum(text_of(r["description"], None) in seen for r in rows)


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description="Kategorizasyonu değerlendirir.")
    ap.add_argument("--models", default="berturk,tfidf", help=f"virgülle: {', '.join(MODELS)} (ilki varsayılan sistem)")
    ap.add_argument("--seeds", default="1,2,3")
    ap.add_argument("--out", type=Path, default=REPORT)
    ap.add_argument("--baseline", help="önceki eğitimin önbellek anahtarı (ör. d0792f05a425): yan yana gösterilir")
    args = ap.parse_args(argv)
    names = args.models.split(",")
    if unknown := set(names) - set(MODELS):
        ap.error(f"bilinmeyen model: {', '.join(sorted(unknown))}")

    training = dataset.training_rows()
    sets = {"dev": dataset.load(dataset.DEV)}
    if dataset.TEST.exists():
        if problems := test_set.check(dataset.TEST):
            raise SystemExit("data/test_real.csv sorunlu (python -m eval.test_set):\n" + "\n".join(problems))
        sets["test"] = dataset.load(dataset.TEST)
    seeds = [int(s) for s in args.seeds.split(",")]
    preds = {m: predictions(m, training, sets, seeds) for m in names}
    baseline = {m: predictions(m, None, sets, seeds, train_key=args.baseline) for m in names} if args.baseline else {}

    lines = ["# İP4 kategorizasyon sonuçları", "",
             f"`python -m eval.evaluate` üretir, elle düzenlenmez. Tarih: {date.today():%d.%m.%Y}. Eğitim verisi "
             f"{len(training)} satır, karma `{dataset.rows_sha256(training)[:12]}`, model anahtarı `{model_key(training)}`.", "",
             "Sistem önce kesin .NET kurallarını ve işyeri listesini uygular, kalanı yerel model tahmin eder. Parantez "
             "içindeki aralık, farklı tohumlarla yapılan üç eğitimin en düşük ve en yüksek skorudur.", ""]
    if baseline:
        lines += [f"\"Önceki model\" satırları, önceki eğitimin (anahtar `{args.baseline}`) aynı setlerdeki tahminleridir; "
                  "kurallar ikisinde de güncel kurallardır, fark yalnız modeldir.", ""]
    if "test" in sets:
        lines += section("1. Test seti (gerçek ekstreler)",
                         "Bağımsız set: işyeri listesi dondurulduktan sonra toplandı, etiketleri Burakhan verdi. Başarı "
                         "kararı bu sete göredir.", sets["test"], {m: p["test"] for m, p in preds.items()}, True,
                         {m: p["test"] for m, p in baseline.items()})
    else:
        lines += ["## 1. Test seti (gerçek ekstreler)", "",
                  f"**Henüz toplanmadı.** Başarı kararı (macro-F1 ≥ {num(TARGET)}, bütün satırlar) yalnızca bu sete göre "
                  "verilecek. Toplama kuralları: ai-service/README.md.", ""]
    lines += section("2. Geliştirme seti",
                     "Elle yazılmış açıklamalar. Hataları incelenip sistem iyileştirildiği için **bağımsız kanıt değildir**; "
                     "satırların dağılımı da gerçek harcama dağılımı değildir. Etiketler taslaktır.",
                     sets["dev"], {m: p["dev"] for m, p in preds.items()}, False,
                     {m: p["dev"] for m, p in baseline.items()})
    lines += ["## Sızıntı denetimi", "",
              *[f"- {'Test' if k == 'test' else 'Geliştirme'} seti ile eğitim verisinin birebir aynı açıklaması: "
                f"{overlap(training, rows)}" for k, rows in sets.items()], ""]
    args.out.parent.mkdir(parents=True, exist_ok=True)
    args.out.write_text("\n".join(lines), encoding="utf-8", newline="\n")
    print(f"Rapor: {args.out}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
