# Draws the ThumbKey icon at multiple sizes and writes a PNG-backed Windows icon.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$images = @()
foreach ($size in 16, 20, 24, 32, 40, 48, 64, 128, 256) {
    $bitmap = New-Object System.Drawing.Bitmap $size, $size
    $g = [System.Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.ScaleTransform(($size / 256.0), ($size / 256.0))
    $dark = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 24, 37, 55))
    $accent = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 48, 207, 186))
    $white = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 232, 242, 250))
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $path.AddArc(16, 16, 56, 56, 180, 90)
    $path.AddArc(184, 16, 56, 56, 270, 90)
    $path.AddArc(184, 184, 56, 56, 0, 90)
    $path.AddArc(16, 184, 56, 56, 90, 90)
    $path.CloseFigure()
    $g.FillPath($dark, $path)
    $mouse = New-Object System.Drawing.Drawing2D.GraphicsPath
    $mouse.AddArc(65, 38, 94, 94, 180, 180)
    $mouse.AddArc(65, 112, 94, 94, 0, 180)
    $mouse.CloseFigure()
    $g.FillPath($white, $mouse)
    $g.FillRectangle($dark, 109, 39, 6, 55)
    $g.FillRectangle($dark, 66, 91, 92, 6)
    $g.FillRectangle($dark, 103, 61, 18, 42)
    $g.FillEllipse($accent, 103, 60, 18, 29)
    # Separate turquoise side key with a dark outline at tray sizes.
    $g.FillEllipse($dark, 135, 99, 73, 94)
    $g.FillEllipse($accent, 145, 109, 53, 74)
    $stream = New-Object System.IO.MemoryStream
    $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
    $images += ,@{ Size = $size; Bytes = $stream.ToArray() }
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
