"""BERTurk yolu küçük, rastgele bir BERT ile denenir: ağırlık indirmez, CI'da saniyeler sürer."""
import pytest
from transformers import BertConfig, BertForSequenceClassification, BertTokenizerFast

from app import bert
from app.model import ModelNotLoaded, load_model
from train import dataset, train_bert

WORDS = ["market", "petrol", "kafe", "kind", "card", "account", "dir", "b", "a", "amt", "=", "-", "?"]
ROWS = [{**dict.fromkeys(dataset.REQUIRED, ""), "kind": "card", "direction": "B", "amount": "50", "description": d,
         "label": label} for d, label in [("MARKET", "market"), ("PETROL", "akaryakit"), ("KAFE", "yeme-icme")] * 16]


@pytest.fixture(scope="module")
def tiny_dir(tmp_path_factory):
    path = tmp_path_factory.mktemp("berturk")
    chars = "abcdefghijklmnopqrstuvwxyz0123456789"
    vocab = ["[PAD]", "[UNK]", "[CLS]", "[SEP]", "[MASK]", *WORDS, *chars, *(f"##{c}" for c in chars)]
    (path / "vocab.txt").write_text("\n".join(dict.fromkeys(vocab)), encoding="utf-8")
    (path / "config.json").write_text('{"model_type": "bert"}', encoding="utf-8")
    tokenizer = BertTokenizerFast.from_pretrained(path)
    classes = sorted(set(dataset.labels(ROWS)))
    net = BertForSequenceClassification(BertConfig(
        vocab_size=len(tokenizer), hidden_size=32, num_hidden_layers=1, num_attention_heads=2, intermediate_size=64,
        max_position_embeddings=bert.MAX_LENGTH, num_labels=len(classes)))
    train_bert.fine_tune(net, tokenizer, ROWS, classes, seed=1, epochs=2)
    out = path / "model"
    train_bert.save(net, tokenizer, train_bert.manifest(ROWS, classes, 1), out)
    return out


def test_saved_model_round_trips(tiny_dir):
    model = load_model(tiny_dir)
    preds = model.predict(dataset.items(ROWS))
    assert model.version.startswith("berturk-") and model.labels == ["akaryakit", "market", "yeme-icme"]
    assert len(preds) == len(ROWS) and all(c in model.labels and 0 < p <= 1 for c, p in preds)
    assert model.predict([]) == []


def test_predictions_do_not_depend_on_batch_order(tiny_dir):
    model = load_model(tiny_dir)
    items = dataset.items(ROWS[:3]) + [{**dataset.items(ROWS[:1])[0], "description": "KAFE " * 20}]
    together, alone = model.predict(items), [model.predict([i])[0] for i in items]
    for (a, p), (b, q) in zip(together, alone):
        assert a == b and p == pytest.approx(q, abs=1e-4)


def test_missing_or_incomplete_folder_is_reported(tmp_path):
    with pytest.raises(ModelNotLoaded, match="train.train_bert"):
        load_model(tmp_path)


def test_hub_code_downloads_are_disabled():
    import os
    assert os.environ["USE_HUB_KERNELS"] == "NO"
