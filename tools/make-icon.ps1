param(
    [string]$OutputPath = (Join-Path $PSScriptRoot '..\assets\app.ico'),
    [string]$PreviewPath = (Join-Path $PSScriptRoot '..\artifacts\icon-preview.png')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$OutputPath = [System.IO.Path]::GetFullPath($OutputPath)
$PreviewPath = [System.IO.Path]::GetFullPath($PreviewPath)

function New-RoundedPath([single]$x, [single]$y, [single]$w, [single]$h, [single]$r) {
    $d = $r * 2
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

function New-IconBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.Clear([System.Drawing.Color]::Transparent)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $scale = $size / 256.0
    $g.ScaleTransform($scale, $scale)

    $badge = New-RoundedPath 8 8 240 240 56
    $bgRect = New-Object System.Drawing.RectangleF 8, 8, 240, 240
    $bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush $bgRect, ([System.Drawing.Color]::FromArgb(255, 30, 54, 49)), ([System.Drawing.Color]::FromArgb(255, 10, 22, 24)), 55.0
    $g.FillPath($bg, $badge)
    $bg.Dispose()
    $border = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(95, 143, 245, 211)), 5.0
    $border.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
    $g.DrawPath($border, $badge)
    $border.Dispose()
    $badge.Dispose()

    # The soft inner glow sits behind the hollow controller glyph.
    $glowPath = New-Object System.Drawing.Drawing2D.GraphicsPath
    $glowPath.AddEllipse(46, 60, 164, 142)
    $glow = New-Object System.Drawing.Drawing2D.PathGradientBrush $glowPath
    $glow.CenterColor = [System.Drawing.Color]::FromArgb(24, 122, 235, 201)
    $glow.SurroundColors = @([System.Drawing.Color]::FromArgb(0, 122, 235, 201))
    $g.FillEllipse($glow, 46, 60, 164, 142)
    $glow.Dispose()
    $glowPath.Dispose()

    $glyph = New-Object System.Drawing.Drawing2D.GraphicsPath
    $glyph.StartFigure()
    $glyph.AddBezier(97, 89, 79, 89, 66, 97, 53, 114)
    $glyph.AddBezier(53, 114, 39, 131, 29, 156, 23, 181)
    $glyph.AddBezier(23, 181, 17, 208, 38, 226, 60, 216)
    $glyph.AddBezier(60, 216, 76, 209, 87, 193, 99, 181)
    $glyph.AddBezier(99, 181, 109, 170, 117, 167, 128, 167)
    $glyph.AddBezier(128, 167, 139, 167, 147, 170, 157, 181)
    $glyph.AddBezier(157, 181, 169, 193, 180, 209, 196, 216)
    $glyph.AddBezier(196, 216, 218, 226, 239, 208, 233, 181)
    $glyph.AddBezier(233, 181, 227, 156, 217, 131, 203, 114)
    $glyph.AddBezier(203, 114, 190, 97, 177, 89, 159, 89)
    $glyph.CloseFigure()

    $glyphPen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255, 150, 246, 214)), 17.0
    $glyphPen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
    $glyphPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $glyphPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $g.DrawPath($glyphPen, $glyph)
    $glyphPen.Dispose()
    $glyph.Dispose()

    # D-pad plus.
    $ink = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(240, 207, 251, 237)), 10.0
    $ink.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $ink.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $g.DrawLine($ink, 83, 133, 83, 160)
    $g.DrawLine($ink, 69.5, 146.5, 96.5, 146.5)
    # Face buttons.
    $dot = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(240, 207, 251, 237))
    $g.FillEllipse($dot, 166, 127, 13, 13)
    $g.FillEllipse($dot, 182, 143, 13, 13)
    $dot.Dispose()
    $ink.Dispose()

    $g.Dispose()
    return ,$bmp
}

