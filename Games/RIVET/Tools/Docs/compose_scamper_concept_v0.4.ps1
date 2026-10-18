param([string]$Src = "C:\Users\RedGhost\RIVET\Art\Renders\Scamper_Concept_v0.4", [string]$Out = "C:\Users\RedGhost\RIVET\Art\Concept\Scamper_Concept_v0.4.png", [string]$Version = "0.4")
# Composes Scamper concept v0.4 (thin braided head cords; for Matt's sign-off before rigging) from the views made by
#   blender ... --python Tools/Blender/build_corrupted_scamper.py -- <root> --cables --concept
#   blender ... --python Tools/Docs/render_corrupted_scamper.py -- <Src> 96 --blend Art/Blender/CorruptedRobot_Scamper_Concept.blend
# Same layout as compose_scamper_concept_v0.3.ps1 (v0.3 renders: build with --cables --armoured --concept).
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
Text $g "Scamper  ·  concept for review v$Version  (braided head cords, not rigged)" (Font "Segoe UI" 32) $WHITE 58 140
Text $g ("v0.4, after Matt's v0.3 notes: the cables are now thin, supple braided cords (three twisted strands, one " +
    "oxide red) that hang and swing like braids. They may touch the body: the sparks don't hurt the Scamper. Here the left " +
    "cord drapes over the hump and shoulder and rests down the arm, its tip by the hand; the right swings free behind in a " +
    "loose S. Slim plugs keep the green emitter tips and sparks that drain Rivet. Body unchanged from v0.2 as approved. " +
    "Sparks are a render stand-in for a particle effect.") (Font "Segoe UI" 19) $GREY 58 192 800

Img $g "q34" 40 330 820 930 @(230, 240, 760, 860)
Text $g "HERO VIEW  ·  3/4 front" (Font "Segoe UI" 19 "Bold") $GREY 40 1268 820 "Center"

Text $g "FRONT  ·  SIDE  (orthographic, same scale)  ·  3/4 BACK: one cord draped, one swinging" (Font "Segoe UI" 18 "Bold") $ORANGE 900 66
$views = @(@("front", "FRONT"), @("side", "RIGHT SIDE"), @("q34back", "3/4 BACK  (perspective)"))
$crops = @($null, $null, @(250, 230, 640, 760))
for ($k = 0; $k -lt 3; $k++) {
    $x = 890 + $k * 330
    Img $g $views[$k][0] $x 100 320 380 $crops[$k]
    Text $g $views[$k][1] (Font "Segoe UI" 17 "Bold") $WHITE $x 484 320 "Center"
}

Panel $g 890 540 980 800
Text $g "SCALE  ·  next to Rivet (0.36 u)" (Font "Segoe UI" 18 "Bold") $ORANGE 912 556
Img $g "scale" 900 590 960 680
Text $g "Body 0.50 u tall (50 game px), as v0.2. Cords stay under the head height (0.48 u); tips hang near the floor at hand height." (Font "Segoe UI" 17) $GREY 912 1290 940

Text $g "DESIGN NOTES" (Font "Segoe UI" 18 "Bold") $ORANGE 1910 66
$specs = @(
    @("Body", "0.50 u tall (50 px), as v0.2"), @("Cords", "L 0.49 u, R 0.59 u (~1.1x)"),
    @("", "  10.5 mm braid (~1 px), 3 strands"),
    @("Socket", "17 mm collar, slim relief"), @("Tip plug", "16 mm, green emitter bead"),
    @("", "  + 3 prongs, sparks (VFX)"), @("Contact", "may rest on the body: OK"),
    @("Triangles", "~29,400 (cords ~14,800)"), @("Rig plan", "11 bones/cord, spring chain")
)
$yy = 100
foreach ($s in $specs) {
    Text $g $s[0] (Font "Segoe UI" 17 "Bold") $WHITE 1910 $yy
    Text $g $s[1] (Font "Consolas" 15) $GREY 2040 ($yy + 2)
    $yy += 27
}
Text $g "PALETTE" (Font "Segoe UI" 18 "Bold") $ORANGE 1910 390
$pal = @(@("7A2E1C", "Oxide red plate"), @("9C4A2C", "Brick rust"), @("3B1A0E", "Crevice rust"), @("6D6A66", "Worn metal spots"),
         @("2C2F33", "Frame / joints"), @("54575C", "Claws (gunmetal)"), @("8F6A2A", "Ochre scrap"), @("C76B38", "Copper wiring"),
         @("8E9E36", "Eye idle"), @("C9DA55", "Eye sensing"), @("2E2724", "Cord strands"), @("8CFF3F", "Cable spark (glow)"))
for ($k = 0; $k -lt $pal.Count; $k++) {
    $x = 1910 + ($k % 2) * 225; $y = 426 + [math]::Floor($k / 2) * 46
    $g.FillRectangle((New-Object System.Drawing.SolidBrush((C $pal[$k][0]))), $x, $y, 34, 34)
    $g.DrawRectangle((New-Object System.Drawing.Pen((C "0E0F11"), 1)), $x, $y, 34, 34)
    Text $g $pal[$k][1] (Font "Segoe UI" 16 "Bold") $WHITE ($x + 44) ($y - 1)
    Text $g ("#" + $pal[$k][0]) (Font "Consolas" 12) $DIM ($x + 44) ($y + 18)
}
Text $g "DETAIL  ·  cord resting down the arm, tip" (Font "Segoe UI" 18 "Bold") $ORANGE 1910 712
$g.FillRectangle((New-Object System.Drawing.SolidBrush((C "1E2126"))), 1910, 744, 440, 300)
Img $g "tip" 1910 744 440 300 @(0, 110, 600, 410)
$g.DrawRectangle((New-Object System.Drawing.Pen((C "454B54"), 1)), 1910, 744, 440, 300)
Text $g "GAMEPLAY SIZE  ·  50 px, as on a 720p screen" (Font "Segoe UI" 18 "Bold") $ORANGE 1910 1062
$g.FillRectangle((New-Object System.Drawing.SolidBrush((C "1A1C20"))), 1910, 1094, 440, 214)
# actual-size thumbnails: the scale shot scaled so the Scamper is 50 px tall (0.50 u = 591 px in the 1300 px, 1.10 u wide ortho render)
$i = [System.Drawing.Image]::FromFile((Join-Path $Src "scale.png"))
$k = 50.0 / 591.0
$g.DrawImage($i, (New-Object System.Drawing.RectangleF(1960, 1116, ($i.Width * $k), ($i.Height * $k))))
$g.DrawImage($i, (New-Object System.Drawing.RectangleF(2100, 1116, ($i.Width * $k * 2), ($i.Height * $k * 2))))
$i.Dispose()
Text $g "1x" (Font "Segoe UI" 14) $DIM 1960 1282
Text $g "2x" (Font "Segoe UI" 14) $DIM 2100 1282

Text $g "Blockout from Tools/Blender/build_corrupted_scamper.py --cables --concept (v0.4 braids), rendered in Blender (Tools/Docs/render_corrupted_scamper.py). For sign-off: cords not rigged, not in the game." (Font "Segoe UI" 14) $DIM 58 1368
$b.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $b.Dispose()
"wrote $Out"
