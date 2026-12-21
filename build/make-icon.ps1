<#
.SYNOPSIS
    Draws the HaloDesk icon (src/HaloDesk.App/Assets/HaloDesk.ico): a blue tile with the eight-slice halo ring, one slice lit.
.DESCRIPTION
    Renders each size separately (16-256 px) so the small ones stay crisp, and packs them as PNG frames into one .ico.
    Run from the repository root: ./build/make-icon.ps1
#>
param([string]$Output = (Join-Path $PSScriptRoot '..\src\HaloDesk.App\Assets\HaloDesk.ico'))

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

function New-Frame([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)
    $s = [double]$size

    # Tile: rounded square, deep blue to azure.
    $pad = [Math]::Max(0.5, $s * 0.03)
    $r = $s * 0.22
    $tile = New-Object System.Drawing.Drawing2D.GraphicsPath
    $w = $s - 2 * $pad
    $tile.AddArc($pad, $pad, 2 * $r, 2 * $r, 180, 90)
    $tile.AddArc($pad + $w - 2 * $r, $pad, 2 * $r, 2 * $r, 270, 90)
    $tile.AddArc($pad + $w - 2 * $r, $pad + $w - 2 * $r, 2 * $r, 2 * $r, 0, 90)
    $tile.AddArc($pad, $pad + $w - 2 * $r, 2 * $r, 2 * $r, 90, 90)
    $tile.CloseFigure()
    $rect = New-Object System.Drawing.RectangleF 0, 0, $s, $s
    $fill = New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect, ([System.Drawing.Color]::FromArgb(255, 0x1E, 0x3A, 0x8A)), ([System.Drawing.Color]::FromArgb(255, 0x00, 0x8C, 0xE8)), 45.0
    $g.FillPath($fill, $tile)

    # Halo: eight slices around the center (one ring at 16 px, where gaps would blur), the 12 o'clock slice lit.
    $cx = $s / 2; $cy = $s / 2
    $outer = $s * 0.38; $inner = $s * 0.21
    $gap = if ($size -le 16) { 0 } elseif ($size -le 32) { 7 } else { 5 }
    $white = [System.Drawing.Color]::FromArgb(235, 255, 255, 255)
    $lit = [System.Drawing.Color]::FromArgb(255, 0xFF, 0xC8, 0x3D)
    for ($i = 0; $i -lt 8; $i++) {
        $start = -90 - 22.5 + $i * 45 + $gap / 2
        $sweep = 45 - $gap
        $p = New-Object System.Drawing.Drawing2D.GraphicsPath
        $p.AddArc($cx - $outer, $cy - $outer, 2 * $outer, 2 * $outer, $start, $sweep)
        $p.AddArc($cx - $inner, $cy - $inner, 2 * $inner, 2 * $inner, $start + $sweep, -$sweep)
        $p.CloseFigure()
        $color = if ($i -eq 0) { $lit } else { $white }
        $b = New-Object System.Drawing.SolidBrush $color
        $g.FillPath($b, $p)
        $b.Dispose(); $p.Dispose()
    }

    # Center dot.
    $dot = $s * 0.09
    $b = New-Object System.Drawing.SolidBrush $white
    $g.FillEllipse($b, $cx - $dot, $cy - $dot, 2 * $dot, 2 * $dot)
    $b.Dispose(); $fill.Dispose(); $tile.Dispose(); $g.Dispose()

    $ms = New-Object System.IO.MemoryStream
    if ($size -ge 256) {
        $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png) # Vista+ reads PNG frames; only the big one needs the savings.
    }
    else {
        # Classic 32-bit DIB frame: BITMAPINFOHEADER (height doubled for the mask), bottom-up BGRA rows, then an empty AND mask.
        $wr = New-Object System.IO.BinaryWriter $ms
        $wr.Write([uint32]40); $wr.Write([int32]$size); $wr.Write([int32]($size * 2)); $wr.Write([uint16]1); $wr.Write([uint16]32)
        $wr.Write([uint32]0); $wr.Write([uint32]0); $wr.Write([int32]0); $wr.Write([int32]0); $wr.Write([uint32]0); $wr.Write([uint32]0)
        for ($y = $size - 1; $y -ge 0; $y--) {
            for ($x = 0; $x -lt $size; $x++) {
                $c = $bmp.GetPixel($x, $y)
                $wr.Write([byte]$c.B); $wr.Write([byte]$c.G); $wr.Write([byte]$c.R); $wr.Write([byte]$c.A)
            }
        }
        $maskRow = [int]([Math]::Ceiling($size / 32.0) * 4)
        $wr.Write((New-Object byte[] ($maskRow * $size)))
        $wr.Flush()
    }

    $bmp.Dispose()
    return , $ms.ToArray()
}

$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$frames = foreach ($size in $sizes) { , (New-Frame $size) }

# ICO: ICONDIR, one ICONDIRENTRY per frame, then the PNG data.
$out = New-Object System.IO.MemoryStream
$wr = New-Object System.IO.BinaryWriter $out
$wr.Write([uint16]0); $wr.Write([uint16]1); $wr.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $dim = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }
    $wr.Write([byte]$dim); $wr.Write([byte]$dim); $wr.Write([byte]0); $wr.Write([byte]0)
    $wr.Write([uint16]1); $wr.Write([uint16]32)
    $wr.Write([uint32]$frames[$i].Length); $wr.Write([uint32]$offset)
    $offset += $frames[$i].Length
}
foreach ($f in $frames) { $wr.Write($f) }
$wr.Flush()

New-Item -ItemType Directory -Force (Split-Path $Output) | Out-Null
[System.IO.File]::WriteAllBytes((Resolve-Path -LiteralPath (Split-Path $Output)).Path + '\' + (Split-Path $Output -Leaf), $out.ToArray())
Write-Host "Wrote $Output ($($sizes -join ', ') px)"
