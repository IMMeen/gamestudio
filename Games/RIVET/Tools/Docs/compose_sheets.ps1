param([string]$Out = "C:\Users\RedGhost\RIVET\Docs", [string]$Src = (Join-Path $PSScriptRoot "sheet"), [string]$SheetVersion = "3.2", [string]$TurnVersion = "3.1")
# Composes Docs/Rivet_Model_Sheet_v<ver>.png and Docs/Rivet_Turnaround_v<ver>.png from the renders made by render_sheet.py.
# Bump -SheetVersion / -TurnVersion for a new version and move the old file to Docs/Archive (see CHANGELOG.md).
Add-Type -AssemblyName System.Drawing
$src = $Src
function C($hex) { [System.Drawing.ColorTranslator]::FromHtml("#$hex") }
$BG = C "2A2E35"; $GRID = C "30353D"; $ORANGE = C "F5A623"; $WHITE = C "E8EAED"; $GREY = C "9AA0A6"; $DIM = C "6F767E"
function Font($name, $size, $style = "Regular") { New-Object System.Drawing.Font($name, $size, [System.Drawing.FontStyle]$style, [System.Drawing.GraphicsUnit]::Pixel) }
function Canvas($w, $h) {
    $b = New-Object System.Drawing.Bitmap $w, $h
    $g = [System.Drawing.Graphics]::FromImage($b)
    $g.SmoothingMode = "AntiAlias"; $g.InterpolationMode = "HighQualityBicubic"; $g.TextRenderingHint = "AntiAliasGridFit"
    $g.Clear($BG)
    $pen = New-Object System.Drawing.Pen($GRID, 1)
    for ($x = 0; $x -lt $w; $x += 32) { $g.DrawLine($pen, $x, 0, $x, $h) }
    for ($y = 0; $y -lt $h; $y += 32) { $g.DrawLine($pen, 0, $y, $w, $y) }
    return @($b, $g)
}
function Text($g, $s, $font, $color, $x, $y, $w = 0, $align = "Near") {
    $br = New-Object System.Drawing.SolidBrush($color)
    if ($w -gt 0) {
        $fmt = New-Object System.Drawing.StringFormat; $fmt.Alignment = $align
        $g.DrawString($s, $font, $br, (New-Object System.Drawing.RectangleF($x, $y, $w, 2000)), $fmt)
    } else { $g.DrawString($s, $font, $br, $x, $y) }
}
function Img($g, $name, $x, $y, $w, $h, $shadow = $true) {
    $i = [System.Drawing.Image]::FromFile((Join-Path $src "$name.png"))
    $s = [math]::Min($w / $i.Width, $h / $i.Height); $dw = $i.Width * $s; $dh = $i.Height * $s
    $dx = $x + ($w - $dw) / 2; $dy = $y + ($h - $dh) / 2
    if ($shadow) {
        $sb = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(70, 0, 0, 0))
        $g.FillEllipse($sb, $dx + $dw * 0.22, $dy + $dh * 0.9, $dw * 0.56, $dh * 0.06)
    }
    $g.DrawImage($i, [single]$dx, [single]$dy, [single]$dw, [single]$dh); $i.Dispose()
}
function Tile($g, $name, $x, $y, $size) {
    $i = [System.Drawing.Image]::FromFile((Join-Path $src "$name.png"))
    $g.FillRectangle((New-Object System.Drawing.SolidBrush((C "1E2126"))), $x, $y, $size, $size)
    $g.DrawImage($i, $x, $y, $size, $size); $i.Dispose()
    $g.DrawRectangle((New-Object System.Drawing.Pen((C "454B54"), 1)), $x, $y, $size, $size)
}

# ======================= model sheet =======================
$W = 2400; $H = 1940
$b, $g = Canvas $W $H
Text $g "RIVET" (Font "Segoe UI" 108 "Bold") $ORANGE 54 28
Text $g "Character model sheet  ·  3D concept v3  ·  sheet v$SheetVersion" (Font "Segoe UI" 34) $WHITE 60 160
Text $g ("A steel ball-bearing droid that woke up inside a smashed crate. Small, battered and stubbornly curious: it rolls " +
    "everywhere and speaks only through its eye, whose colour shows its state. v3.2: a steel face plate flush with the " +
    "shell, the band carried across to the lens, a blue eye behind a six-blade aperture that opens like a camera's, a sprung antenna.") (Font "Segoe UI" 20) $GREY 60 214 820

Img $g "hero" 90 330 760 720
Text $g "HERO VIEW  ·  3/4 front, looking up and to the right" (Font "Segoe UI" 19 "Bold") $GREY 90 1062 760 "Center"

