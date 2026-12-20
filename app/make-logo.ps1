# Regenerates logo.png and logo.ico (simplified TURMO mark: gradient disc, white monitor, gradient screen). Run: pwsh app\make-logo.ps1
Add-Type -AssemblyName System.Drawing
$S = 1024
function Render([int]$size) {
    $big = New-Object System.Drawing.Bitmap $S, $S
    $g = [System.Drawing.Graphics]::FromImage($big); $g.SmoothingMode = 'AntiAlias'; $g.Clear([System.Drawing.Color]::Transparent)
    $rect = New-Object System.Drawing.RectangleF 0, 0, $S, $S
    $disc = New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect, ([System.Drawing.Color]::FromArgb(10, 40, 240)), ([System.Drawing.Color]::FromArgb(0, 230, 80)), 45
    $g.FillEllipse($disc, 0, 0, $S - 1, $S - 1)
    function RR($x, $y, $w, $h, $r) { $p = New-Object System.Drawing.Drawing2D.GraphicsPath; $d = 2 * $r
        $p.AddArc($x, $y, $d, $d, 180, 90); $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90); $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90); $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90); $p.CloseFigure(); $p }
    $white = [System.Drawing.Brushes]::White
    $g.FillPath($white, (RR 130 215 764 500 44))
    $scr = New-Object System.Drawing.RectangleF 190, 275, 644, 380
    $g.FillPath((New-Object System.Drawing.Drawing2D.LinearGradientBrush $scr, ([System.Drawing.Color]::FromArgb(225, 0, 255)), ([System.Drawing.Color]::FromArgb(25, 0, 255)), 0), (RR 190 275 644 380 18))
    $g.FillPolygon($white, [System.Drawing.PointF[]]@((New-Object System.Drawing.PointF 420, 715), (New-Object System.Drawing.PointF 604, 715), (New-Object System.Drawing.PointF 664, 800), (New-Object System.Drawing.PointF 360, 800)))
    $g.FillPath($white, (RR 300 790 424 36 18))
    $out = New-Object System.Drawing.Bitmap $size, $size
    $g2 = [System.Drawing.Graphics]::FromImage($out); $g2.InterpolationMode = 'HighQualityBicubic'; $g2.SmoothingMode = 'HighQuality'; $g2.PixelOffsetMode = 'HighQuality'
    $g2.DrawImage($big, 0, 0, $size, $size); $out
}
(Render 512).Save("$PSScriptRoot\logo.png", [System.Drawing.Imaging.ImageFormat]::Png)
$sizes = 16, 24, 32, 48, 64, 128, 256
$pngs = foreach ($s in $sizes) { $m = New-Object IO.MemoryStream; (Render $s).Save($m, [System.Drawing.Imaging.ImageFormat]::Png); , $m.ToArray() }
$ms = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $ms
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$off = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $b = if ($s -ge 256) { 0 } else { $s }
    $w.Write([byte]$b); $w.Write([byte]$b); $w.Write([byte]0); $w.Write([byte]0); $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$pngs[$i].Length); $w.Write([uint32]$off); $off += $pngs[$i].Length
}
foreach ($p in $pngs) { $w.Write([byte[]]$p) }
$w.Flush(); [IO.File]::WriteAllBytes("$PSScriptRoot\logo.ico", $ms.ToArray())
