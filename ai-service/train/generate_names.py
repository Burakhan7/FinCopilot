"""Bir kerelik: Gemini ile kategori başına gerçekçi işyeri adları üretir → data/augment_names.csv.

Çıktı repoya girer; eğitim bu dosyayı okur ve LLM'e bağlı değildir (deterministik). Yeniden üretmek dosyayı
değiştirir: model sürümü de değişir, değerlendirme tekrar çalıştırılmalı.

    cd ai-service
    $env:GEMINI_API_KEY = "..."
    python -m train.generate_names                 # → data/augment_names.csv
    python -m train.generate_names --per-category 80 --model gemini-3.5-flash-lite

Gemini'ye yalnızca kategori adları ve açıklamaları gider; kullanıcı verisi gitmez.
Elle setle (holdout) normalize adı birebir aynı çıkan adlar atılır ve sayısı yazdırılır (eğitim/test kesişimi 0).
Geçici hatalarda (429, 5xx) bekleyip tekrar dener; her kategoriden sonra dosyaya yazar, yarıda kalırsa aynı
komut kaldığı yerden devam eder (baştan üretmek için --fresh).
"""
from __future__ import annotations

import argparse
import csv
import json
import os
import sys
import time
from pathlib import Path

from app.categories import CATEGORIES
from app.features import text_of
from app.normalizer import normalize
from train import dataset
from train.augment import NAMES

# Ad üretilecek kategoriler: işyerinde alışverişle oluşanlar (fatura kurumları ve transferler hariç).
TARGETS = {
    "market": "süpermarket, bakkal, kasap, manav, şarküteri, kuruyemişçi",
    "yeme-icme": "restoran, kafe, kebapçı, pastane, fırın, büfe, fast food, yemek siparişi",
    "akaryakit": "akaryakıt istasyonu, LPG/otogaz",
    "ulasim": "taksi, otopark, şehir içi ulaşım kartı, otobüs firması, vapur, scooter, otoyol",
    "giyim": "giyim mağazası, ayakkabı, çanta, butik, spor giyim",
    "elektronik": "elektronik mağazası, telefoncu, bilgisayar, beyaz eşya",
    "saglik-kozmetik": "eczane, hastane, klinik, diş hekimi, optik, kozmetik, kuaför, berber",
    "eglence": "sinema, tiyatro, konser/bilet, oyun salonu, bowling, müze, dijital oyun mağazası",
    "ev-yasam": "mobilya, ev tekstili, nalbur/yapı market, çiçekçi, züccaciye, dekorasyon",
    "seyahat": "otel, pansiyon, tur şirketi, havayolu, araç kiralama, seyahat acentesi",
    "abonelik": "dijital abonelik (video, müzik, yazılım, bulut), spor salonu üyeliği",
    "egitim": "kırtasiye, kitabevi, kurs, dershane, okul, üniversite, online eğitim",
    "diger": "kargo, noter, veteriner, pet shop, terzi, oto yıkama, kuyumcu, bağış, sigorta",
}

PROMPT = """Türkiye'deki banka kartı ekstrelerinde görünen işyeri adlarına benzeyen {n} farklı işyeri adı üret.
Kategori: {name} ({desc}).
Kurallar:
- Büyük harf, Türkçe karakter yok (I, S, G, U, O, C kullan). Yalnızca harf, rakam, boşluk, nokta, *, &, -.
- Gerçekçi karışım: yaklaşık üçte biri tanınmış zincir/marka, kalanı yerel küçük işletme adı
  ("YILDIZ PASTANESI", "OZKAN KASAP", "GUNES ECZANESI" gibi); bazıları LTD STI / A.S. ekli,
  bazıları sanal POS biçiminde ("IYZICO*...", "PAYTR*...").
- Kişi adı tek başına olmasın; her ad bir işletme olsun. Şube no, ilçe adı ekleme.
- Her ad farklı olsun."""

SCHEMA = {"type": "array", "items": {"type": "string"}}


def generate(client, types, model: str, category: str, n: int) -> list[str]:
    name = next(c.name for c in CATEGORIES if c.slug == category)
    response = client.models.generate_content(
        model=model,
        contents=PROMPT.format(n=n, name=name, desc=TARGETS[category]),
        config=types.GenerateContentConfig(
            temperature=0.9, response_mime_type="application/json", response_json_schema=SCHEMA),
    )
    names = json.loads(response.text)
    return [x for x in names if isinstance(x, str)]


