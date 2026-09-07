# Aggiorna la copia INSTALLATA del server con il codice del repository.
#
#   powershell -File tools\dev-deploy.ps1
#   powershell -File tools\dev-deploy.ps1 -NoRestart
#
# Perche' esiste: l'avvio automatico al login rilancia sempre
# %LOCALAPPDATA%\MonitorExtender\MonitorExtender.Server.exe, che non si aggiorna da sola
# quando si compila nel repository. Il 26 agosto 2026 quella copia e' rimasta ferma alla
# build del 10 agosto per due settimane, e le Fasi A/B/C del secondo schermo sembravano
# non funzionare: si stava testando un eseguibile diverso da quello appena scritto.
#
# publish-server.ps1 non copre questo caso — prepara l'archivio da allegare a una release,
# non il redeploy locale. Qui si ferma il processo, si compila, si sostituisce l'eseguibile
# e si riparte.
param(
    [string]$Runtime = "win-x64",
    # Lascia il server fermo invece di rilanciarlo (utile prima di --probe o --compare, che
    # vanno misurati senza una seconda cattura concorrente in esecuzione).
    [switch]$NoRestart
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root "src\MonitorExtender.Server\MonitorExtender.Server.csproj"
$installed = Join-Path $env:LOCALAPPDATA "MonitorExtender\MonitorExtender.Server.exe"
$staging = Join-Path $env:TEMP "MonitorExtender-dev-deploy"

if (-not (Test-Path $installed)) {
    Write-Host "Nessuna copia installata in $installed" -ForegroundColor Red
    Write-Host "Installa prima il programma, oppure usa direttamente la build del repository." -ForegroundColor Yellow
    exit 1
}

$before = (Get-Item $installed).LastWriteTime
Write-Host "Copia installata: $($before.ToString('yyyy-MM-dd HH:mm'))" -ForegroundColor DarkGray

# Il file e' bloccato finche' il processo gira, e il compito pianificato lo rilancia solo
# al login: fermarlo qui non lo fa ripartire alle spalle dello script.
$running = Get-Process -Name "MonitorExtender.Server" -ErrorAction SilentlyContinue
if ($running) {
    Write-Host "Fermo il server in esecuzione (PID $($running.Id -join ', '))..." -ForegroundColor Cyan
    $running | Stop-Process -Force
    $running | Wait-Process -Timeout 10 -ErrorAction SilentlyContinue
}

# Uscire dal processo non basta: Windows rilascia l'handle dell'immagine un istante dopo, e
# la copia fallirebbe con "file in uso" proprio mentre il processo non esiste piu'. Si aspetta
# che il file sia davvero scrivibile invece di indovinare una pausa fissa.
function Wait-Unlocked([string]$path, [int]$seconds = 15) {
    $deadline = (Get-Date).AddSeconds($seconds)
    while ((Get-Date) -lt $deadline) {
        try {
            $stream = [System.IO.File]::Open($path, 'Open', 'Write', 'None')
            $stream.Close()
            return $true
        } catch {
            Start-Sleep -Milliseconds 250
        }
    }
    return $false
}

Remove-Item $staging -Recurse -Force -ErrorAction SilentlyContinue

Write-Host "Compilazione..." -ForegroundColor Cyan
dotnet publish $project `
    --configuration Release `
    --runtime $Runtime `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    --output $staging | Out-Null

if ($LASTEXITCODE -ne 0) {
    Write-Host "Compilazione fallita: la copia installata non e' stata toccata." -ForegroundColor Red
    exit 1
}

if (-not (Wait-Unlocked $installed)) {
    Write-Host "L'eseguibile installato resta bloccato da un altro processo." -ForegroundColor Red
    Write-Host "Controlla che non ci sia una seconda copia in esecuzione, poi rilancia." -ForegroundColor Yellow
    exit 1
}

Copy-Item (Join-Path $staging "MonitorExtender.Server.exe") $installed -Force

$after = Get-Item $installed
Write-Host ""
Write-Host "Aggiornata." -ForegroundColor Green
"  {0}" -f $installed
"  {0:yyyy-MM-dd HH:mm}  ({1:N1} MB)" -f $after.LastWriteTime, ($after.Length / 1MB)

if (-not $NoRestart) {
    Start-Process $installed
    Write-Host ""
    Write-Host "Server riavviato. Controlla http://localhost:8080/info per confermare" -ForegroundColor Cyan
    Write-Host "che stia girando davvero la build appena compilata." -ForegroundColor Cyan
} else {
    Write-Host ""
    Write-Host "Server lasciato fermo (-NoRestart)." -ForegroundColor Yellow
}
