import os
from pathlib import Path

import joblib
import pytest
import sklearn

from train import dataset
from train.train import train

KEY = "test-key"
os.environ.setdefault("AI_SERVICE_KEY", KEY)

REPO = Path(__file__).resolve().parents[2]


@pytest.fixture(scope="session")
def model_path(tmp_path_factory) -> Path:
    """Bütün eğitim verisiyle (sentetik + çoğaltma) eğitilmiş model (oturum başına bir kez, ~15 sn)."""
    rows = dataset.training_rows()
    path = tmp_path_factory.mktemp("model") / "categorizer.joblib"
    joblib.dump({"pipeline": train(rows, 4.0), "version": "tfidf-test", "sklearn": sklearn.__version__}, path)
    return path


def dotnet_file(relative: str) -> Path:
    """.NET tarafındaki eş dosya; repo dışında (ör. Docker bağlamında) yoksa test atlanır."""
    path = REPO / relative
    if not path.exists():
        pytest.skip(f"{relative} yok (repo kökü dışında çalışıyor)")
    return path