RETRYABLE = {429, 500, 502, 503, 504}
WAITS = [10, 20, 40, 60, 60]  # saniye; 503 "yoğunluk" ve 429 kota hataları geçicidir
FIELDS = ["category", "name", "model"]
sleep = time.sleep  # testler değiştirir


def generate_with_retry(client, types, genai_errors, model: str, category: str, n: int) -> list[str]:
    for attempt in range(len(WAITS) + 1):
        try:
            return generate(client, types, model, category, n)
        except genai_errors.APIError as exc:
            if exc.code not in RETRYABLE or attempt == len(WAITS):
                raise
            print(f"  {category}: {exc.code} geçici hata, {WAITS[attempt]} sn sonra tekrar ({attempt + 1}/{len(WAITS)})")
        except json.JSONDecodeError:
            if attempt == len(WAITS):
                raise
            print(f"  {category}: yanıt JSON değil, {WAITS[attempt]} sn sonra tekrar")
        sleep(WAITS[attempt])
    raise AssertionError("ulaşılamaz")


def write(path: Path, rows: list[dict]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    tmp = path.with_suffix(".tmp")
    with tmp.open("w", encoding="utf-8", newline="") as f:
        w = csv.DictWriter(f, fieldnames=FIELDS, lineterminator="\n")
        w.writeheader()
        w.writerows(rows)
    tmp.replace(path)


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description="Gemini ile işyeri adı listesi üretir (bir kerelik).")
    ap.add_argument("--per-category", type=int, default=80)
    ap.add_argument("--model", default=os.environ.get("AI_LLM_MODEL", "gemini-3.5-flash-lite"))
    ap.add_argument("--out", type=Path, default=NAMES)
    ap.add_argument("--fresh", action="store_true", help="var olan dosyayı yok say, baştan üret")
    args = ap.parse_args(argv)

    key = os.environ.get("GEMINI_API_KEY")
    if not key:
        print("GEMINI_API_KEY tanımlı değil.", file=sys.stderr)
        return 2
    from google import genai
    from google.genai import errors as genai_errors
    from google.genai import types

    client = genai.Client(api_key=key)
    holdout = {text_of(r["description"], None) for r in dataset.load(dataset.HOLDOUT)}

    # Kaldığı yerden devam: dosyada olan kategoriler tekrar üretilmez (her kategoriden sonra yazılır).
    rows: list[dict] = []
    if args.out.exists() and not args.fresh:
        with args.out.open(encoding="utf-8", newline="") as f:
            rows = [r for r in csv.DictReader(f) if r["category"] in TARGETS]
    done = {r["category"] for r in rows}
    if done:
        print(f"Devam: {len(done)} kategori dosyada var ({', '.join(sorted(done))}).")
    seen = {normalize(r["name"]) for r in rows}
    dropped_holdout = 0

    for category in TARGETS:
        if category in done:
            continue
        try:
            names = generate_with_retry(client, types, genai_errors, args.model, category, args.per_category)
        except genai_errors.APIError as exc:
            print(f"Gemini hatası ({category}, model {args.model}): {exc.code} {exc.message}", file=sys.stderr)
            if exc.code == 404:
                print("Model adı için: --model <ad> ya da $env:AI_LLM_MODEL.", file=sys.stderr)
            print(f"Tamamlanan {len(done)} kategori {args.out} dosyasında; aynı komutla kaldığı yerden devam eder.",
                  file=sys.stderr)
            return 1
        except json.JSONDecodeError:
            print(f"Gemini yanıtı JSON değil ({category}); aynı komutla tekrar dene.", file=sys.stderr)
            return 1
        kept = 0
        for raw in names:
            norm = normalize(raw)
            if not norm or norm in seen:
                continue
            if norm in holdout:
                dropped_holdout += 1
                continue
            seen.add(norm)
            rows.append({"category": category, "name": raw.strip().upper(), "model": args.model})
            kept += 1
        done.add(category)
        write(args.out, rows)
        print(f"{category}: {kept}/{len(names)}")

    print(f"{len(rows)} ad -> {args.out} (bu çalıştırmada elle setle aynı olduğu için atılan: {dropped_holdout})")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
