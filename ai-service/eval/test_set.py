"""Gerçek ekstrelerden toplanan test setinin (data/test_real.csv) biçim ve anonimlik denetimi.

    copy data\\test_real.template.csv data\\test_real.csv      # örnek satırları silip doldur
    python -m eval.test_set

Dosya git'e girmez (.gitignore). Denetim kesin kimlik izlerini (IBAN, kart no, TCKN, telefon, e-posta) yakalar; kişi
adlarını güvenilir biçimde tanıyamaz: onları dolduran kişi "AD SOYAD" yazarak çıkarır.
"""
from __future__ import annotations

import re
import sys
from pathlib import Path

from train import dataset

MIN_ROWS = 100
_PATTERNS = {
    "IBAN": re.compile(r"\bTR\s?\d{2}(?:\s?\d){10,}", re.IGNORECASE),
    "kart numarası": re.compile(r"(?<!\d)\d{4}[ \-]?[\d*xX]{4}[ \-]?[\d*xX]{4}[ \-]?\d{4}(?!\d)"),
    "e-posta": re.compile(r"[^\s@]+@[^\s@]+\.\w+"),
    "telefon": re.compile(r"(?<!\d)(?:\+?90|0)?\s?5\d{2}[ \-]?\d{3}[ \-]?\d{2}[ \-]?\d{2}(?!\d)"),
    "9+ haneli numara (TCKN, hesap no)": re.compile(r"(?<!\d)\d{9,}(?!\d)"),
}


def check(path: Path = dataset.TEST) -> list[str]:
    """Sorunların listesi (boşsa set kullanılabilir). Satır numarası CSV'deki satırdır (başlık 1)."""
    try:
        rows = dataset.load(path)
    except (OSError, ValueError) as exc:
        return [str(exc)]
    problems = []
    for n, r in enumerate(rows, start=2):
        for field in ("description", "counterparty"):
            found = [name for name, p in _PATTERNS.items() if p.search(r[field] or "")]
            problems += [f"satır {n}, {field}: {name} içeriyor olabilir" for name in found]
        if not r["description"].strip():
            problems.append(f"satır {n}: açıklama boş")
    if len(rows) < MIN_ROWS:
        problems.append(f"{len(rows)} satır var, en az {MIN_ROWS} gerekli")
    return problems


def main() -> int:
    problems = check()
    print("\n".join(problems) if problems else "Test seti biçim ve kimlik denetiminden geçti.")
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
