"""Eğitim verisini çoğaltır: sektör sözlüğü (train/lexicon.py) + bir kez üretilmiş işyeri adları
(data/augment_names.csv) + kişiye/kişiden transferler + kurumlarla havale/EFT.

Deterministiktir (sabit tohum): aynı girdiler → aynı satırlar. Satırlar sentetik CSV ile aynı sütunlara sahiptir;
`group` = "aug:<kaynak>:<kategori>:<sözcük ya da ad>". Geliştirme ve test seti eğitime girmez ve burada okunmaz.
"""
from __future__ import annotations

import csv
import math
import random
from pathlib import Path

from train.lexicon import COMPANY_SUFFIXES, LEXICON, ONLINE_PREFIXES, STEMS

ROOT = Path(__file__).resolve().parents[1]
NAMES = ROOT / "data" / "augment_names.csv"
SEED = 20261207
PER_WORD = 6          # sözlükteki her sözcükten üretilecek satır
PER_NAME = 2          # üretilmiş ad başına satır (farklı POS biçimleri)

# İlçe ve şube eki: normalizer bunları siler; model gerçek POS gürültüsünü görsün diye eklenir.
DISTRICTS = ["KADIKOY", "CANKAYA", "BORNOVA", "NILUFER", "MURATPASA", "SELCUKLU", "SEYHAN", "ATAKUM", "TEPEBASI"]

FIRST_NAMES = ["AHMET", "MEHMET", "MUSTAFA", "ALI", "HUSEYIN", "HASAN", "IBRAHIM", "ISMAIL", "OSMAN", "YUSUF",
               "MURAT", "OMER", "EMRE", "BURAK", "CAN", "MERT", "FATMA", "AYSE", "EMINE", "HATICE", "ZEYNEP",
               "ELIF", "MERVE", "ESRA", "OZLEM", "SEVGI", "DERYA", "BUSRA", "GIZEM", "TUBA"]
SURNAMES = ["YILMAZ", "KAYA", "DEMIR", "CELIK", "SAHIN", "YILDIZ", "YILDIRIM", "OZTURK", "ARSLAN", "DOGAN",
            "KILIC", "ASLAN", "CETIN", "KARA", "KOC", "KURT", "OZKAN", "SIMSEK", "POLAT", "ERDEM"]

# (yön, not, etiket): kişiye/kişiden havale-EFT-FAST. Not kategoriyi belirtiyorsa onun etiketi.
TRANSFER_NOTES = [
    ("B", "", "transfer-giden"), ("B", "borc", "transfer-giden"), ("B", "hediye", "transfer-giden"),
    ("B", "yemek parasi", "transfer-giden"), ("B", "aktarim", "transfer-giden"), ("B", "odeme", "transfer-giden"),
    ("B", "harclik", "transfer-giden"), ("B", "bilet parasi", "transfer-giden"),
    ("B", "kira", "kira"), ("B", "ev kirasi", "kira"), ("B", "kira bedeli", "kira"),
    ("A", "", "transfer-gelen"), ("A", "borc iadesi", "transfer-gelen"), ("A", "hediye", "transfer-gelen"),
    ("A", "aktarim", "transfer-gelen"), ("A", "yemek parasi", "transfer-gelen"), ("A", "odeme", "transfer-gelen"),
]
TRANSFER_ROWS = 360

# Kurumlarla havale/EFT: (yön, karşı taraf kalıpları, notlar, etiket, tutar aralığı). "{}" uydurma bir ad köküdür.
# Asıl karar .NET OrganizationRules'tadır; buradaki örnekler kuralın tanımadığı yazımlar içindir. Şirketle olan ama
# amacı yazmayan para hareketi kişisel transfer değildir: diger / diger-gelir.
_COMPANIES = ["{} YAZILIM A.S.", "{} TEKNOLOJI LTD STI", "{} GIDA SAN. VE TIC. A.S.", "{} TEKSTIL LTD. STI.",
              "{} INSAAT A.S.", "{} DANISMANLIK LTD STI", "{} LOJISTIK A.S.", "{} MEDYA", "{} HOLDING", "{} AJANS"]
