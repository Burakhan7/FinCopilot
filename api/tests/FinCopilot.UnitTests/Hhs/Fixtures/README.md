# Mock HHS sözleşme fixture'ları

Gerçek `mock-hhs` sunucusundan alınmış yanıtlar (persona: Zeynep, 10000000382, Ege Bank 9002; tüm izinler).
`MockHhsDataTests` bunları `MockHhsClient` ile çözer. Mock HHS'nin yanıt şeması değişirse yeniden alınmalı:
rıza aç → sahte GKD'de onayla → token → her veri ucunu `PSU-Initiated: E` ile çağır.

| Dosya | Uç |
|---|---|
| `hesaplar.json` | `GET /hesaplar` |
| `bakiye.json` | `GET /bakiye` |
| `islemler.json` | `GET /hesaplar/{hspRef}/islemler` (30 gün; `X-Total-Count: 9`) |
| `kartlar.json` | `GET /kartlar` |
| `kart-detay.json` | `GET /kartlar/K9002-ZD-01/kart-detay` (Tablo 23, 17.12.2026) |
| `kart-detay-taksit.json` | `GET /kartlar/K9003-MK-01/kart-detay` (Mehmet, 9003; `donemTaksitTutarBilgisi` dolu) |
| `kart-detay-banka.json` | `GET /kartlar/K9003-MK-02/kart-detay` (Mehmet'in banka kartı; yalnız banka kartı alanları) |
| `kart-hareketleri.json` | `GET /kartlar/K9002-ZD-01/kart-hareketleri?donemDegeri=-1` (Tablo 25; taksit ve döviz örnekli; `X-Total-Count: 20`) |
| `kart-hareketleri-banka.json` | `GET /kartlar/K9003-MK-02/kart-hareketleri?donemDegeri=0` (banka kartı; `X-Total-Count: 2`) |
| `hata-ekstre-yok.json` | Kesilmemiş ekstre → `400 TR.OHVPS.Business.StatementNotCreated`. Mock'ta yalnız yeni kartta oluşur; gövde `mock-hhs/app/errors.py` biçiminde elle yazıldı |
| `hata-pencere.json` | 40 günlük pencere → `400 TR.OHVPS.Business.InvalidStartEndTime` |
