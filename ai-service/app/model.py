"""Karşılaştırma modeli (K3'ün ilk hâli) ve model yükleme. Varsayılan model BERTurk'tür (app/bert.py).

TF-IDF (karakter 2–5 + kelime 1–2 n-gram) + yapısal alanlar → LogisticRegression.

Model paketi (joblib): {"pipeline", "version", "labels", "trained_at", "train_rows", "data_sha256", "sklearn"}.
"""
from __future__ import annotations

from pathlib import Path

import joblib
import sklearn
from sklearn.feature_extraction.text import CountVectorizer, TfidfVectorizer
from sklearn.linear_model import LogisticRegression
from sklearn.pipeline import FeatureUnion, Pipeline
from sklearn.preprocessing import FunctionTransformer

from .features import select_meta, select_text, to_record

RANDOM_STATE = 42


def build_pipeline(c: float = 4.0) -> Pipeline:
    text = FunctionTransformer(select_text)
    meta = FunctionTransformer(select_meta)
    features = FeatureUnion([
        ("char", Pipeline([("sel", text), ("tfidf", TfidfVectorizer(
            analyzer="char_wb", ngram_range=(2, 5), lowercase=False, sublinear_tf=True))])),
        ("word", Pipeline([("sel", text), ("tfidf", TfidfVectorizer(
            analyzer="word", ngram_range=(1, 2), token_pattern=r"[^ ]+", lowercase=False, sublinear_tf=True))])),
        ("meta", Pipeline([("sel", meta), ("cv", CountVectorizer(
            token_pattern=r"\S+", lowercase=False, binary=True))])),
    ])
    clf = LogisticRegression(C=c, max_iter=5000, class_weight="balanced", random_state=RANDOM_STATE)
    return Pipeline([("features", features), ("clf", clf)])


class ModelNotLoaded(Exception):
    pass


class CategoryModel:
    def __init__(self, bundle: dict):
        self.pipeline: Pipeline = bundle["pipeline"]
        self.version: str = bundle["version"]
        self.labels: list[str] = list(self.pipeline.classes_)
        self.meta = {k: v for k, v in bundle.items() if k != "pipeline"}

    @staticmethod
    def load(path: Path) -> "CategoryModel":
        if not path.exists():
            raise ModelNotLoaded(f"Model dosyası yok: {path}. Üretmek için: python -m train.train")
        bundle = joblib.load(path)
        if bundle.get("sklearn") != sklearn.__version__:
            raise ModelNotLoaded(
                f"Model scikit-learn {bundle.get('sklearn')} ile eğitilmiş, yüklü sürüm {sklearn.__version__}. "
                "requirements.lock ile kurup yeniden eğitin.")
        return CategoryModel(bundle)

    def predict(self, items: list[dict]) -> list[tuple[str, float]]:
        """Her kalem için (en olası kategori, olasılığı)."""
        if not items:
            return []
        proba = self.pipeline.predict_proba([to_record(i) for i in items])
        best = proba.argmax(axis=1)
        return [(self.labels[j], float(proba[k, j])) for k, j in enumerate(best)]


def load_model(path: Path):
    """Klasör → BERTurk, dosya → TF-IDF. Model yoksa ya da bozuksa ModelNotLoaded."""
    if path.suffix == ".joblib":
        return CategoryModel.load(path)
    if not (path / "fincopilot.json").exists():
        raise ModelNotLoaded(f"Model klasörü yok: {path}. Üretmek için: python -m train.train_bert")
    from .bert import BertCategoryModel  # torch yalnızca gerektiğinde yüklenir
    try:
        return BertCategoryModel.load(path)
    except (OSError, ValueError, KeyError) as exc:
        raise ModelNotLoaded(f"Model yüklenemedi: {path}: {exc}") from exc
