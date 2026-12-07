# Draws OmniTab's icons into src/OmniTab: OmniTab.ico (the exe's, and the tray's) and
# OmniTab-paused.ico (the tray's while paused). Run it again after changing the drawing, and
# commit the two files with it:
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/make-icons.ps1
# Windows PowerShell 5.1 and its System.Drawing; nothing to install.

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

# Every size Windows asks for, each drawn on whole pixels so its edges stay sharp: the tray's
# small icon at 100 % to 225 % scale (16 to 36 px), Explorer's and Task Manager's icons (32 to
# 64 px) and Explorer's large icons (256 px).
$sizes = 16, 20, 24, 28, 32, 36, 40, 48, 64, 256

# Windows blue, as Windows 11's own accent colour by default; mid grey while paused, seen on a
# dark taskbar and a light one.
$blue = [System.Drawing.Color]::FromArgb(0, 103, 192)
$grey = [System.Drawing.Color]::FromArgb(128, 128, 128)

function Round([double]$value) {
    [int][math]::Round($value, [MidpointRounding]::AwayFromZero)
}

function RoundedRectangle([double]$x, [double]$y, [double]$width, [double]$height, [double]$radius) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = [single](2 * $radius)
    $path.AddArc([single]$x, [single]$y, $d, $d, [single]180, [single]90)
    $path.AddArc([single]($x + $width - $d), [single]$y, $d, $d, [single]270, [single]90)
    $path.AddArc([single]($x + $width - $d), [single]($y + $height - $d), $d, $d, [single]0, [single]90)
    $path.AddArc([single]$x, [single]($y + $height - $d), $d, $d, [single]90, [single]90)
    $path.CloseFigure()
    , $path
}

# Three white tiles on a rounded square: a switcher. On a grid of 16 at 16 px: the square 12
# high, 2 from the top and bottom; the tiles half its height, 2 from its sides, 1 apart.
function Draw([int]$size, [System.Drawing.Color]$colour) {
    $bitmap = New-Object System.Drawing.Bitmap $size, $size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias

    # Whole numbers are pixel edges, not pixel centres.
    $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::Half

    $top = Round ($size / 8)
    $square = RoundedRectangle 0 $top $size ($size - 2 * $top) ($size / 8)
    $brush = New-Object System.Drawing.SolidBrush $colour
    $graphics.FillPath($brush, $square)

    # A pixel the grid can't share out evenly widens the middle tile; two widen the sides.
    $side = Round ($size / 8)
    $gap = [math]::Max(1, (Round ($size * 0.75 / 16)))
    $inner = $size - 2 * $side - 2 * $gap
    $width = [math]::Floor($inner / 3)
    $extra = $inner - 3 * $width
    $middleWidth = $width
    if ($extra -eq 1) { $middleWidth++ }
    if ($extra -eq 2) { $side++ }

    $tileTop = $top + (Round (($size - 2 * $top) / 4))
    $tileHeight = $size - 2 * $tileTop
    $white = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::White)
    $left = $side
    foreach ($tileWidth in $width, $middleWidth, $width) {
        if ($size -ge 48) {
            # Rounded corners where they show: Explorer's larger icons.
            $tile = RoundedRectangle $left $tileTop $tileWidth $tileHeight ($size / 32)
            $graphics.FillPath($white, $tile)
            $tile.Dispose()
        }
        else {
            $graphics.FillRectangle($white, $left, $tileTop, $tileWidth, $tileHeight)
        }

        $left += $tileWidth + $gap
    }

    $white.Dispose()
    $brush.Dispose()
    $square.Dispose()
    $graphics.Dispose()
    , $bitmap
}

# An icon image as Windows' classic format: a 32-bit bitmap, bottom row first, then a mask
# that marks the see-through pixels.
function BitmapBytes([System.Drawing.Bitmap]$bitmap) {
    $size = $bitmap.Width
    $area = New-Object System.Drawing.Rectangle 0, 0, $size, $size
    $locked = $bitmap.LockBits($area, [System.Drawing.Imaging.ImageLockMode]::ReadOnly, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $pixels = New-Object byte[] ($size * $size * 4)
    [System.Runtime.InteropServices.Marshal]::Copy($locked.Scan0, $pixels, 0, $pixels.Length)
    $bitmap.UnlockBits($locked)

    $maskRow = [int][math]::Ceiling($size / 32) * 4
    $stream = New-Object System.IO.MemoryStream
    $writer = New-Object System.IO.BinaryWriter $stream

    # BITMAPINFOHEADER; the height counts the mask too.
    $writer.Write([int]40)
    $writer.Write([int]$size)
    $writer.Write([int](2 * $size))
    $writer.Write([int16]1)
    $writer.Write([int16]32)
    $writer.Write([int]0)
    $writer.Write([int]($pixels.Length + $maskRow * $size))
    $writer.Write([int]0)
    $writer.Write([int]0)
    $writer.Write([int]0)
    $writer.Write([int]0)

    for ($row = $size - 1; $row -ge 0; $row--) {
        $writer.Write($pixels, $row * $size * 4, $size * 4)
    }

    for ($row = $size - 1; $row -ge 0; $row--) {
        $mask = New-Object byte[] $maskRow
        for ($x = 0; $x -lt $size; $x++) {
            if ($pixels[($row * $size + $x) * 4 + 3] -eq 0) {
                $mask[$x -shr 3] = $mask[$x -shr 3] -bor (0x80 -shr ($x -band 7))
            }
        }

        $writer.Write($mask)
    }

    $writer.Flush()
    , $stream.ToArray()
}

# An .ico file with every size: classic bitmaps, and PNG for 256 px as Windows' own icons have.
function Write-Icon([string]$path, [System.Drawing.Color]$colour) {
    $images = New-Object 'System.Collections.Generic.List[byte[]]'
    foreach ($size in $sizes) {
        $bitmap = Draw $size $colour
        if ($size -ge 256) {
            $png = New-Object System.IO.MemoryStream
            $bitmap.Save($png, [System.Drawing.Imaging.ImageFormat]::Png)
            $images.Add($png.ToArray())
        }
        else {
            $images.Add((BitmapBytes $bitmap))
        }

        $bitmap.Dispose()
    }

    $file = New-Object System.IO.MemoryStream
    $writer = New-Object System.IO.BinaryWriter $file

    # ICONDIR, then one ICONDIRENTRY per size (0 stands for 256).
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $writer.Write([byte]($sizes[$i] % 256))
        $writer.Write([byte]($sizes[$i] % 256))
        $writer.Write([byte]0)
        $writer.Write([byte]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([uint32]$images[$i].Length)
        $writer.Write([uint32]$offset)
        $offset += $images[$i].Length
    }

    foreach ($image in $images) {
        $writer.Write($image)
    }

    $writer.Flush()
    [System.IO.File]::WriteAllBytes($path, $file.ToArray())
    Write-Output "Wrote $path ($($file.Length) bytes)."
}

$folder = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\src\OmniTab'))
Write-Icon (Join-Path $folder 'OmniTab.ico') $blue
Write-Icon (Join-Path $folder 'OmniTab-paused.ico') $grey
