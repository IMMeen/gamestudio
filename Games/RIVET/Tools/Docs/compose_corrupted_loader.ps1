param([string]$Src, [string]$Out = "C:\Users\RedGhost\RIVET\Art\Concept\CorruptedRobot_Loader_Render_v0.1.png", [string]$Version = "0.1")
# Composes the Corrupted Robot Loader render sheet from the views made by render_corrupted_loader.py
# (same look as compose_sheets.ps1, the Rivet model sheet).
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
Text $g "Variant A  ·  Heavy Loader  ·  model render v$Version" (Font "Segoe UI" 32) $WHITE 58 140
Text $g ("A warehouse loader robot eaten by rust, wandering until it senses energy. Top-heavy and hunched: the torso pitches " +
    "forward over an accordion waist, the head hangs low between big pauldrons in front of a vented hump, and the long right " +
    "arm drags its claws. One cracked optic glows a dim sickly olive; the other is dead.") (Font "Segoe UI" 19) $GREY 58 192 800

Img $g "q34" 40 300 820 960 @(230, 230, 680, 760)
Text $g "HERO VIEW  ·  3/4 front" (Font "Segoe UI" 19 "Bold") $GREY 40 1268 820 "Center"

Text $g "TURNAROUND  (orthographic, same scale)" (Font "Segoe UI" 18 "Bold") $ORANGE 900 66
$views = @(@("front", "FRONT"), @("side", "RIGHT SIDE"), @("back", "BACK"))
for ($k = 0; $k -lt 3; $k++) {
    $x = 890 + $k * 330
    Img $g $views[$k][0] $x 100 320 380
    Text $g $views[$k][1] (Font "Segoe UI" 17 "Bold") $WHITE $x 484 320 "Center"
}

Panel $g 890 540 980 800
Text $g "SCALE  ·  next to Rivet (0.36 u)" (Font "Segoe UI" 18 "Bold") $ORANGE 912 556
Img $g "scale" 900 590 960 700
Text $g "Loader 1.45 u tall (145 game px), about 4x Rivet: above his single jump (~1.29 u)." (Font "Segoe UI" 17) $GREY 912 1300 940

Text $g "SPECIFICATIONS" (Font "Segoe UI" 18 "Bold") $ORANGE 1910 66
$specs = @(
    @("Height", "1.45 u  (145 game px)"), @("Width", "1.30 u (arms)  ·  depth 0.64 u"),
    @("Scale rule", "100 game px = 1 Unity unit"), @("Triangles", "14,501  (one skinned mesh)"),
    @("Rig", "20 bones, Generic, rigid weights"), @("Pivot", "between the feet, on the floor"),
    @("Materials", "CorruptedRobot_Loader"), @("", "  2048 px baked albedo, matte"),
    @("", "CorruptedRobot_Sensor"), @("", "  emissive optic (game can drive)"),
    @("Front", "Unity -Z (faces the camera)"), @("Animation", "none yet (render review first)")
)
$yy = 100
foreach ($s in $specs) {
    Text $g $s[0] (Font "Segoe UI" 17 "Bold") $WHITE 1910 $yy
    Text $g $s[1] (Font "Consolas" 15) $GREY 2040 ($yy + 2)
    $yy += 27
}
Text $g "PALETTE" (Font "Segoe UI" 18 "Bold") $ORANGE 1910 440
$pal = @(@("B98A2E", "Loader yellow"), @("2C2F33", "Frame"), @("8A3A17", "Rust"), @("4A1C0B", "Deep rust"),
         @("C76B38", "Copper wiring"), @("1A1816", "Hazard black"), @("8E9E36", "Optic idle"), @("C9DA55", "Optic sensing"))
for ($k = 0; $k -lt $pal.Count; $k++) {
    $x = 1910 + ($k % 2) * 225; $y = 476 + [math]::Floor($k / 2) * 46
    $g.FillRectangle((New-Object System.Drawing.SolidBrush((C $pal[$k][0]))), $x, $y, 34, 34)
    $g.DrawRectangle((New-Object System.Drawing.Pen((C "0E0F11"), 1)), $x, $y, 34, 34)
    Text $g $pal[$k][1] (Font "Segoe UI" 16 "Bold") $WHITE ($x + 44) ($y - 1)
    Text $g ("#" + $pal[$k][0]) (Font "Consolas" 12) $DIM ($x + 44) ($y + 18)
}
Text $g "DETAIL  ·  sensor visor" (Font "Segoe UI" 18 "Bold") $ORANGE 1910 676
$g.FillRectangle((New-Object System.Drawing.SolidBrush((C "1E2126"))), 1910, 710, 440, 440)
Img $g "face" 1910 710 440 440
$g.DrawRectangle((New-Object System.Drawing.Pen((C "454B54"), 1)), 1910, 710, 440, 440)
Text $g "Cracked live optic beside a dead lens, smashed work lamp on top." (Font "Segoe UI" 16) $GREY 1910 1160 440

Text $g "Rendered from the game model (Tools/Blender/build_corrupted_loader.py) in Blender. Review render: not yet in the game." (Font "Segoe UI" 14) $DIM 58 1368
$b.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $b.Dispose()
"wrote $Out"
