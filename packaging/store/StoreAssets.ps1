# Render the project's own application icon at the required Windows sizes.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Root,
    [Parameter(Mandatory)][string]$Payload,
    [Parameter(Mandatory)][string]$Listing
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$assetDir = Join-Path $Payload 'Assets'
New-Item -ItemType Directory -Path $assetDir, $Listing -Force | Out-Null
$ico = [Drawing.Icon]::new((Join-Path $Root 'SignalWatch.ico'), 256, 256)
$source = $ico.ToBitmap()
function Write-StoreIcon([string]$Target, [int]$Pixels) {
    $bitmap = [Drawing.Bitmap]::new($Pixels, $Pixels, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    try {
        $graphics.Clear([Drawing.Color]::Transparent)
        $graphics.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $graphics.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $graphics.DrawImage($source, [Drawing.Rectangle]::new(0, 0, $Pixels, $Pixels))
        $bitmap.Save($Target, [Drawing.Imaging.ImageFormat]::Png)
    } finally {
        $graphics.Dispose()
        $bitmap.Dispose()
    }
}
try {
    Write-StoreIcon (Join-Path $assetDir 'Square44x44Logo.png') 44
    Write-StoreIcon (Join-Path $assetDir 'Square150x150Logo.png') 150
    Write-StoreIcon (Join-Path $assetDir 'StoreLogo.png') 50
    Write-StoreIcon (Join-Path $Listing 'SignalWatchPlus-300.png') 300
} finally { $source.Dispose(); $ico.Dispose() }

# Keep original screenshots intact. Check the desktop listing constraints.
$index = 0
foreach ($shot in 'overview','workspace','evidence','reports','replay','impact') {
    $file = Join-Path $Root "docs\$shot.png"
    if (!(Test-Path -LiteralPath $file -PathType Leaf)) {
        if ($shot -in 'replay','impact') { continue }
        throw "Missing listing screenshot $file."
    }
    $image = [Drawing.Image]::FromFile($file)
    try {
        if ($image.Width -lt 1366 -or $image.Height -lt 768 -or $image.Width -gt 3840 -or
            $image.Height -gt 2160 -or (Get-Item -LiteralPath $file).Length -gt 50MB) {
            throw "Review the dimensions or file size of $file."
        }
    } finally { $image.Dispose() }
    $index++
    Copy-Item -LiteralPath $file -Destination (Join-Path $Listing ("{0:00}-{1}.png" -f $index,$shot))
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Listing.md') -Destination $Listing