ORGANIZATION_TRANSFERS = [
    ("B", ["{} SITESI YONETIMI", "{} APT YONETIMI", "{} KONUTLARI SITE YONETIMI", "{} EVLERI YONETIM KURULU",
           "{} REZIDANS YONETIM", "{} TESIS YONETIM HIZMETLERI"],
     ["", "AIDAT", "DAIRE 8 AIDAT", "AYLIK AIDAT", "YAKIT AVANSI", "ORTAK GIDER"], "aidat", (300, 6000)),
    ("B", ["{} VERGI DAIRESI", "{} VERGI DAIRESI MUDURLUGU", "GELIR IDARESI", "{} MAL MUDURLUGU",
           "SOSYAL GUVENLIK KURUMU", "{} BELEDIYESI"],
     ["", "GELIR VERGISI", "KDV ODEMESI", "MTV", "EMLAK VERGISI", "BAGKUR PRIMI", "TRAFIK CEZASI", "DAMGA VERGISI"],
     "vergi-sgk", (200, 25000)),
    ("A", _COMPANIES, ["MAAS", "MAAS ODEMESI", "AYLIK UCRET", "UCRET ODEMESI", "PERSONEL MAAS", "MAAS AVANS"],
     "maas", (15000, 120000)),
    ("A", ["{} EGITIM VAKFI", "{} VAKFI", "{} UNIVERSITESI", "{} DERNEGI", "YURTLAR KURUMU"],
     ["BURS", "BURS ODEMESI", "OGRENCI BURSU", "OGRENIM KREDISI", "AYLIK BURS"], "burs-harclik", (500, 8000)),
    ("A", _COMPANIES, ["FATURA BEDELI", "HAKEDIS", "PROJE BEDELI", "HIZMET BEDELI", "SERBEST MESLEK MAKBUZU",
                       "DANISMANLIK BEDELI"], "serbest-gelir", (2000, 90000)),
    ("B", ["{} EMLAK", "{} GAYRIMENKUL A.S.", "{} YAPI LTD STI"], ["KIRA", "KIRA BEDELI", "IS YERI KIRASI", "AYLIK KIRA"],
     "kira", (5000, 60000)),
    ("B", ["{} KOLEJI", "{} UNIVERSITESI", "{} DIL KURSU", "{} EGITIM KURUMLARI"],
     ["", "OKUL TAKSIDI", "HARC", "KURS UCRETI", "KAYIT UCRETI"], "egitim", (1000, 60000)),
    ("B", _COMPANIES, ["", "ODEME", "SIPARIS", "CARI ODEME"], "diger", (200, 20000)),
    ("A", _COMPANIES, ["", "ODEME", "CARI"], "diger-gelir", (200, 20000)),
]
ROWS_PER_ORGANIZATION_LABEL = 60


def _amount(rng: random.Random, lo: int, hi: int) -> str:
    # Aralıkta log-uniform: küçük ve büyük tutarlar dengeli.
    return f"{math.exp(rng.uniform(math.log(lo), math.log(hi))):.2f}"


def _pos(rng: random.Random, name: str) -> str:
    """İşyeri adına gerçekçi POS/sanal POS biçimi verir."""
    r = rng.random()
    if r < 0.30:
        return f"{name} {rng.randint(1, 9999):04d}"
    if r < 0.50:
        return f"{name} {rng.choice(DISTRICTS)}"
    if r < 0.65:
        return f"{name} {rng.randint(1, 999)} {rng.choice(DISTRICTS)} TR"
    if r < 0.80:
        return f"{rng.choice(ONLINE_PREFIXES)}{name}"
    return name


