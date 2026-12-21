<#
.SYNOPSIS
  Builds artifacts\store\HaloDesk.msix for the Microsoft Store.

.DESCRIPTION
  Publishes HaloDesk self-contained for win-x64, draws the logos from the app icon, fills in the manifest from identity.json
  and packs it. The package is unsigned: the Store signs it after the upload.

  identity.json must hold the values from Partner Center (Product management > Product identity). Raise Version for every
  upload; its last part stays 0.

  To try the package on this PC, turn on Developer Mode (Windows Settings > System > For developers), then run
    Add-AppxPackage -Register artifacts\store\stage\AppxManifest.xml

.EXAMPLE
  ./build/store/build-msix.ps1
#>
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$out = Join-Path $root 'artifacts\store'
$stage = Join-Path $out 'stage'
$msix = Join-Path $out 'HaloDesk.msix'

$id = Get-Content (Join-Path $PSScriptRoot 'identity.json') -Raw -Encoding UTF8 | ConvertFrom-Json
if ($id.Version -notmatch '^[1-9]\d*\.\d+\.\d+\.0$') { throw 'Version must look like 1.2.3.0: the Store needs a first part above 0 and a last part of 0.' }

$sdk = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin" -Directory |
    Where-Object { $_.Name -match '^10\.' -and (Test-Path (Join-Path $_.FullName 'x64\makeappx.exe')) } |
    Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
if (-not $sdk) { throw 'The Windows SDK (makeappx.exe) is not installed.' }
$tools = Join-Path $sdk.FullName 'x64'

if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
$version = $id.Version -replace '\.0$', ''
dotnet publish (Join-Path $root 'src\HaloDesk.App\HaloDesk.App.csproj') -c Release -r win-x64 --self-contained true "-p:Version=$version" -o $stage
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed ($LASTEXITCODE)" }
Get-ChildItem $stage -File | Where-Object { $_.Extension -eq '.pdb' -or $_.Name -like 'HaloDesk*.xml' } | Remove-Item

# Logos, from the 256 px picture in the app icon
Add-Type -AssemblyName System.Drawing
$assets = New-Item -ItemType Directory -Force (Join-Path $stage 'Assets')
$bytes = [IO.File]::ReadAllBytes((Join-Path $root 'src\HaloDesk.App\Assets\HaloDesk.ico'))
$count = [BitConverter]::ToUInt16($bytes, 4)
$entry = 0..($count - 1) | ForEach-Object { 6 + 16 * $_ } | Where-Object { $bytes[$_] -eq 0 } | Select-Object -First 1
$png = New-Object IO.MemoryStream (, [byte[]]$bytes[[BitConverter]::ToInt32($bytes, $entry + 12)..([BitConverter]::ToInt32($bytes, $entry + 12) + [BitConverter]::ToInt32($bytes, $entry + 8) - 1)])
$icon = [Drawing.Image]::FromStream($png)
function New-Logo([string]$name, [int]$width, [int]$height, [double]$fill) {
    $bitmap = New-Object Drawing.Bitmap $width, $height
    $g = [Drawing.Graphics]::FromImage($bitmap)
    $g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'
    $side = [int]([Math]::Min($width, $height) * $fill)
    $g.DrawImage($icon, [int](($width - $side) / 2), [int](($height - $side) / 2), $side, $side)
    $g.Dispose()
    $bitmap.Save((Join-Path $assets $name), [Drawing.Imaging.ImageFormat]::Png)
    $bitmap.Dispose()
}
foreach ($scale in 100, 200) {
    $f = $scale / 100
    New-Logo "StoreLogo.scale-$scale.png" (50 * $f) (50 * $f) 1
    New-Logo "Square44x44Logo.scale-$scale.png" (44 * $f) (44 * $f) 1
    New-Logo "Square150x150Logo.scale-$scale.png" (150 * $f) (150 * $f) 0.7
    New-Logo "Wide310x150Logo.scale-$scale.png" (310 * $f) (150 * $f) 0.7
}
foreach ($size in 16, 24, 32, 48, 256) {
    New-Logo "Square44x44Logo.targetsize-$size.png" $size $size 1
    New-Logo "Square44x44Logo.targetsize-${size}_altform-unplated.png" $size $size 1
}
$icon.Dispose()

# Manifest
$manifest = Get-Content (Join-Path $PSScriptRoot 'AppxManifest.template.xml') -Raw -Encoding UTF8
foreach ($key in 'IdentityName', 'Publisher', 'PublisherDisplayName', 'DisplayName', 'Version') {
    $manifest = $manifest.Replace("{{$key}}", [Security.SecurityElement]::Escape([string]$id.$key))
}
[IO.File]::WriteAllText((Join-Path $stage 'AppxManifest.xml'), $manifest, (New-Object Text.UTF8Encoding $false))

# Index of the logo sizes, then the package. makeappx checks the manifest.
$config = Join-Path $out 'priconfig.xml'
& "$tools\makepri.exe" createconfig /cf $config /dq en-US /o | Out-Null
if ($LASTEXITCODE -ne 0) { throw "makepri createconfig failed ($LASTEXITCODE)" }
& "$tools\makepri.exe" new /pr $stage /cf $config /of (Join-Path $stage 'resources.pri') /mn (Join-Path $stage 'AppxManifest.xml') /o | Out-Null
if ($LASTEXITCODE -ne 0) { throw "makepri failed ($LASTEXITCODE)" }
& "$tools\makeappx.exe" pack /d $stage /p $msix /o | Out-Null
if ($LASTEXITCODE -ne 0) { throw "makeappx failed ($LASTEXITCODE)" }

if ($id.IdentityName -like '*PLACEHOLDER*') { Write-Warning 'identity.json still has a placeholder name: the Store will reject this package.' }
Write-Host ("{0} ({1:N0} MB), {2} {3}" -f $msix, ((Get-Item $msix).Length / 1MB), $id.IdentityName, $id.Version)
