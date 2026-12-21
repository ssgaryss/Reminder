$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

# Draw at 4x on a 256-unit canvas so small taskbar icons keep smooth edges.
function New-MoonFrame([int]$size) {
    $source = [Drawing.Bitmap]::new(4 * $size, 4 * $size)
    $g = [Drawing.Graphics]::FromImage($source)
    $tile = [Drawing.Drawing2D.GraphicsPath]::new()
    $moon = [Drawing.Drawing2D.GraphicsPath]::new()
    $star = [Drawing.Drawing2D.GraphicsPath]::new()
    $sky = [Drawing.Drawing2D.LinearGradientBrush]::new(
        [Drawing.Rectangle]::new(0, 0, 256, 256),
        [Drawing.Color]::FromArgb(34, 32, 78), [Drawing.Color]::FromArgb(91, 90, 184), 65)
    $gold = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(255, 236, 185))
    $frame = [Drawing.Bitmap]::new($size, $size)
    $output = [Drawing.Graphics]::FromImage($frame)
    $png = [IO.MemoryStream]::new()
    try {
        $g.ScaleTransform($size / 64, $size / 64)
        $g.SmoothingMode = 'AntiAlias'
        $tile.AddArc(4, 4, 112, 112, 180, 90)
        $tile.AddArc(140, 4, 112, 112, 270, 90)
        $tile.AddArc(140, 140, 112, 112, 0, 90)
        $tile.AddArc(4, 140, 112, 112, 90, 90)
        $tile.CloseFigure()
        $g.FillPath($sky, $tile)

        $moon.AddBezier(102, 47, 68, 57, 43, 88, 43, 127)
        $moon.AddBezier(43, 127, 43, 174, 81, 212, 128, 212)
        $moon.AddBezier(128, 212, 166, 212, 199, 187, 210, 151)
        $moon.AddBezier(210, 151, 212, 147, 209, 145, 206, 146)
        $moon.AddBezier(206, 146, 158, 169, 99, 135, 99, 81)
        $moon.AddBezier(99, 81, 99, 68, 102, 58, 107, 51)
        $moon.AddBezier(107, 51, 109, 47, 106, 45, 102, 47)
        $g.FillPath($gold, $moon)

        $star.AddBezier(171, 40, 177, 70, 180, 74, 208, 82)
        $star.AddBezier(208, 82, 180, 90, 177, 94, 171, 124)
        $star.AddBezier(171, 124, 165, 94, 162, 90, 134, 82)
        $star.AddBezier(134, 82, 162, 74, 165, 70, 171, 40)
        $g.FillPath($gold, $star)

        $output.InterpolationMode = 'HighQualityBicubic'
        $output.PixelOffsetMode = 'HighQuality'
        $output.DrawImage($source, 0, 0, $size, $size)
        $frame.Save($png, [Drawing.Imaging.ImageFormat]::Png)
        return ,$png.ToArray()
    } finally {
        foreach ($object in $png, $output, $frame, $sky, $gold, $tile, $moon, $star, $g, $source) {
            $object.Dispose()
        }
    }
}

$sizes = 16, 24, 32, 48, 64, 128, 256
$frames = foreach ($size in $sizes) { New-MoonFrame $size }
$file = [IO.File]::Create((Join-Path $PSScriptRoot '..\Moon.ico'))
$writer = [IO.BinaryWriter]::new($file)
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $side = $sizes[$i] % 256  # ICO encodes the 256px frame as 0.
        $writer.Write([byte[]]($side, $side, 0, 0))
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([int]$frames[$i].Length)
        $writer.Write([int]$offset)
        $offset += $frames[$i].Length
    }
    foreach ($frame in $frames) { $writer.Write([byte[]]$frame) }
} finally {
    $writer.Dispose()
}
