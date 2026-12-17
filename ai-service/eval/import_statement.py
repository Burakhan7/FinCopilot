"""Banka Excel ekstresini (hesap hareketleri) test seti biçimine çevirir: data/test_real.csv.

    pip install openpyxl
    python -m eval.import_statement --owner "Ad Soyad" data\\test_real1.xlsx data\\test_real2.xlsx
    python -m eval.test_set

Beklenen sayfa: bir başlık satırında "Açıklama", "İşlem Tutarı", "Label" (diğer sütunlar atılır: tarih, fiş no,
bakiye). Tutarı sayı olmayan satırlar (alt toplamlar) atlanır. Bütün satırlar hesap hareketi (`kind=account`).

- Yön tutarın işaretinden: eksi → B (giden), artı → A (gelen). Tutar mutlak değer, "1234.50".
- islTur yalnızca açıklamadaki kesin sözcüklerden (varsayım, README "Doğrulanması gerekenler"): POS → banka kartı
  harcaması (UYE_ISYERI_ISLEMLERI), ATM → PARA_CEKME, FAST / EFT / HAVALE → aynısı. Başka sözcükten tür çıkarılmaz.
- Kimlik izleri silinir: maskeli/açık kart numarası, IBAN, 9+ haneli numaralar. Kişi adı iki kalıpta bulunur ve
  karşı taraf olur: "GÖND: AD SOYAD 0010-..." ve "BANKA A.Ş./TR..-AD SOYAD/not". Ad hesap sahibininse
  "HESAP SAHIBI" yazılır (kural motoru kendi hesapları arası diye tanır), değilse "AD SOYAD". Serbest metindeki adlar
  (ör. "... HAVALE") otomatik bulunamaz: çıktıya göz atıp elle silin.
- Etiket: K1 kısa adı. `transfer-giden` / `transfer-gelen` → `kendi-hesaplari-arasi` (bu ekstrelerde hepsi kullanıcının
  kendi hesapları arası; K1'de transfer-* başka kişiyle yapılan transferdir). Boş ya da tanınmayan etiket hata verir.
"""
from __future__ import annotations

import argparse
import csv
import re
import sys
from dataclasses import dataclass, field
from pathlib import Path
from typing import Iterable, Sequence

from app.categories import SLUGS
from train import dataset

OWNER_TOKEN = "HESAP SAHIBI"
PERSON_TOKEN = "AD SOYAD"
COLUMNS = [*dataset.REQUIRED, "owner"]

LABEL_ALIASES = {
    "kredi kartı ödeme": "kredi-karti-odemesi",
    "kredi karti odeme": "kredi-karti-odemesi",
    "transfer-giden": "kendi-hesaplari-arasi",
    "transfer-gelen": "kendi-hesaplari-arasi",
}

_CARD = re.compile(r"(?<![\w*])\d{4,6}[\d *X]*\*[\d *X]*\d{4}(?![\w*])")
_IBAN = re.compile(r"\bTR\s?\d{2}(?:\s?\d){10,}")
_LONG_NUMBER = re.compile(r"(?<!\d)\d{9,}(?!\d)")
_SENDER = re.compile(r"(GÖND:\s*)(.+?)(?=\s+\d)")
_IBAN_PARTY = re.compile(r"(/[^/\-]*-)([^/]+)(/)")
_TYPES = [("POS", "UYE_ISYERI_ISLEMLERI"), ("ATM", "PARA_CEKME"), ("FAST", "FAST"), ("EFT", "EFT"),
          ("HAVALE", "HAVALE")]


def upper_tr(text: str) -> str:
    return text.replace("i", "İ").replace("ı", "I").upper()


def _fold(text: str) -> str:
    """Ad karşılaştırması için: Türkçe harfler ASCII'ye, boşluklar teke."""
    table = str.maketrans("ÇĞİIÖŞÜ", "CGIIOSU")
    return " ".join(re.sub(r"[^A-Z ]", " ", upper_tr(text).translate(table)).split())


_LOOSE = {"Ç": "[ÇC]", "C": "[ÇC]", "Ğ": "[ĞG]", "G": "[ĞG]", "İ": "[İI]", "I": "[İI]", "Ö": "[ÖO]", "O": "[ÖO]",
          "Ş": "[ŞS]", "S": "[ŞS]", "Ü": "[ÜU]", "U": "[ÜU]"}


def _loose(name: str) -> str:
    """Büyük harfli metinde adı Türkçe harf farkını gözetmeden bulan kalıp (ŞAHİN = SAHIN)."""
    words = ["".join(_LOOSE.get(ch, re.escape(ch)) for ch in upper_tr(w)) for w in name.split()]
    return r"(?<!\w)" + r"\s+".join(words) + r"(?!\w)"


@dataclass
class Stats:
    rows: int = 0
    skipped: int = 0
    persons: int = 0
    owner: int = 0
    relabelled: int = 0
    errors: list[str] = field(default_factory=list)


