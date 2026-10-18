param([string]$Src = "C:\Users\RedGhost\RIVET\Art\Renders\Scamper_Concept_v0.5", [string]$Out = "C:\Users\RedGhost\RIVET\Art\Concept\Scamper_Concept_v0.5.png", [string]$Version = "0.5")
# Composes the Scamper v0.5 check sheet (Matt approved v0.4 with shorter cords: "reach no further than the waist"). Lighter
# than the full concept sheet; rendered from the GAME model (production build, cords built in and rigged):
#   blender ... --python Tools/Blender/build_corrupted_scamper.py -- <root>      (then anim_corrupted_scamper.py)
#   blender ... --python Tools/Docs/render_corrupted_scamper.py -- <Src> 96 --blend Art/Blender/CorruptedRobot_Scamper.blend
Add-Type -AssemblyName System.Drawing
function C($hex) { [System.Drawing.ColorTranslator]::FromHtml("#$hex") }
$BG = C "2A2E35"; $GRID = C "30353D"; $ORANGE = C "F5A623"; $WHITE = C "E8EAED"; $GREY = C "9AA0A6"; $DIM = C "6F767E"
function Font($name, $size, $style = "Regular") { New-Object System.Drawing.Font($name, $size, [System.Drawing.FontStyle]$style, [System.Drawing.GraphicsUnit]::Pixel) }
function Text($g, $s, $font, $color, $x, $y, $w = 0, $align = "Near") {
    $br = New-Object System.Drawing.SolidBrush($color)
    if ($w -gt 0) {
        $fmt = New-Object System.Drawing.StringFormat; $fmt.Alignment = $align
        $g.DrawString($s, $font, $br, (New-Object System.Drawing.RectangleF($x, $y, $w, 2000)), $fmt)
    } else { $g.DrawString($s, $font, $br, $x, $y) }
}
# draws a render (optionally a crop of it: $crop = @(x, y, w, h)) fitted into the box, centred
function Img($g, $name, $x, $y, $w, $h, $crop = $null) {
    $i = [System.Drawing.Image]::FromFile((Join-Path $Src "$name.png"))
    if ($null -eq $crop) { $crop = @(0, 0, $i.Width, $i.Height) }
    $s = [math]::Min($w / $crop[2], $h / $crop[3]); $dw = $crop[2] * $s; $dh = $crop[3] * $s
    $dx = $x + ($w - $dw) / 2; $dy = $y + ($h - $dh) / 2
    $g.DrawImage($i, (New-Object System.Drawing.RectangleF($dx, $dy, $dw, $dh)),
        (New-Object System.Drawing.RectangleF($crop[0], $crop[1], $crop[2], $crop[3])), [System.Drawing.GraphicsUnit]::Pixel)
    $i.Dispose()
}
function Panel($g, $x, $y, $w, $h) {
    $g.FillRectangle((New-Object System.Drawing.SolidBrush((C "23262C"))), $x, $y, $w, $h)
    $g.DrawRectangle((New-Object System.Drawing.Pen((C "3A3F47"), 1.5)), $x, $y, $w, $h)
}


$W = 2400; $H = 1400
$b = New-Object System.Drawing.Bitmap $W, $H
$g = [System.Drawing.Graphics]::FromImage($b)
$g.SmoothingMode = "AntiAlias"; $g.InterpolationMode = "HighQualityBicubic"; $g.TextRenderingHint = "AntiAliasGridFit"
$g.Clear($BG)
$pen = New-Object System.Drawing.Pen($GRID, 1)
for ($x = 0; $x -lt $W; $x += 32) { $g.DrawLine($pen, $x, 0, $x, $H) }
for ($y = 0; $y -lt $H; $y += 32) { $g.DrawLine($pen, 0, $y, $W, $y) }

Text $g "CORRUPTED ROBOT" (Font "Bahnschrift" 78 "Bold") $ORANGE 50 34
Text $g "Scamper  ·  v$Version check: shortened head cords (game model)" (Font "Segoe UI" 32) $WHITE 58 140
Text $g ("Matt approved v0.4 with one change: the cords reach no further than the waist. Both braided cords are shortened " +
    "(left 0.35 u, right 0.38 u) and their tips stop at or above the top of the pelvis. The left still drapes over the hump " +
    "and shoulder and rests on the upper arm; the right swings free behind. This is the production model: cords built into " +
    "the skinned mesh and rigged as 7-bone chains for the game's spring swing. Sparks are a render stand-in for the effect.") (Font "Segoe UI" 19) $GREY 58 192 1060

