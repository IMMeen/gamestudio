param([string]$Src, [string]$Out = "C:\Users\RedGhost\RIVET\Art\Concept\CorruptedRobot_Scamper_Anim_v0.1.png", [string]$Version = "0.1")
# Composes the Corrupted Robot Scamper animation contact sheet from render_corrupted_scamper_anim.py's frames.
Add-Type -AssemblyName System.Drawing
function C($hex) { [System.Drawing.ColorTranslator]::FromHtml("#$hex") }
$BG = C "2A2E35"; $GRID = C "30353D"; $ORANGE = C "F5A623"; $WHITE = C "E8EAED"; $GREY = C "9AA0A6"; $DIM = C "6F767E"
function Font($name, $size, $style = "Regular") { New-Object System.Drawing.Font($name, $size, [System.Drawing.FontStyle]$style, [System.Drawing.GraphicsUnit]::Pixel) }
function Text($g, $s, $font, $color, $x, $y, $w = 0, $align = "Near") {
    $br = New-Object System.Drawing.SolidBrush($color)
    if ($w -gt 0) { $fmt = New-Object System.Drawing.StringFormat; $fmt.Alignment = $align
        $g.DrawString($s, $font, $br, (New-Object System.Drawing.RectangleF($x, $y, $w, 2000)), $fmt) }
    else { $g.DrawString($s, $font, $br, $x, $y) }
}
$rows = @(
    @("Scamper_Run", "loop  ·  0.50 s  ·  15 frames", "Scampering sprint with a flight phase between steps; toes push off on tiptoe, arms flail opposite the legs. Root in place: move the object at 1.5 u/s (150 game px/s) along its facing (-Z) and the planted toe claws stay put.", @(0, 2, 4, 6, 8, 10, 12, 14)),
    @("Scamper_Idle", "loop  ·  2.00 s  ·  60 frames", "Hunched and twitchy: the head snaps between poses (0.22, 0.50, 0.62, 0.95, 1.30, 1.42 s), left claws tick at ~0.4 s, right shoulder jerks and claws tick at ~1.07 s and ~1.6 s.", @(0, 8, 16, 20, 30, 34, 40, 50)),
    @("Scamper_Leap", "once  ·  0.40 s  ·  12 frames", "Crouch (deepest at 0.15 s, f4-5), spring (feet leave the floor ~0.22 s, f7), stretched out with claws open and reaching by 0.28 s (f8-9), held to the end.", @(0, 3, 5, 7, 9, 12)),
    @("Scamper_Cling", "loop  ·  0.60 s  ·  18 frames", "Piled on Rivet: curled forward, arms take turns raking down the ball (left f0-8, right f9-17), legs kicking. Rivet's centre: 0.17 u ahead, 0.06 u above its pivot.", @(0, 3, 6, 9, 12, 15)),
    @("Scamper_Tumble", "once  ·  0.60 s  ·  18 frames", "Knocked over backwards: lands flat on its back at 0.33 s (f10), small bounce, limbs splay; the last frame (f18) is the pose to hold. Lowest point on the floor from the landing on.", @(0, 3, 6, 10, 12, 14, 18)),
    @("Scamper_Flung", "loop  ·  0.40 s  ·  12 frames", "Airborne, flung by Static Burst: body arched back, arms windmilling and legs bicycling in big fast arcs. Root in place: the game moves and spins it.", @(0, 2, 4, 6, 8, 10))
)
$TW = 270; $TH = 313; $W = 2400; $top = 190; $rowH = $TH + 100
$H = $top + $rows.Count * $rowH + 40
$b = New-Object System.Drawing.Bitmap $W, $H
$g = [System.Drawing.Graphics]::FromImage($b)
$g.SmoothingMode = "AntiAlias"; $g.InterpolationMode = "HighQualityBicubic"; $g.TextRenderingHint = "AntiAliasGridFit"
$g.Clear($BG)
$pen = New-Object System.Drawing.Pen($GRID, 1)
for ($x = 0; $x -lt $W; $x += 32) { $g.DrawLine($pen, $x, 0, $x, $H) }
for ($y = 0; $y -lt $H; $y += 32) { $g.DrawLine($pen, 0, $y, $W, $y) }
Text $g "CORRUPTED ROBOT  ·  SCAMPER" (Font "Bahnschrift" 64 "Bold") $ORANGE 50 30
Text $g "Animation keyframes  ·  v$Version  ·  30 fps, Generic rig, root in place  ·  run speed 1.5 u/s (150 game px/s)" (Font "Segoe UI" 26) $WHITE 56 112
Text $g "3/4 front view, orthographic, camera fixed. Frame numbers under each pose." (Font "Segoe UI" 17) $GREY 56 150
for ($r = 0; $r -lt $rows.Count; $r++) {
    $row = $rows[$r]; $y0 = $top + $r * $rowH
    Text $g $row[0] (Font "Segoe UI" 22 "Bold") $ORANGE 56 $y0
    Text $g $row[1] (Font "Segoe UI" 18) $WHITE 260 ($y0 + 3)
    Text $g $row[2] (Font "Segoe UI" 16) $GREY 600 ($y0 + 4) 1760
    $fr = $row[3]
    for ($k = 0; $k -lt $fr.Count; $k++) {
        $x = 56 + $k * ($TW + 16); $y = $y0 + 40
        $g.FillRectangle((New-Object System.Drawing.SolidBrush((C "23262C"))), $x, $y, $TW, $TH)
        $i = [System.Drawing.Image]::FromFile((Join-Path $Src ("{0}_{1:000}.png" -f $row[0], $fr[$k])))
        $g.DrawImage($i, $x, $y, $TW, $TH); $i.Dispose()
        $g.DrawRectangle((New-Object System.Drawing.Pen((C "3A3F47"), 1)), $x, $y, $TW, $TH)
        Text $g ("f{0}  ·  {1:0.00}s" -f $fr[$k], ($fr[$k] / 30)) (Font "Consolas" 15) $DIM $x ($y + $TH + 6) $TW "Center"
    }
}
$b.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $b.Dispose()
"wrote $Out"