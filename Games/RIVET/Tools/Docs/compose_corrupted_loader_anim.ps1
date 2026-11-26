param([string]$Src, [string]$Out = "C:\Users\RedGhost\RIVET\Art\Concept\CorruptedRobot_Loader_Anim_v0.1.png", [string]$Version = "0.1")
# Composes the Corrupted Robot Loader animation contact sheet from render_corrupted_loader_anim.py's frames.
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
    @("Loader_Wander", "loop  ·  1.60 s  ·  48 frames", "Heavy limping shamble, right claws dragging ~1 cm off the floor. Root in place: move the object at 0.30 u/s along its facing (-Z) and the planted feet stay put.", @(0, 6, 12, 18, 24, 30, 36, 42)),
    @("Loader_Idle", "loop  ·  4.00 s  ·  120 frames", "Servo sway, head drifting side to side as if searching, one twitch at ~2.5 s.", @(0, 20, 40, 60, 76, 80, 100)),
    @("Loader_Sense", "once  ·  1.20 s  ·  36 frames", "Head snaps up in 4 frames with a servo shudder, then the body leans in and the claws lift. Ends held; the game flares the sensor.", @(0, 2, 4, 8, 14, 22, 36)),
    @("Loader_Attack", "once  ·  1.80 s  ·  54 frames", "Wind-up overhead (0.55 s), hang, smash down to the floor in front (impact at 0.85 s, frame 26), rattle, recover to rest.", @(0, 10, 17, 21, 24, 26, 32, 54))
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
Text $g "CORRUPTED ROBOT  ·  LOADER" (Font "Bahnschrift" 64 "Bold") $ORANGE 50 30
Text $g "Animation keyframes  ·  v$Version  ·  30 fps, Generic rig, root in place  ·  walk speed 0.30 u/s (30 game px/s)" (Font "Segoe UI" 26) $WHITE 56 112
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