def isl_tur(description: str) -> str:
    words = set(re.split(r"[^A-ZÇĞİÖŞÜ]+", description))
    return next((tur for word, tur in _TYPES if word in words), "")


def redact(description: str, owner: str = "") -> tuple[str, str]:
    """(temizlenmiş açıklama, karşı taraf). Karşı taraf yalnızca ad kalıbı bulunduysa dolu."""
    text = upper_tr(" ".join(description.split()))
    text = _CARD.sub("****", text)
    text = _IBAN.sub("IBAN", text)
    text = _LONG_NUMBER.sub("#", text)
    party = ""
    owner_f = _fold(owner)

    def person(name: str) -> str:
        nonlocal party
        party = OWNER_TOKEN if owner_f and owner_f in _fold(name) else PERSON_TOKEN
        return party

    text = _SENDER.sub(lambda m: m.group(1) + person(m.group(2)), text, count=1)
    if not party:
        text = _IBAN_PARTY.sub(lambda m: m.group(1) + person(m.group(2)) + m.group(3), text, count=1)
    if owner_f:  # sahibin adı başka yerde de geçebilir (ör. virman notu)
        text = re.sub(_loose(owner), OWNER_TOKEN, text)
    return " ".join(text.split()), party


def label_of(raw: object) -> str:
    label = str(raw or "").strip().lower()
    return LABEL_ALIASES.get(label, label)


def _header(rows: Sequence[Sequence[object]]) -> tuple[int, dict[str, int]]:
    for i, row in enumerate(rows):
        names = {upper_tr(str(c)).strip(): j for j, c in enumerate(row) if c not in (None, "")}
        if {"AÇIKLAMA", "İŞLEM TUTARI", "LABEL"} <= names.keys():
            return i, names
    raise ValueError("başlık satırı bulunamadı (Açıklama, İşlem Tutarı, Label)")


def convert(rows: Sequence[Sequence[object]], owner: str = "", source: str = "", stats: Stats | None = None) -> list[dict]:
    stats = stats if stats is not None else Stats()
    start, col = _header(rows)
    out = []
    for n, row in enumerate(rows[start + 1:], start=start + 2):
        cell = lambda name: row[col[name]] if col[name] < len(row) else None  # noqa: E731
        amount = cell("İŞLEM TUTARI")
        if isinstance(amount, bool) or not isinstance(amount, (int, float)):
            if any(c not in (None, "") for c in row):
                stats.skipped += 1
            continue
        raw_label = str(cell("LABEL") or "").strip().lower()
        label = label_of(raw_label)
        if raw_label != label:
            stats.relabelled += 1
        if label not in SLUGS:
            stats.errors.append(f"{source} satır {n}: etiket {'boş' if not label else repr(label)}")
        description, party = redact(str(cell("AÇIKLAMA") or ""), owner)
        stats.persons += party == PERSON_TOKEN
        stats.owner += party == OWNER_TOKEN
        out.append({
            "kind": "account", "description": description, "counterparty": party, "islTur": isl_tur(description),
            "islAmc": "", "direction": "B" if amount < 0 else "A", "kanal": "", "amount": f"{abs(amount):.2f}",
            "label": label, "owner": OWNER_TOKEN if owner else "",
        })
    stats.rows += len(out)
    return out


def read_xlsx(path: Path) -> list[tuple]:
    try:
        import openpyxl
    except ImportError as exc:
        raise SystemExit("Excel okumak için: pip install openpyxl") from exc
    sheet = openpyxl.load_workbook(path, read_only=True, data_only=True).worksheets[0]
    return list(sheet.iter_rows(values_only=True))


def write(rows: Iterable[dict], path: Path) -> None:
    with path.open("w", encoding="utf-8", newline="") as f:
        w = csv.DictWriter(f, fieldnames=COLUMNS, lineterminator="\n")
        w.writeheader()
        w.writerows(rows)


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("files", nargs="+", type=Path)
    ap.add_argument("--owner", default="", help="hesap sahibinin adı soyadı (çıktıya yazılmaz)")
    ap.add_argument("--out", type=Path, default=dataset.TEST)
    args = ap.parse_args(argv)

    stats, rows = Stats(), []
    for path in args.files:
        rows += convert(read_xlsx(path), args.owner, path.name, stats)
    if stats.errors:
        print("Etiketi düzeltin, sonra tekrar çalıştırın:\n  " + "\n  ".join(stats.errors))
        return 1
    write(rows, args.out)
    print(f"{args.out}: {stats.rows} satır ({stats.skipped} işlem dışı satır atlandı). Ad kalıbı: {stats.persons} kişi, "
          f"{stats.owner} hesap sahibi. Etiket eşlemesi: {stats.relabelled}.\n"
          "Serbest metinde ad kalmış olabilir (ör. '... HAVALE' satırları): dosyaya göz atın, sonra "
          "'python -m eval.test_set'.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
