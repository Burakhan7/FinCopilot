<#
.SYNOPSIS
  Elle test için tüm ortamı başlatır: SQL Server ve ai-service (Docker) → migration → Mock HHS, Api, Worker (ayrı pencerelerde).

.EXAMPLE
  .\scripts\dev-baslat.ps1
  Sonra api\FinCopilot.http dosyasındaki istekleri sırayla gönder.

.EXAMPLE
  .\scripts\dev-baslat.ps1 -Sifirla
  Geliştirme veritabanını ve Mock HHS durumunu silip sıfırdan başlar (aynı TCKN ile tekrar denemek için).

.NOTES
  Docker Desktop açık olmalı. Kapatmak için açılan üç pencereyi kapat; SQL için: docker compose stop sqlserver
#>
param([switch]$Sifirla)

# Native komutlar (docker, dotnet) stderr'e ilerleme yazar; PS 5.1'de 'Stop' bunu hata sayar. Sonuçlar $LASTEXITCODE ile kontrol edilir.
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root

docker info *> $null
if ($LASTEXITCODE -ne 0) { throw 'Docker çalışmıyor. Docker Desktop''ı açıp tekrar dene.' }

# Önceki oturum açıksa kapat (pencereler, süreçler, portlar): betik tekrar çalıştırılabilir olsun.
Get-CimInstance Win32_Process -Filter "Name='powershell.exe'" |
    Where-Object { $_.CommandLine -match "WindowTitle = '(Mock HHS|FinCopilot Api|FinCopilot Worker)" } |
    ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
Get-Process FinCopilot.Api, FinCopilot.Worker -ErrorAction SilentlyContinue | Stop-Process -Force
foreach ($port in 8080, 8090) {
    Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue |
        ForEach-Object { Stop-Process -Id $_.OwningProcess -Force -ErrorAction SilentlyContinue }
}

Write-Host '1) SQL Server başlatılıyor...' -ForegroundColor Cyan
docker compose up -d sqlserver 2>&1 | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'SQL Server container başlatılamadı.' }
for ($i = 0; $i -lt 60; $i++) {
    if ((docker inspect -f '{{.State.Health.Status}}' fincopilot-sql) -eq 'healthy') { break }
    Start-Sleep 2
}

# ai-service (İP4-4): BERTurk eğitilmişse onu, yoksa imajda eğitilen TF-IDF'i kullanır. Anahtar her çalıştırmada yeni,
# yalnız bu oturumun ortam değişkenlerinde (container + Api/Worker pencereleri).
$env:MODEL_TARGET = if (Test-Path "$root\ai-service\models\berturk\fincopilot.json") { 'berturk' } else { 'tfidf' }
$env:AI_SERVICE_KEY = [guid]::NewGuid().ToString('N')
Write-Host "   ai-service başlatılıyor (model: $env:MODEL_TARGET)..." -ForegroundColor Cyan
docker compose up -d --build --force-recreate ai-service 2>&1 | Out-Null
if ($LASTEXITCODE -ne 0) { Write-Warning 'ai-service başlatılamadı: model adımı atlanır, kurallar çalışır.' }

Write-Host '2) Derleniyor ve veritabanı güncelleniyor...' -ForegroundColor Cyan
dotnet build api/FinCopilot.sln -v q -nologo
if ($LASTEXITCODE -ne 0) { throw 'Derleme başarısız.' }
if ($Sifirla) {
    Write-Host '   Sıfırlanıyor: FinCopilot veritabanı ve mock-hhs/mock_hhs.db siliniyor' -ForegroundColor Yellow
    dotnet ef database drop --force --project api/src/FinCopilot.Infrastructure --startup-project api/src/FinCopilot.Api --no-build
    if ($LASTEXITCODE -ne 0) { throw 'Veritabanı silinemedi.' }
    Remove-Item "$root\mock-hhs\mock_hhs.db" -ErrorAction SilentlyContinue
}
dotnet ef database update --project api/src/FinCopilot.Infrastructure --startup-project api/src/FinCopilot.Api --no-build
if ($LASTEXITCODE -ne 0) { throw 'Migration başarısız.' }

Write-Host '3) Servisler ayrı pencerelerde açılıyor...' -ForegroundColor Cyan
# Mock HHS: olayları Api'ye gönderir (2 sn'de bir tarar).
Start-Process powershell -WorkingDirectory "$root\mock-hhs" -ArgumentList '-NoExit', '-Command', @'
$Host.UI.RawUI.WindowTitle = 'Mock HHS :8090'
$env:MOCK_HHS_YOS_EVENT_URL = 'http://localhost:8080/olay-dinleme'
$env:MOCK_HHS_EVENT_TICK_SEC = '2'
.\.venv\Scripts\python.exe -m uvicorn app.main:app --port 8090
'@

# Api: mobil olmadığı için banka dönüşü Mock HHS'nin test sayfasına yönlenir (parametreler orada görünür).
Start-Process powershell -WorkingDirectory $root -ArgumentList '-NoExit', '-Command', @'
$Host.UI.RawUI.WindowTitle = 'FinCopilot Api :8080'
$env:Hhs__RedirectUri = 'http://localhost:8090/_mock/callback'
dotnet run --project api/src/FinCopilot.Api --no-build
'@

Start-Process powershell -WorkingDirectory $root -ArgumentList '-NoExit', '-Command', (@'
$Host.UI.RawUI.WindowTitle = 'FinCopilot Worker (Hangfire)'
$env:AiService__BaseUrl = 'http://localhost:8070/'
$env:AiService__Key = '{0}'
dotnet run --project api/src/FinCopilot.Worker --no-build
'@ -f $env:AI_SERVICE_KEY)

foreach ($u in 'http://localhost:8090/_mock/health', 'http://localhost:8080/health') {
    for ($i = 0; $i -lt 60; $i++) { try { Invoke-WebRequest $u -UseBasicParsing | Out-Null; break } catch { Start-Sleep 1 } }
}

Write-Host ''
Write-Host 'Hazır.' -ForegroundColor Green
Write-Host '  Api            http://localhost:8080   (istekler: api\FinCopilot.http)'
Write-Host '  Hangfire       http://localhost:8080/hangfire'
Write-Host "  ai-service     http://localhost:8070/health   (model: $env:MODEL_TARGET)"
Write-Host '  Mock HHS       http://localhost:8090/docs   · test kullanıcıları: /_mock/info'
Write-Host '  Banka uyg.     http://localhost:8090/banka-uygulamasi?hhsKod=9002   (ayrık GKD onayı)'
Write-Host '  Sahte SMS kodu Api penceresinde "[SAHTE SMS]" satırında (Development: hep 123456)'
Write-Host '  Mobil (web)    cd mobile; flutter run -d chrome --web-port 5555   (port 5555 şart: banka dönüş adresi)'
Write-Host '  Web            cd web; npm run dev   (http://localhost:3000; ilk kez: npm ci)'
