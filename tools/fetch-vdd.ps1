# Scarica ed estrae Virtual Driver Control (VirtualDrivers, MIT, firmato SignPath) per
# includerlo come componente opzionale dell'installer: e' il driver che fa apparire il
# tablet come un vero secondo monitor esteso, non scritto da noi (servirebbe la firma
# WHQL/EV di un Indirect Display Driver, sproporzionata per questo progetto).
#
#   powershell -File tools\fetch-vdd.ps1
#
# Idempotente: se third_party\vdd contiene gia' l'eseguibile atteso, non riscarica nulla.
# Richiamato da tools\build-installer.ps1 prima di compilare l'installer. Il binario non
# e' mai committato nel repository (~165 MB estratto): resta in third_party\, ignorato da
# git come dist\.
param(
    [string]$Version = "25.7.23"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$destination = Join-Path $root "third_party\vdd"
$exe = Join-Path $destination "VDD Control.exe"

if (Test-Path $exe) {
    Write-Host "Virtual Driver Control gia' presente in $destination, nessun download." -ForegroundColor Green
    exit 0
}

# URL e hash pinnati alla release 25.7.23 (github.com/VirtualDrivers/Virtual-Display-Driver).
# Aggiornare entrambi insieme se si cambia -Version: l'hash sbagliato blocca il download,
# di proposito, invece di installare in silenzio un file diverso da quello verificato qui.
$url = "https://github.com/VirtualDrivers/Virtual-Display-Driver/releases/download/$Version/VDD.Control.$Version.zip"
$expectedSha256 = "A701F2272E9FCF382849B24F913C6DD07597B3B1116525F2E90182F019609154"

$zip = Join-Path $env:TEMP "VDD.Control.$Version.zip"
Write-Host "Scaricamento Virtual Driver Control $Version (~71 MB)..." -ForegroundColor Cyan
Invoke-WebRequest -Uri $url -OutFile $zip

$actualSha256 = (Get-FileHash -Path $zip -Algorithm SHA256).Hash
if ($actualSha256 -ne $expectedSha256) {
    Remove-Item $zip -Force
    Write-Host "SHA256 non corrisponde: atteso $expectedSha256, ottenuto $actualSha256." -ForegroundColor Red
    Write-Host "Download interrotto per sicurezza: il file scaricato non viene usato." -ForegroundColor Red
    exit 1
}
Write-Host "  [ok] SHA256 verificato" -ForegroundColor Green

Remove-Item $destination -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force -Path $destination | Out-Null
Expand-Archive -Path $zip -DestinationPath $destination -Force
Remove-Item $zip -Force

# I simboli di debug non servono a chi installa il driver, e pesano piu' del necessario.
Get-ChildItem $destination -Filter "*.pdb" -Recurse | Remove-Item -Force

if (-not (Test-Path $exe)) {
    Write-Host "Estrazione riuscita ma 'VDD Control.exe' non trovato: la struttura dello zip e' cambiata rispetto a quella prevista." -ForegroundColor Red
    exit 1
}

$size = (Get-ChildItem $destination -Recurse -File | Measure-Object -Property Length -Sum).Sum
Write-Host ("Fatto: {0} ({1:N0} MB)" -f $destination, ($size / 1MB)) -ForegroundColor Green
