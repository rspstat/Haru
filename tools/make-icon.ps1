# src/Haru/Assets/haru.ico 생성 (System.Drawing 만 사용)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

function New-RoundRect([single]$x, [single]$y, [single]$w, [single]$h, [single]$r) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    $path
}

function New-IconBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.PixelOffsetMode = 'HighQuality'
    $s = $size / 64.0

    $bg = New-Object System.Drawing.SolidBrush([System.Drawing.ColorTranslator]::FromHtml('#4F7CFF'))
    $white = [System.Drawing.Brushes]::White
    $accent = New-Object System.Drawing.SolidBrush([System.Drawing.ColorTranslator]::FromHtml('#FFC940'))

    $g.FillPath($bg, (New-RoundRect (2*$s) (2*$s) (60*$s) (60*$s) (15*$s)))
    # 달력 종이
    $g.FillPath($white, (New-RoundRect (12*$s) (16*$s) (40*$s) (36*$s) (7*$s)))
    $g.FillRectangle($bg, [single](12*$s), [single](25*$s), [single](40*$s), [single](2.5*$s))
    # 고리
    $g.FillPath($white, (New-RoundRect (20*$s) (10*$s) (5*$s) (10*$s) (2.5*$s)))
    $g.FillPath($white, (New-RoundRect (39*$s) (10*$s) (5*$s) (10*$s) (2.5*$s)))
    # 오늘(해)
    $g.FillEllipse($accent, [single](25*$s), [single](31*$s), [single](14*$s), [single](14*$s))

    $g.Dispose()
    $bmp
}

# 작은 크기는 32bpp DIB, 256 은 PNG (System.Drawing.Icon 호환)
function Get-IconImage([System.Drawing.Bitmap]$bmp) {
    $ms = New-Object System.IO.MemoryStream
    $size = $bmp.Width
    if ($size -ge 256) {
        $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        return ,$ms.ToArray()
    }
    $w = New-Object System.IO.BinaryWriter($ms)
    $w.Write([int]40); $w.Write([int]$size); $w.Write([int]($size * 2))
    $w.Write([int16]1); $w.Write([int16]32)
    foreach ($i in 1..6) { $w.Write([int]0) }
    for ($y = $size - 1; $y -ge 0; $y--) {
        for ($x = 0; $x -lt $size; $x++) { $w.Write($bmp.GetPixel($x, $y).ToArgb()) }
    }
    $maskStride = [int][math]::Floor(($size + 31) / 32) * 4
    $w.Write((New-Object byte[] ($maskStride * $size)))
    $w.Flush()
    ,$ms.ToArray()
}

$sizes = 16, 20, 24, 32, 40, 48, 64, 256
$images = foreach ($size in $sizes) {
    $bmp = New-IconBitmap $size
    [pscustomobject]@{ Size = $size; Data = (Get-IconImage $bmp) }
    $bmp.Dispose()
}

$out = Join-Path $PSScriptRoot '..\src\Haru\Assets\haru.ico'
New-Item -ItemType Directory -Force (Split-Path $out) | Out-Null
$stream = [System.IO.File]::Create($out)
$writer = New-Object System.IO.BinaryWriter($stream)
$writer.Write([int16]0); $writer.Write([int16]1); $writer.Write([int16]$images.Count)
$offset = 6 + 16 * $images.Count
foreach ($img in $images) {
    $dim = if ($img.Size -ge 256) { 0 } else { $img.Size }
    $writer.Write([byte]$dim); $writer.Write([byte]$dim); $writer.Write([byte]0); $writer.Write([byte]0)
    $writer.Write([int16]1); $writer.Write([int16]32)
    $writer.Write([int]$img.Data.Length); $writer.Write([int]$offset)
    $offset += $img.Data.Length
}
foreach ($img in $images) { $writer.Write([byte[]]$img.Data) }
$writer.Close()
"icon -> $((Resolve-Path $out).Path)"
