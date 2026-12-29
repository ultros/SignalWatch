# Produce resolution-independent installer artwork from the same icon as the app.
param([Parameter(Mandatory)][string]$Root)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$icon = [Drawing.Icon]::new("$Root\SignalWatch.ico", 128, 128)
$canvas = [Drawing.Bitmap]::new(492, 942, [Drawing.Imaging.PixelFormat]::Format24bppRgb)
$header = [Drawing.Bitmap]::new(128,128, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g = [Drawing.Graphics]::FromImage($canvas)
$gSmall = [Drawing.Graphics]::FromImage($header)
$bounds = [Drawing.Rectangle]::new(0, 0, $canvas.Width, $canvas.Height)
$gradient = [Drawing.Drawing2D.LinearGradientBrush]::new($bounds,
    [Drawing.Color]::FromArgb(9, 18, 28), [Drawing.Color]::FromArgb(9, 52, 65), [single]35)
$grid = [Drawing.Pen]::new([Drawing.Color]::FromArgb(26, 92, 208, 226), 1)
$ring = [Drawing.Pen]::new([Drawing.Color]::FromArgb(72, 52, 213, 207), 2)
$dot = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(48, 227, 204))
try {
    $g.SmoothingMode = 'AntiAlias'
    $g.FillRectangle($gradient, $bounds)
    for ($i = 6; $i -lt 942; $i += 40) {
        $g.DrawLine($grid, $i, 0, $i, 942)
        $g.DrawLine($grid, 0, $i, 492, $i)
    }
    for ($r = 100; $r -lt 700; $r += 68) {
        $g.DrawEllipse($ring, (246 - $r), (406 - $r), (2 * $r), (2 * $r))
    }
    foreach ($point in @(@(168, -33), @(236, 139), @(304, 79), @(372, -109))) {
        $a = $point[1] * [Math]::PI / 180
        $x = [int](246 + $point[0] * [Math]::Cos($a))
        $y = [int](406 + $point[0] * [Math]::Sin($a))
        $g.FillEllipse($dot, ($x - 5), ($y - 5), 10, 10)
        $g.DrawEllipse($ring, ($x - 14), ($y - 14), 28, 28)
    }
    $g.DrawIcon($icon, 182, 342)
    $gSmall.DrawIcon($icon, 0, 0)
    $canvas.Save("$Root\artifacts\wizard.bmp", [Drawing.Imaging.ImageFormat]::Bmp)
    $header.Save("$Root\artifacts\wizard-small.png", [Drawing.Imaging.ImageFormat]::Png)
}
finally {
    foreach ($obj in $g, $gSmall, $canvas, $header, $icon, $gradient, $ring, $dot, $grid) {
        $obj.Dispose()
    }
}
