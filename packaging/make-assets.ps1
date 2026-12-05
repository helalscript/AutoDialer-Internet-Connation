<#
.SYNOPSIS
  Generates the MSIX / Microsoft Store logo PNGs in packaging\Assets.

.DESCRIPTION
  Draws the AutoDialer mark (blue circle with a white Wi-Fi signal) as vector
  graphics at every size the Store asks for, so each PNG is sharp.
  The output is committed to the repo; rerun this only when the logo changes.
  To use your own artwork instead, replace the PNGs and keep the same file names.
#>
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$out = Join-Path $PSScriptRoot 'Assets'
New-Item -ItemType Directory -Force $out | Out-Null
Get-ChildItem $out -Filter *.png | Remove-Item

$blue = [Drawing.Color]::FromArgb(255, 34, 140, 220)

# Draws the mark with diameter $d, centered at ($cx, $cy)
function Draw-Mark([Drawing.Graphics]$g, [double]$cx, [double]$cy, [double]$d) {
    $r = $d / 2
    $brush = New-Object Drawing.SolidBrush $blue
    $g.FillEllipse($brush, [single]($cx - $r), [single]($cy - $r), [single]$d, [single]$d)
    $brush.Dispose()

    $pen = New-Object Drawing.Pen ([Drawing.Color]::White), ([single]($d * 0.075))
    $pen.StartCap = [Drawing.Drawing2D.LineCap]::Round
    $pen.EndCap = [Drawing.Drawing2D.LineCap]::Round
    $oy = $cy + $d * 0.2              # signal origin (the dot)
    foreach ($k in 0.17, 0.29, 0.41) {
        $a = $d * $k
        $g.DrawArc($pen, [single]($cx - $a), [single]($oy - $a), [single](2 * $a), [single](2 * $a), 225, 90)
    }
    $pen.Dispose()
    $dot = $d * 0.065
    $g.FillEllipse([Drawing.Brushes]::White, [single]($cx - $dot), [single]($oy - $dot), [single](2 * $dot), [single](2 * $dot))
}

# $scale = how big the mark is relative to the shorter side of the image
function Save-Logo([string]$name, [int]$w, [int]$h, [double]$scale) {
    $bmp = New-Object Drawing.Bitmap $w, $h, ([Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([Drawing.Color]::Transparent)
    Draw-Mark $g ($w / 2) ($h / 2) ([Math]::Min($w, $h) * $scale)
    $g.Dispose()
    $bmp.Save((Join-Path $out $name), [Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
}

foreach ($s in 100, 200, 400) {
    $f = $s / 100
    Save-Logo "Square44x44Logo.scale-$s.png"   (44 * $f)  (44 * $f)  0.92
    Save-Logo "Square150x150Logo.scale-$s.png" (150 * $f) (150 * $f) 0.60
    Save-Logo "Wide310x150Logo.scale-$s.png"   (310 * $f) (150 * $f) 0.60
    Save-Logo "StoreLogo.scale-$s.png"         (50 * $f)  (50 * $f)  0.92
}
# taskbar / Start menu list / Settings > Apps icons
foreach ($t in 16, 24, 32, 48, 256) {
    Save-Logo "Square44x44Logo.targetsize-$t.png" $t $t 0.92
    Save-Logo "Square44x44Logo.targetsize-${t}_altform-unplated.png" $t $t 0.92
}

Write-Host "Wrote $((Get-ChildItem $out -Filter *.png).Count) PNGs to $out"