function Convert-ToIconDib([System.Drawing.Bitmap]$bmp) {
    $size = $bmp.Width
    $rowBytes = $size * 4
    $rect = New-Object System.Drawing.Rectangle 0, 0, $size, $size
    $data = $bmp.LockBits($rect, [System.Drawing.Imaging.ImageLockMode]::ReadOnly, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $xor = [byte[]]::new($rowBytes * $size)
    try {
        for ($y = 0; $y -lt $size; $y++) {
            $src = [IntPtr]::Add($data.Scan0, [int]($y * $data.Stride))
            $dest = [int](($size - 1 - $y) * $rowBytes)
            [Runtime.InteropServices.Marshal]::Copy($src, $xor, $dest, $rowBytes)
        }
    }
    finally {
        $bmp.UnlockBits($data)
    }

    $maskStride = [int]([Math]::Floor(($size + 31) / 32) * 4)
    $and = [byte[]]::new($maskStride * $size)
    for ($y = 0; $y -lt $size; $y++) {
        for ($x = 0; $x -lt $size; $x++) {
            if ($xor[$y * $rowBytes + $x * 4 + 3] -lt 128) {
                $index = $y * $maskStride + [Math]::Floor($x / 8)
                $and[$index] = $and[$index] -bor (1 -shl (7 - ($x -band 7)))
            }
        }
    }

    $stream = New-Object System.IO.MemoryStream
    $writer = New-Object System.IO.BinaryWriter $stream
    $writer.Write([UInt32]40)
    $writer.Write([Int32]$size)
    $writer.Write([Int32]($size * 2))
    $writer.Write([UInt16]1)
    $writer.Write([UInt16]32)
    $writer.Write([UInt32]0)
    $writer.Write([UInt32]($xor.Length + $and.Length))
    $writer.Write([Int32]0)
    $writer.Write([Int32]0)
    $writer.Write([UInt32]0)
    $writer.Write([UInt32]0)
    $writer.Write($xor)
    $writer.Write($and)
    $writer.Flush()
    $bytes = $stream.ToArray()
    $writer.Dispose()
    $stream.Dispose()
    return ,$bytes
}

$sizes = @(16, 20, 24, 32, 40, 48, 64, 128, 256)
$frames = @()
foreach ($size in $sizes) {
    $bmp = New-IconBitmap $size
    $dib = Convert-ToIconDib $bmp
    $frames += ,@($size, $dib)
    if ($size -eq 256) {
        [System.IO.Directory]::CreateDirectory([System.IO.Path]::GetDirectoryName($PreviewPath)) | Out-Null
        $bmp.Save($PreviewPath, [System.Drawing.Imaging.ImageFormat]::Png)
    }
    $bmp.Dispose()
}

$outDir = [System.IO.Path]::GetDirectoryName($OutputPath)
[System.IO.Directory]::CreateDirectory($outDir) | Out-Null
$fs = [System.IO.File]::Open($OutputPath, [System.IO.FileMode]::Create, [System.IO.FileAccess]::Write)
$writer = New-Object System.IO.BinaryWriter $fs
$writer.Write([UInt16]0)
$writer.Write([UInt16]1)
$writer.Write([UInt16]$frames.Count)
$offset = 6 + 16 * $frames.Count
foreach ($frame in $frames) {
    $size = [int]$frame[0]
    $bytes = [byte[]]$frame[1]
    $encoded = if ($size -eq 256) { [byte]0 } else { [byte]$size }
    $writer.Write($encoded)
    $writer.Write($encoded)
    $writer.Write([byte]0)
    $writer.Write([byte]0)
    $writer.Write([UInt16]1)
    $writer.Write([UInt16]32)
    $writer.Write([UInt32]$bytes.Length)
    $writer.Write([UInt32]$offset)
    $offset += $bytes.Length
}
foreach ($frame in $frames) {
    $writer.Write([byte[]]$frame[1])
}
$writer.Flush()
$writer.Dispose()
$fs.Dispose()

Write-Host "Wrote $OutputPath with $($frames.Count) DIB frames; preview: $PreviewPath"