Text $g "TURNAROUND (SEE FULL SHEET)" (Font "Segoe UI" 18 "Bold") $ORANGE 900 66
$views = @(@("t_front", "FRONT"), @("t_q34f", "3/4 FRONT"), @("t_right", "RIGHT SIDE"), @("t_q34b", "3/4 BACK"), @("t_back", "BACK"), @("t_left", "LEFT SIDE"))
for ($k = 0; $k -lt 6; $k++) {
    $x = 880 + ($k % 3) * 250; $y = 100 + [math]::Floor($k / 3) * 300
    Img $g $views[$k][0] $x $y 240 250
    Text $g $views[$k][1] (Font "Segoe UI" 17 "Bold") $WHITE $x ($y + 254) 240 "Center"
}

Text $g "SPECIFICATIONS" (Font "Segoe UI" 18 "Bold") $ORANGE 1660 66
$specs = @(
    @("Diameter", "36 cm  (0.36 Unity units)"), @("Scale rule", "100 game px = 1 Unity unit"),
    @("Shell", "brushed steel, 4 panels; rolls"), @("Hazard band", "yellow/black chevron, chipped"),
    @("Face plate", "brushed steel, flush with the shell"), @("", "band runs across it to the lens"),
    @("", "8 hex rivets; stays upright"), @("Eye", "blue lens behind a 6-blade aperture"),
    @("Eyelids", "2 articulated shutters"), @("Antenna", "bent; light matches the eye"),
    @("Eye colour", "shows Rivet's state"), @("Back", "magnet emitter, copper coils"),
    @("Side", "charging port hatch"), @("Wear", "chipped paint on the band"), @("States", "blue default, green purpose, red aggression"))
$y = 96
foreach ($r in $specs) {
    Text $g $r[0] (Font "Segoe UI" 18 "Bold") $WHITE 1660 $y
    Text $g $r[1] (Font "Consolas" 17) $GREY 1830 ($y + 1)
    $y += 27
}
Text $g "PALETTE" (Font "Segoe UI" 18 "Bold") $ORANGE 1660 ($y + 14)
$pal = @(@("Shell steel", "9EA3A8"), @("Hazard yellow", "F29E1A"), @("Copper coil", "C76B38"), @("Eye blue", "4DB8FF"),
    @("Eyelids", "5C6168"), @("Hazard black", "0F0E0D"), @("Purpose green", "66FF8C"), @("Aggression red", "FF3A2E"))
for ($k = 0; $k -lt 8; $k++) {
    $px = 1660 + [math]::Floor($k / 4) * 340; $py = $y + 50 + ($k % 4) * 46
    $g.FillRectangle((New-Object System.Drawing.SolidBrush((C $pal[$k][1]))), $px, $py, 34, 34)
    $g.DrawRectangle((New-Object System.Drawing.Pen((C "555B63"), 1)), $px, $py, 34, 34)
    Text $g $pal[$k][0] (Font "Segoe UI" 17 "Bold") $WHITE ($px + 46) ($py - 3)
    Text $g ("#" + $pal[$k][1]) (Font "Consolas" 14) $DIM ($px + 46) ($py + 17)
}

Text $g "EXPRESSIONS  ·  LIDS AND GAZE" (Font "Segoe UI" 22 "Bold") $ORANGE 60 1110
$ex = @(@("x_neutral", "NEUTRAL", "lids relaxed (rolling)"), @("x_curious", "CURIOUS", "top lid raised and tilted, looks up (jumping)"),
    @("x_determined", "DETERMINED", "lids lowered and angled (magnetized)"), @("x_alarmed", "ALARMED", "lids wide open, eye flares (fast fall)"),
    @("x_happy", "HAPPY", "lower lid lifts into a squint (orb, charging)"), @("x_low", "LOW POWER", "lids drooping, eye dim (sitting still)"))
for ($k = 0; $k -lt 6; $k++) {
    $x = 50 + $k * 385
    Img $g $ex[$k][0] $x 1150 370 330
    Text $g $ex[$k][1] (Font "Segoe UI" 21 "Bold") $WHITE $x 1484 370 "Center"
    Text $g $ex[$k][2] (Font "Segoe UI" 16) $GREY ($x + 10) 1512 350 "Center"
}