Text $g "FRONT  ·  SIDE  (orthographic, same scale)  ·  3/4 BACK" (Font "Segoe UI" 18 "Bold") $ORANGE 50 330
$views = @(@("front", "FRONT"), @("side", "RIGHT SIDE"), @("q34back", "3/4 BACK  (perspective)"))
$crops = @($null, $null, @(250, 230, 640, 760))
for ($k = 0; $k -lt 3; $k++) {
    $x = 40 + $k * 450
    Img $g $views[$k][0] $x 370 440 560 $crops[$k]
    Text $g $views[$k][1] (Font "Segoe UI" 17 "Bold") $WHITE $x 936 440 "Center"
}
# waist line across the two orthographic views: the top of the pelvis, z = 0.228 u. Front/side renders are 760 x 900 px,
# 0.78 u over the 900 px height, centred on z = 0.30 u, fitted whole into 440 x 560
$fs = [math]::Min(440 / 760, 560 / 900)
$wy = 370 + (560 - 900 * $fs) / 2 + (450 + (0.30 - 0.228) / 0.78 * 900) * $fs
$dash = New-Object System.Drawing.Pen($ORANGE, 1.5); $dash.DashStyle = "Dash"
$g.DrawLine($dash, 40, $wy, 930, $wy)
$g.FillRectangle((New-Object System.Drawing.SolidBrush((C "1A1C20"))), 44, ($wy + 4), 226, 22)
Text $g "waist (top of the pelvis) 0.23 u" (Font "Segoe UI" 14) $ORANGE 48 ($wy + 4)

Panel $g 1410 60 950 700
Text $g "SCALE  ·  next to Rivet (0.36 u)" (Font "Segoe UI" 18 "Bold") $ORANGE 1432 76
Img $g "scale" 1420 110 930 610
Text $g "Body 0.50 u tall (50 game px); cords from 0.48 u down to 0.24 u." (Font "Segoe UI" 16) $GREY 1432 728 900

Text $g "GAMEPLAY SIZE  ·  50 px, as on a 720p screen" (Font "Segoe UI" 18 "Bold") $ORANGE 40 990
$g.FillRectangle((New-Object System.Drawing.SolidBrush((C "1A1C20"))), 40, 1024, 900, 300)
$i = [System.Drawing.Image]::FromFile((Join-Path $Src "scale.png"))
$k = 50.0 / 591.0      # 0.50 u = 591 px in the 1300 px, 1.10 u wide ortho scale render
$g.DrawImage($i, (New-Object System.Drawing.RectangleF(90, 1060, ($i.Width * $k), ($i.Height * $k))))
$g.DrawImage($i, (New-Object System.Drawing.RectangleF(260, 1040, ($i.Width * $k * 2), ($i.Height * $k * 2))))
$g.DrawImage($i, (New-Object System.Drawing.RectangleF(520, 1030, ($i.Width * $k * 3), ($i.Height * $k * 3))))
$i.Dispose()
Text $g "1x" (Font "Segoe UI" 14) $DIM 90 1296
Text $g "2x" (Font "Segoe UI" 14) $DIM 260 1296
Text $g "3x" (Font "Segoe UI" 14) $DIM 520 1296

Text $g "DETAIL  ·  left cord on the arm, tip" (Font "Segoe UI" 18 "Bold") $ORANGE 990 990
$g.FillRectangle((New-Object System.Drawing.SolidBrush((C "1E2126"))), 990, 1024, 440, 300)
Img $g "tip" 990 1024 440 300 @(0, 110, 600, 410)
$g.DrawRectangle((New-Object System.Drawing.Pen((C "454B54"), 1)), 990, 1024, 440, 300)

Text $g "PRODUCTION MODEL" (Font "Segoe UI" 18 "Bold") $ORANGE 1470 800
$specs = @(
    @("Cords", "L 0.35 u, R 0.38 u; tips >= waist"), @("Braid", "1 tube, 9-vert 3-lobe twist, 10 mm"),
    @("", "  one strand oxide red (baked)"), @("Bones", "40: +Cable.L/R.01-07, CableTip.L/R"),
    @("Weights", "smooth along cord; plug on .07"), @("Materials", "Scamper_Body, _Sensor, _CableSpark"),
    @("Triangles", "~19,300 (cords ~4,600)"), @("Clips", "six, unchanged; cords not keyed"),
    @("In game", "spring chain + ground clamp")
)
$yy = 840
foreach ($s in $specs) {
    Text $g $s[0] (Font "Segoe UI" 17 "Bold") $WHITE 1470 $yy
    Text $g $s[1] (Font "Consolas" 15) $GREY 1600 ($yy + 2)
    $yy += 28
}
Text $g "Rendered in Blender from Art/Blender/CorruptedRobot_Scamper.blend (Tools/Blender/build_corrupted_scamper.py, production build) with Tools/Docs/render_corrupted_scamper.py." (Font "Segoe UI" 14) $DIM 58 1368
$b.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $b.Dispose()
"wrote $Out"
