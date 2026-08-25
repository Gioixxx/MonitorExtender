# Genera l'immagine di anteprima social del repository GitHub (1280x640).
#
#   powershell -File tools\build-social-preview.ps1
#
# Va caricata a mano: Settings del repo -> General -> Social preview. GitHub non espone
# un'API per farlo, quindi non puo' essere automatizzato oltre la generazione del file.
# Stesso stile disegnato da codice di tools\store-assets.ps1 e tools\build-icon.ps1.
param(
    [string]$OutputDir
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing

if (-not $OutputDir) {
    $OutputDir = Join-Path (Split-Path -Parent $PSScriptRoot) "docs\store"
}
New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null

# Gli stessi valori di android/app/src/main/res/values/colors.xml
$bezel  = [System.Drawing.Color]::FromArgb(0x0F, 0x13, 0x18)
$panel  = [System.Drawing.Color]::FromArgb(0x17, 0x1D, 0x24)
$rule   = [System.Drawing.Color]::FromArgb(0x2A, 0x33, 0x3D)
$signal = [System.Drawing.Color]::FromArgb(0xF2, 0xA3, 0x3C)
$ink    = [System.Drawing.Color]::FromArgb(0xE7, 0xEC, 0xF2)
$inkDim = [System.Drawing.Color]::FromArgb(0x8B, 0x95, 0xA3)

function Draw-Monitor($g, $x, $y, $size) {
    $bodyW = $size
    $bodyH = [int]($size * 0.66)
    $radius = [int]($size * 0.06)

    $body = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $radius * 2
    $body.AddArc($x, $y, $d, $d, 180, 90)
    $body.AddArc(($x + $bodyW - $d), $y, $d, $d, 270, 90)
    $body.AddArc(($x + $bodyW - $d), ($y + $bodyH - $d), $d, $d, 0, 90)
    $body.AddArc($x, ($y + $bodyH - $d), $d, $d, 90, 90)
    $body.CloseFigure()

    $panelBrush = New-Object System.Drawing.SolidBrush($panel)
    $rulePen = New-Object System.Drawing.Pen($rule, [float]($size * 0.016))
    $g.FillPath($panelBrush, $body)
    $g.DrawPath($rulePen, $body)

    $inset = [int]($size * 0.07)
    $screenBrush = New-Object System.Drawing.SolidBrush($signal)
    $g.FillRectangle($screenBrush, ($x + $inset), ($y + $inset), ($bodyW - 2 * $inset), ($bodyH - 2 * $inset))

    $neckW = [int]($size * 0.10)
    $neckH = [int]($size * 0.10)
    $g.FillRectangle($panelBrush, ($x + ($bodyW - $neckW) / 2), ($y + $bodyH), $neckW, $neckH)
    $baseW = [int]($size * 0.34)
    $baseH = [int]($size * 0.045)
    $g.FillRectangle($panelBrush, ($x + ($bodyW - $baseW) / 2), ($y + $bodyH + $neckH), $baseW, $baseH)

    $body.Dispose(); $panelBrush.Dispose(); $rulePen.Dispose(); $screenBrush.Dispose()
}

$w = 1280; $h = 640
$bmp = New-Object System.Drawing.Bitmap($w, $h, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = 'AntiAlias'
$g.TextRenderingHint = 'ClearTypeGridFit'
$g.Clear($bezel)

$signalBrush = New-Object System.Drawing.SolidBrush($signal)
$g.FillRectangle($signalBrush, 0, 0, 12, $h)

Draw-Monitor $g 96 200 300

$titleFont = New-Object System.Drawing.Font("Segoe UI Semibold", 56, [System.Drawing.FontStyle]::Regular)
$taglineFont = New-Object System.Drawing.Font("Segoe UI", 27, [System.Drawing.FontStyle]::Regular)
$capsFont = New-Object System.Drawing.Font("Consolas", 18, [System.Drawing.FontStyle]::Regular)

$inkBrush = New-Object System.Drawing.SolidBrush($ink)
$dimBrush = New-Object System.Drawing.SolidBrush($inkDim)

$g.DrawString("MonitorExtender", $titleFont, $inkBrush, 486, 224)
$g.DrawString("Il tuo tablet diventa lo schermo del PC", $taglineFont, $dimBrush, 492, 310)
$g.DrawString("CAVO USB  ·  WI-FI  ·  MOUSE  ·  OPEN SOURCE", $capsFont, $signalBrush, 494, 364)

$path = Join-Path $OutputDir "social-preview-1280x640.png"
$bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
"{0}  {1}x{2}  {3:N0} KB" -f (Split-Path -Leaf $path), $bmp.Width, $bmp.Height, ((Get-Item $path).Length / 1KB)

$titleFont.Dispose(); $taglineFont.Dispose(); $capsFont.Dispose()
$inkBrush.Dispose(); $dimBrush.Dispose(); $signalBrush.Dispose()
$g.Dispose(); $bmp.Dispose()
