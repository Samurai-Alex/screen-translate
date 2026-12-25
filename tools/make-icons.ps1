# Draws assets\app.ico and assets\paused.ico: two cards, the source letter behind and the translated one in front.
# Run it again only when the drawing changes; the .ico files are kept in git.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$assets = Join-Path (Split-Path $PSScriptRoot) 'assets'
$sizes = 16, 20, 24, 32, 40, 48, 64, 256
# Windows expects the largest picture as PNG and the small ones as plain bitmaps.
$pngFrom = 256
$ink = [Drawing.Color]::FromArgb(46, 43, 40)
$palettes = @{
    app    = @{ back = [Drawing.Color]::FromArgb(226, 208, 172); front = [Drawing.Color]::FromArgb(156, 175, 136) }
    paused = @{ back = [Drawing.Color]::FromArgb(176, 170, 162); front = [Drawing.Color]::FromArgb(128, 122, 114) }
}
$backLetter = [string][char]0x6587   # the CJK sign for "writing"
$frontLetter = 'A'
# Shares of the icon side.
$card = 0.62; $corner = 0.14; $gap = 0.04; $letter = 0.72; $letterDrop = 0.02

function New-RoundedPath($x, $y, $w, $h, $r) {
    $p = New-Object Drawing.Drawing2D.GraphicsPath; $d = 2 * $r
    $p.AddArc($x, $y, $d, $d, 180, 90); $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90); $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure(); $p
}

function Add-Letter($g, $text, $fontName, $px, $x, $y, $side) {
    $font = New-Object Drawing.Font $fontName, $px, ([Drawing.FontStyle]::Bold), ([Drawing.GraphicsUnit]::Pixel)
    $format = New-Object Drawing.StringFormat; $format.Alignment = 'Center'; $format.LineAlignment = 'Center'
    $brush = New-Object Drawing.SolidBrush $ink
    $g.DrawString($text, $font, $brush, (New-Object Drawing.RectangleF $x, $y, $side, $side), $format)
    $font.Dispose(); $brush.Dispose(); $format.Dispose()
}

function New-Picture($s, $palette) {
    $bitmap = New-Object Drawing.Bitmap $s, $s, ([Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode = 'AntiAlias'; $g.TextRenderingHint = 'AntiAliasGridFit'; $g.PixelOffsetMode = 'HighQuality'
    $c = $s * $card; $r = $s * $corner; $o = $s - $c; $cut = $s * $gap
    $brush = New-Object Drawing.SolidBrush $palette.back
    $g.FillPath($brush, (New-RoundedPath 0 0 $c $c $r)); $brush.Dispose()
    Add-Letter $g $backLetter 'Microsoft YaHei UI' ($c * $letter) 0 ($c * $letterDrop) $c
    # A clear gap around the front card keeps the two apart at 16 px.
    $g.CompositingMode = 'SourceCopy'
    $clear = New-Object Drawing.SolidBrush ([Drawing.Color]::Transparent)
    $g.FillPath($clear, (New-RoundedPath ($o - $cut) ($o - $cut) ($c + $cut) ($c + $cut) $r)); $clear.Dispose()
    $g.CompositingMode = 'SourceOver'
    $brush = New-Object Drawing.SolidBrush $palette.front
    $g.FillPath($brush, (New-RoundedPath $o $o $c $c $r)); $brush.Dispose()
    Add-Letter $g $frontLetter 'Segoe UI' ($c * $letter) $o ($o + $c * $letterDrop) $c
    $g.Dispose(); $bitmap
}

function Get-PngBytes($bitmap) {
    $stream = New-Object IO.MemoryStream
    $bitmap.Save($stream, [Drawing.Imaging.ImageFormat]::Png); $stream.ToArray()
}

# The picture as an icon bitmap: header with doubled height, rows bottom-up, then an empty 1-bit mask (alpha does the work).
function Get-DibBytes($bitmap) {
    $s = $bitmap.Width
    $data = $bitmap.LockBits((New-Object Drawing.Rectangle 0, 0, $s, $s), 'ReadOnly', 'Format32bppArgb')
    $rows = New-Object byte[] ($s * $s * 4)
    for ($y = 0; $y -lt $s; $y++) {
        [Runtime.InteropServices.Marshal]::Copy([IntPtr]::Add($data.Scan0, ($s - 1 - $y) * $data.Stride), $rows, $y * $s * 4, $s * 4)
    }
    $bitmap.UnlockBits($data)
    $maskRow = [int][Math]::Ceiling($s / 32) * 4
    $stream = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $stream
    $w.Write([int]40); $w.Write([int]$s); $w.Write([int]($s * 2)); $w.Write([int16]1); $w.Write([int16]32)
    $w.Write([int]0); $w.Write([int]($rows.Length + $maskRow * $s)); $w.Write([int]0); $w.Write([int]0); $w.Write([int]0); $w.Write([int]0)
    $w.Write($rows); $w.Write((New-Object byte[] ($maskRow * $s)))
    $stream.ToArray()
}

New-Item -ItemType Directory -Force $assets | Out-Null
foreach ($name in $palettes.Keys) {
    $images = foreach ($s in $sizes) {
        $bitmap = New-Picture $s $palettes[$name]
        $bytes = if ($s -ge $pngFrom) { Get-PngBytes $bitmap } else { Get-DibBytes $bitmap }
        $bitmap.Dispose()
        , @($s, $bytes)
    }
    $stream = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $stream
    $w.Write([int16]0); $w.Write([int16]1); $w.Write([int16]$images.Count)
    $offset = 6 + 16 * $images.Count
    foreach ($image in $images) {
        # A side of 256 is written as 0.
        $side = [byte]($image[0] % 256)
        $w.Write($side); $w.Write($side); $w.Write([byte]0); $w.Write([byte]0); $w.Write([int16]1); $w.Write([int16]32)
        $w.Write([int]$image[1].Length); $w.Write([int]$offset)
        $offset += $image[1].Length
    }
    foreach ($image in $images) { $w.Write([byte[]]$image[1]) }
    [IO.File]::WriteAllBytes((Join-Path $assets "$name.ico"), $stream.ToArray())
    "saved $name.ico"
}
