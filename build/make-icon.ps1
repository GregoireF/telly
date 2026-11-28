# Draws Telly's icon (src/Telly.App/Telly.ico and Images/icon-512.png): an amber "t" in Space Grotesk Bold on a dark
# rounded square. Run it again after changing the colours.
#
# Usage:
#   pwsh build/make-icon.ps1
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore, PresentationFramework, WindowsBase
$root = Split-Path $PSScriptRoot -Parent
$app = Join-Path $root 'src\Telly.App'
$fontDir = [Uri]((Join-Path $app 'Fonts') + '\')
$family = New-Object System.Windows.Media.FontFamily($fontDir, './#Space Grotesk')
$typeface = New-Object System.Windows.Media.Typeface($family, [System.Windows.FontStyles]::Normal, [System.Windows.FontWeights]::Bold, [System.Windows.FontStretches]::Normal)

function Render([int]$size) {
    $dv = New-Object System.Windows.Media.DrawingVisual
    $dc = $dv.RenderOpen()
    $bg = New-Object System.Windows.Media.LinearGradientBrush(
        [System.Windows.Media.Color]::FromRgb(0x1C, 0x1E, 0x24), [System.Windows.Media.Color]::FromRgb(0x08, 0x09, 0x0B), 90)
    $r = $size * 0.22
    $dc.DrawRoundedRectangle($bg, $null, (New-Object System.Windows.Rect(0, 0, $size, $size)), $r, $r)
    $amber = New-Object System.Windows.Media.SolidColorBrush([System.Windows.Media.Color]::FromRgb(0xFF, 0xB0, 0x20))
    $ft = New-Object System.Windows.Media.FormattedText('t', [Globalization.CultureInfo]::InvariantCulture,
        [System.Windows.FlowDirection]::LeftToRight, $typeface, ($size * 0.78), $amber, 1.0)
    # centre the glyph's ink box, not its line box
    $geo = $ft.BuildGeometry((New-Object System.Windows.Point(0, 0)))
    $b = $geo.Bounds
    $dx = ($size - $b.Width) / 2 - $b.X
    $dy = ($size - $b.Height) / 2 - $b.Y
    $dc.PushTransform((New-Object System.Windows.Media.TranslateTransform($dx, $dy)))
    $dc.DrawGeometry($amber, $null, $geo)
    $dc.Pop()
    $dc.Close()
    $bmp = New-Object System.Windows.Media.Imaging.RenderTargetBitmap($size, $size, 96, 96, [System.Windows.Media.PixelFormats]::Pbgra32)
    $bmp.Render($dv)
    $enc = New-Object System.Windows.Media.Imaging.PngBitmapEncoder
    $enc.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($bmp))
    $ms = New-Object IO.MemoryStream
    $enc.Save($ms)
    return , $ms.ToArray()
}

$sizes = 16, 24, 32, 48, 64, 128, 256
$pngs = foreach ($s in $sizes) { , (Render $s) }
# ICO container with PNG-compressed entries (supported since Windows Vista)
$out = New-Object IO.MemoryStream
$w = New-Object IO.BinaryWriter($out)
$w.Write([UInt16]0); $w.Write([UInt16]1); $w.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $len = $pngs[$i].Length
    $w.Write([byte]($(if ($s -ge 256) { 0 } else { $s }))); $w.Write([byte]($(if ($s -ge 256) { 0 } else { $s })))
    $w.Write([byte]0); $w.Write([byte]0); $w.Write([UInt16]1); $w.Write([UInt16]32)
    $w.Write([UInt32]$len); $w.Write([UInt32]$offset)
    $offset += $len
}
foreach ($p in $pngs) { $w.Write($p) }
$w.Flush()
[IO.File]::WriteAllBytes((Join-Path $app 'Telly.ico'), $out.ToArray())
[IO.File]::WriteAllBytes((Join-Path $app 'Images\icon-512.png'), (Render 512))
"Telly.ico ($($sizes -join ', ') px) and Images\icon-512.png written"