Text $g "EYE COLOUR  ·  EMOTIONAL STATE" (Font "Segoe UI" 22 "Bold") $ORANGE 60 1580
$cs = @(@("c_blue", "Blue", "default: innocence, new beginnings", "4DB8FF"), @("c_green", "Green", "purpose: understands the mission", "66FF8C"), @("c_red", "Red", "aggression: Devastation streets", "FF3A2E"))
for ($k = 0; $k -lt 3; $k++) {
    $x = 60 + $k * 230
    Tile $g $cs[$k][0] $x 1622 210
    $g.FillRectangle((New-Object System.Drawing.SolidBrush((C $cs[$k][3]))), $x, 1844, 14, 14)
    Text $g $cs[$k][1] (Font "Segoe UI" 17 "Bold") $WHITE ($x + 20) 1838
    Text $g $cs[$k][2] (Font "Segoe UI" 14) $DIM ($x + 20) 1860
}
Text $g "The eye and the antenna light always share one colour. Brightness still tracks power (dim when still, bright when moving)." (Font "Segoe UI" 15 "Italic") $GREY 760 1640 420

Text $g "DETAILS" (Font "Segoe UI" 22 "Bold") $ORANGE 1300 1580
$dt = @(@("d_aperture_shut", "Aperture shut", "dormant: six blades close the lens"), @("d_aperture", "Aperture opening", "blades swing back like a camera's"),
    @("d_magnet", "Magnet emitter", "copper coils, vent slots"), @("d_antenna", "Antenna", "sprung on its mount; light matches the eye"))
for ($k = 0; $k -lt 4; $k++) {
    $x = 1300 + $k * 265
    Tile $g $dt[$k][0] $x 1622 245
    Text $g $dt[$k][1] (Font "Segoe UI" 17 "Bold") $WHITE $x 1872
}
Text $g "Rendered from the game model (Tools/Blender/build_rivet.py) in Blender. Reference for the Unity build." (Font "Segoe UI" 14) $DIM 60 1906
$b.Save((Join-Path $Out "Rivet_Model_Sheet_v$SheetVersion.png"), [System.Drawing.Imaging.ImageFormat]::Png); $g.Dispose(); $b.Dispose()

# ======================= turnaround =======================
$W = 2400; $H = 860
$b, $g = Canvas $W $H
Text $g "RIVET" (Font "Segoe UI" 74 "Bold") $ORANGE 54 24
Text $g "3D character turnaround  ·  concept v3  ·  sheet v$TurnVersion" (Font "Segoe UI" 30) $WHITE 320 46
Text $g "Ball-bearing maintenance droid  ·  orthographic views  ·  diameter 36 cm (0.36 Unity units)" (Font "Segoe UI" 18) $GREY 322 92
# renders are 700x820 at 1464 px per metre, centred on z = 0.04 m; drawn at 0.62 scale
$s = 0.62; $top = 170; $px = 820 * $s
function Zy($z) { $top + (410 - ($z - 0.04) * 1464) * $s }
$guides = @(@(0.304, "ANTENNA TIP"), @(0.18, "TOP OF SHELL"), @(0.0, "LENS / BAND CENTRE"), @(-0.18, "BASE"))
$dash = New-Object System.Drawing.Pen((C "5A6068"), 2); $dash.DashPattern = @(6, 6)
foreach ($gd in $guides) {
    $yy = Zy $gd[0]
    $g.DrawLine($dash, 40, $yy, $W - 40, $yy)
    Text $g $gd[1] (Font "Consolas" 14) $GREY ($W - 330) ($yy - 22) 290 "Far"
}
for ($k = 0; $k -lt 6; $k++) {
    $x = 70 + $k * 380
    $i = [System.Drawing.Image]::FromFile((Join-Path $src "$($views[$k][0]).png"))
    $sb = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(70, 0, 0, 0))
    $g.FillEllipse($sb, $x + 110, (Zy -0.18) + 2, 220, 18)
    $g.DrawImage($i, [single]$x, [single]$top, [single](700 * $s), [single]$px); $i.Dispose()
    Text $g $views[$k][1] (Font "Segoe UI" 24 "Bold") $WHITE $x ($top + $px + 30) (700 * $s) "Center"
}
$g.DrawLine((New-Object System.Drawing.Pen((C "454B54"), 1)), 60, 760, $W - 60, 760)
$notes = @("•  Front: steel face plate flush with the shell, band carried across to the lens ring, blue lens with eyelid shutters.",
    "•  Right side: charging port hatch, where bays pour power in.          •  Back: magnet emitter with copper coils and vent slots.",
    "•  Antenna: bent, on its own pivot so it springs when he moves; its light always matches the eye colour.  •  Lens: six-blade aperture, open in play.")
for ($k = 0; $k -lt 3; $k++) { Text $g $notes[$k] (Font "Segoe UI" 17) $GREY 70 (774 + $k * 26) }
$b.Save((Join-Path $Out "Rivet_Turnaround_v$TurnVersion.png"), [System.Drawing.Imaging.ImageFormat]::Png); $g.Dispose(); $b.Dispose()
"composed"
