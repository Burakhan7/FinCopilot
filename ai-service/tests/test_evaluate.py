from app.llm_fallback import LlmResult
from eval.evaluate import cascade

ROWS = [{"direction": "B"}, {"direction": "B"}, {"direction": "A"}, {"direction": "B"}]
PREDS = [("market", 0.9), ("giyim", 0.3), ("maas", 0.2), ("eglence", 0.4)]


def test_cascade_order_rules_then_ml_then_llm_then_fallback():
    rules = ["kira", None, None, None]
    llm = {"3": LlmResult("egitim", 0.8, None)}
    assert cascade(ROWS, PREDS, 0.6, rules, llm) == ["kira", "diger", "diger-gelir", "egitim"]
    assert cascade(ROWS, PREDS, 0.6) == ["market", "diger", "diger-gelir", "diger"]
    assert cascade(ROWS, PREDS, 0.0, rules) == ["kira", "giyim", "maas", "eglence"]
