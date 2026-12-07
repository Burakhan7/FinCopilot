"""LLM'e gidecek metinden kişisel veriyi ayıklar (K4: kişi adı maskelenir, TCKN/IBAN gitmez).

Girdi zaten normalize metindir (ilk token dışındaki rakam blokları silinmiş). Ek olarak:
- 6+ rakam içeren her token (TCKN, IBAN, kart/hesap no, telefon) ilk token olsa da düşer; TR ile başlayan IBAN düşer.
- E-posta benzeri token düşer.
- Karşı taraf bir şirket/kurum değilse kişi kabul edilir: metinde geçtiği yer [KISI] olur, kendisi gönderilmez.
"""
from __future__ import annotations

import re

from .normalizer import normalize

_IBAN = re.compile(r"^TR\d{2}")
_EMAIL = re.compile(r"@")
PERSON = "[KISI]"

# Tüzel kişi / kurum belirteçleri (normalize yazım). Biri geçiyorsa karşı taraf kişi sayılmaz.
ORG_TOKENS = {
    "AS", "A.S", "A.S.", "AS.", "LTD", "LTD.", "STI", "STI.", "LIMITED", "SIRKETI", "SIRKET", "TIC", "TIC.", "SAN",
    "SAN.", "TICARET", "SANAYI", "HOLDING", "KOOP", "KOOPERATIFI", "VAKFI", "VAKIF", "DERNEGI", "BELEDIYESI",
    "BELEDIYE", "MUD", "MUDURLUGU", "BASKANLIGI", "BAKANLIGI", "KURUMU", "BANKASI", "BANK", "YONETIMI", "SITESI",
    "UNIVERSITESI", "OKULU", "KOLEJI", "YURDU", "HASTANESI", "ECZANESI", "ELEKTRIK", "DAGITIM", "TEKNOLOJI",
    "YAZILIM", "GIDA", "MAGAZACILIK", "PAZARLAMA", "YAYINCILIK", "AJANSI", "TASARIM", "INSAAT", "OTOMOTIV",
    "SIGORTA", "EMLAK", "TURIZM", "LOJISTIK", "KARGO", "ENERJI", "TELEKOM", "ILETISIM", "INC", "LLC", "GMBH",
    "IGDAS", "ISKI", "IZSU", "ASKI", "SGK",
}


def is_organization(counterparty: str | None) -> bool:
    tokens = normalize(counterparty).split()
    return any(t in ORG_TOKENS for t in tokens)


def _safe_token(token: str) -> bool:
    if sum(ch.isdigit() for ch in token) >= 6:
        return False
    if _IBAN.match(token) or _EMAIL.search(token):
        return False
    return True


def mask(description: str | None, counterparty: str | None) -> tuple[str, str | None]:
    """(LLM'e gidecek açıklama, gidecek karşı taraf ya da None)."""
    text = normalize(description)
    cp = normalize(counterparty)
    send_cp: str | None = None
    if cp:
        if is_organization(cp):
            send_cp = cp
        else:
            text = re.sub(rf"(?<!\S){re.escape(cp)}(?!\S)", PERSON, text)
            # Ad ve soyad ayrı ayrı da geçebilir ("SELIN" ... "AKSOY").
            for part in cp.split():
                if len(part) > 1:
                    text = re.sub(rf"(?<!\S){re.escape(part)}(?!\S)", PERSON, text)
            text = re.sub(rf"({re.escape(PERSON)} )+{re.escape(PERSON)}", PERSON, text)
    text = " ".join(t for t in text.split() if _safe_token(t))
    if send_cp is not None:
        send_cp = " ".join(t for t in send_cp.split() if _safe_token(t)) or None
    return text, send_cp