def _purchase(rng: random.Random, description: str, label: str, amount_range: tuple[int, int], group: str) -> dict:
    debit = rng.random() < 0.25  # banka kartı: hesap hareketi olarak gelir
    return {
        "persona": "", "kind": "account" if debit else "card", "description": description, "counterparty": "",
        "islTur": "UYE_ISYERI_ISLEMLERI" if debit else "ALISVERIS", "islAmc": "99" if debit else "", "direction": "B",
        "kanal": "D" if debit else "", "amount": _amount(rng, *amount_range), "label": label, "group": group,
    }


def lexicon_rows(rng: random.Random) -> list[dict]:
    rows = []
    for label, (words, amount_range) in LEXICON.items():
        for word in words:
            for _ in range(PER_WORD):
                stem = rng.choice(STEMS)
                name = f"{stem} {word}" if rng.random() < 0.7 else f"{word} {stem}"
                suffix = rng.choice(COMPANY_SUFFIXES)
                name = f"{name} {suffix}".strip()
                rows.append(_purchase(rng, _pos(rng, name), label, amount_range, f"aug:lex:{label}:{word}"))
    return rows


def name_rows(rng: random.Random, path: Path = NAMES) -> list[dict]:
    if not path.exists():
        return []
    with path.open(encoding="utf-8", newline="") as f:
        names = list(csv.DictReader(f))
    rows = []
    for n in names:
        label, name = n["category"], n["name"].strip()
        amount_range = LEXICON[label][1] if label in LEXICON else (50, 3000)
        for _ in range(PER_NAME):
            rows.append(_purchase(rng, _pos(rng, name), label, amount_range, f"aug:llm:{label}:{name}"))
    return rows


def transfer_rows(rng: random.Random) -> list[dict]:
    rows = []
    for _ in range(TRANSFER_ROWS):
        direction, note, label = rng.choice(TRANSFER_NOTES)
        tur = rng.choice(["FAST", "EFT", "HAVALE"])
        person = f"{rng.choice(FIRST_NAMES)} {rng.choice(SURNAMES)}"
        head = f"{tur} GIDEN" if direction == "B" else tur
        desc = " - ".join(p for p in [head, person, note] if p)
        rows.append({
            "persona": "", "kind": "account", "description": desc, "counterparty": person, "islTur": tur,
            "islAmc": "99", "direction": direction, "kanal": rng.choice(["I", "M"]),
            "amount": _amount(rng, 100, 30000 if label == "kira" else 8000), "label": label,
            "group": f"aug:transfer:{label}:{note or '-'}",
        })
    return rows


def organization_rows(rng: random.Random) -> list[dict]:
    rows = []
    for direction, parties, notes, label, amount_range in ORGANIZATION_TRANSFERS:
        for _ in range(ROWS_PER_ORGANIZATION_LABEL):
            tur = rng.choice(["EFT", "HAVALE", "FAST"])
            party = rng.choice(parties).format(rng.choice(STEMS))
            note = rng.choice(notes)
            head = rng.choice([tur, f"{tur} GIDEN"]) if direction == "B" else rng.choice([tur, f"GELEN {tur}"])
            rows.append({
                # Bazı bankalar karşı tarafı ayrı alanda vermez, yalnızca açıklamada geçer.
                "persona": "", "kind": "account", "description": " ".join(p for p in [head, party, note] if p),
                "counterparty": party if rng.random() < 0.6 else "", "islTur": tur, "islAmc": "99",
                "direction": direction, "kanal": rng.choice(["I", "M"]), "amount": _amount(rng, *amount_range),
                "label": label, "group": f"aug:org:{label}:{note or '-'}",
            })
    return rows


def build(names_path: Path = NAMES) -> list[dict]:
    # Her kaynağın kendi üreteci: isim dosyası eklenince/değişince sözlük ve transfer satırları aynı kalır.
    return (lexicon_rows(random.Random(f"{SEED}:lex")) + name_rows(random.Random(f"{SEED}:names"), names_path)
            + transfer_rows(random.Random(f"{SEED}:transfer")) + organization_rows(random.Random(f"{SEED}:org")))
