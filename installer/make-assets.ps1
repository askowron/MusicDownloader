<#
.SYNOPSIS
    Generuje bitmapy instalatora NSIS (ekran powitalny 164x314 oraz nagłówek 150x57) w stylu aplikacji.
#>
param([string]$OutDir = (Join-Path $PSScriptRoot 'assets'))

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

function New-RoundRect([single]$x, [single]$y, [single]$w, [single]$h, [single]$r) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

function Draw-AppIcon([System.Drawing.Graphics]$g, [single]$x, [single]$y, [single]$size) {
    $path = New-RoundRect $x $y $size $size ($size * 0.22)
    $rect = New-Object System.Drawing.RectangleF($x, $y, $size, $size)
    $brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush($rect, [System.Drawing.Color]::FromArgb(255, 255, 61, 104), [System.Drawing.Color]::FromArgb(255, 255, 138, 61), 45.0)
    $g.FillPath($brush, $path)

    $font = New-Object System.Drawing.Font('Segoe UI Symbol', [single]($size * 0.58), [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
    $sf = New-Object System.Drawing.StringFormat
    $sf.Alignment = [System.Drawing.StringAlignment]::Center
    $sf.LineAlignment = [System.Drawing.StringAlignment]::Center
    $white = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::White)
    $textRect = New-Object System.Drawing.RectangleF($x, [single]($y + $size * 0.02), $size, $size)
    $g.DrawString([string][char]0x266B, $font, $white, $textRect, $sf)
}

function Draw-CenteredText([System.Drawing.Graphics]$g, [string]$text, [single]$centerX, [single]$top, [single]$width, [single]$height, [System.Drawing.Font]$font, [System.Drawing.Color]$color) {
    $brush = New-Object System.Drawing.SolidBrush($color)
    $sf = New-Object System.Drawing.StringFormat
    $sf.Alignment = [System.Drawing.StringAlignment]::Center
    $sf.LineAlignment = [System.Drawing.StringAlignment]::Center
    $rect = New-Object System.Drawing.RectangleF(($centerX - $width / 2), $top, $width, $height)
    $g.DrawString($text, $font, $brush, $rect, $sf)
}

# ---------------- welcome.bmp: 164 x 314 ----------------
$welcome = New-Object System.Drawing.Bitmap(164, 314, [System.Drawing.Imaging.PixelFormat]::Format24bppRgb)
$g = [System.Drawing.Graphics]::FromImage($welcome)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
$full = New-Object System.Drawing.Rectangle(0, 0, 164, 314)
$bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush($full, [System.Drawing.Color]::FromArgb(255, 20, 23, 31), [System.Drawing.Color]::FromArgb(255, 15, 17, 22), 90.0)
$g.FillRectangle($bg, $full)

$glow1 = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(40, 255, 61, 104))
$g.FillEllipse($glow1, 86, -62, 150, 150)
$glow2 = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(24, 96, 165, 250))
$g.FillEllipse($glow2, -72, 214, 150, 150)

Draw-AppIcon $g 50 42 64

$fTitle = New-Object System.Drawing.Font('Segoe UI', 16, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
$fSub = New-Object System.Drawing.Font('Segoe UI', 11, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
$fSmall = New-Object System.Drawing.Font('Segoe UI', 10, [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)
$fVer = New-Object System.Drawing.Font('Segoe UI', 9, [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)

Draw-CenteredText $g 'MusicDownloader' 82 118 160 20 $fTitle ([System.Drawing.Color]::FromArgb(255, 242, 244, 248))
Draw-CenteredText $g 'pobieranie audio' 82 140 160 16 $fSub ([System.Drawing.Color]::FromArgb(255, 255, 92, 126))

$linePen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 59, 70, 96), 1)
$g.DrawLine($linePen, 54, 168, 110, 168)

Draw-CenteredText $g 'Playlisty i kanały bez limitu' 82 256 158 14 $fSmall ([System.Drawing.Color]::FromArgb(255, 174, 184, 204))
Draw-CenteredText $g 'Równoległe pobieranie' 82 273 158 14 $fSmall ([System.Drawing.Color]::FromArgb(255, 174, 184, 204))
Draw-CenteredText $g 'MP3 320 kbps i audio HQ' 82 290 158 14 $fSmall ([System.Drawing.Color]::FromArgb(255, 174, 184, 204))

Draw-CenteredText $g 'wszystkie funkcje odblokowane' 82 194 158 14 $fVer ([System.Drawing.Color]::FromArgb(255, 119, 130, 154))
Draw-CenteredText $g 'bez opłat i rejestracji' 82 208 158 14 $fVer ([System.Drawing.Color]::FromArgb(255, 119, 130, 154))

$welcomePath = Join-Path $OutDir 'welcome.bmp'
$welcome.Save($welcomePath, [System.Drawing.Imaging.ImageFormat]::Bmp)
$g.Dispose(); $welcome.Dispose()

# ---------------- header.bmp: 150 x 57 ----------------
$header = New-Object System.Drawing.Bitmap(150, 57, [System.Drawing.Imaging.PixelFormat]::Format24bppRgb)
$g = [System.Drawing.Graphics]::FromImage($header)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
$g.Clear([System.Drawing.Color]::FromArgb(255, 26, 30, 40))
Draw-AppIcon $g 8 11 35

$fHeader = New-Object System.Drawing.Font('Segoe UI', 11, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
$fHeaderSub = New-Object System.Drawing.Font('Segoe UI', 9, [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)
$brushWhite = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 242, 244, 248))
$brushGray = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 140, 150, 170))
$g.DrawString('MusicDownloader', $fHeader, $brushWhite, 49, 14)
$g.DrawString('instalator', $fHeaderSub, $brushGray, 49, 30)

$headerPath = Join-Path $OutDir 'header.bmp'
$header.Save($headerPath, [System.Drawing.Imaging.ImageFormat]::Bmp)
$g.Dispose(); $header.Dispose()

Get-ChildItem $OutDir | Select-Object Name, Length
