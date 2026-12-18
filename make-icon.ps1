# Draws the ThumbKey icon at multiple sizes and writes a PNG-backed Windows icon.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$images = @()
foreach ($size in 16, 20, 24, 32, 40, 48, 64, 128, 256) {
    $bitmap = New-Object System.Drawing.Bitmap $size, $size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $dark = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 24, 37, 55))
    $accent = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 48, 207, 186))
    $white = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 238, 246, 252))
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $mouse = New-Object System.Drawing.Drawing2D.GraphicsPath
    if ($size -le 24) {
        # Optically simplified, pixel-snapped layout for small icon slots (16, 20, 24 px).
        $d = [int][Math]::Max(4, [Math]::Round($size * 0.36))
        $path.AddArc(0, 0, $d, $d, 180, 90)
        $path.AddArc(($size - $d), 0, $d, $d, 270, 90)
        $path.AddArc(($size - $d), ($size - $d), $d, $d, 0, 90)
        $path.AddArc(0, ($size - $d), $d, $d, 90, 90)
        $path.CloseFigure()
        $g.FillPath($dark, $path)

        $pad = if ($size -le 18) { 2 } else { 3 }
        $splitW = if ($size -le 20) { 1 } else { 2 }
        $mw = [int][Math]::Round($size * 0.50)
        if (($mw % 2) -ne ($splitW % 2)) { $mw += 1 }
        $mh = $size - 2 * $pad
        $mx = $size - $mw - $pad
        $my = $pad
        $mouse.AddArc($mx, $my, $mw, $mw, 180, 180)
        $mouse.AddArc($mx, ($my + $mh - $mw), $mw, $mw, 0, 180)
        $mouse.CloseFigure()
        $g.FillPath($white, $mouse)

        $splitX = $mx + [int](($mw - $splitW) / 2)
        $hy = $my + [int][Math]::Round($mh * 0.42)
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::None
        $g.FillRectangle($dark, $splitX, $my, $splitW, ($hy - $my))
        $g.FillRectangle($dark, $mx, $hy, $mw, 1)
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias

        $gap = if ($size -le 18) { 1.1 } else { 1.4 }
        $bw = [int][Math]::Round($size * 0.30)
        $bh = [int][Math]::Round($size * 0.42)
        $bx = [int][Math]::Max(1, [Math]::Round($size * 0.08))
        $by = $my + [int][Math]::Round($mh * 0.38)
        $g.FillEllipse($dark, [float]($bx - $gap), [float]($by - $gap), [float]($bw + 2 * $gap), [float]($bh + 2 * $gap))
        $g.FillEllipse($accent, [float]$bx, [float]$by, [float]$bw, [float]$bh)
    } else {
        $g.ScaleTransform(($size / 256.0), ($size / 256.0))
        $path.AddArc(16, 16, 56, 56, 180, 90)
        $path.AddArc(184, 16, 56, 56, 270, 90)
        $path.AddArc(184, 184, 56, 56, 0, 90)
        $path.AddArc(16, 184, 56, 56, 90, 90)
        $path.CloseFigure()
        $g.FillPath($dark, $path)
        $mouse.AddArc(97, 38, 94, 94, 180, 180)
        $mouse.AddArc(97, 112, 94, 94, 0, 180)
        $mouse.CloseFigure()
        $g.FillPath($white, $mouse)
        $g.FillRectangle($dark, 141, 39, 6, 55)
        $g.FillRectangle($dark, 98, 91, 92, 6)
        $g.FillRectangle($dark, 135, 61, 18, 42)
        $g.FillEllipse($accent, 135, 60, 18, 29)
        # Separate turquoise thumb button on the left side with a dark outline.
        $g.FillEllipse($dark, 48, 99, 73, 94)
        $g.FillEllipse($accent, 58, 109, 53, 74)
    }
    $stream = New-Object System.IO.MemoryStream
    $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
    $bytes = $stream.ToArray()
    $images += ,@{ Size = $size; Bytes = $bytes }
    if ($size -eq 256) {
        [System.IO.File]::WriteAllBytes((Join-Path $PSScriptRoot 'ThumbKey.png'), $bytes)
    }
    $stream.Dispose()
    $mouse.Dispose()
    $path.Dispose()
    $dark.Dispose()
    $accent.Dispose()
    $white.Dispose()
    $g.Dispose()
    $bitmap.Dispose()
}
$file = [System.IO.File]::Create((Join-Path $PSScriptRoot 'ThumbKey.ico'))
$writer = New-Object System.IO.BinaryWriter $file
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$images.Count)
    $offset = 6 + 16 * $images.Count
    foreach ($image in $images) {
        $dimension = [byte]($image.Size % 256)
        $writer.Write($dimension)
        $writer.Write($dimension)
        $writer.Write([byte]0)
        $writer.Write([byte]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([uint32]$image.Bytes.Length)
        $writer.Write([uint32]$offset)
        $offset += $image.Bytes.Length
    }
    foreach ($image in $images) { $writer.Write([byte[]]$image.Bytes) }
} finally { $writer.Dispose(); $file.Dispose() }
