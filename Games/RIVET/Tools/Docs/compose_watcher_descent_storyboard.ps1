param([string]$Src, [string]$Out = "C:\Users\RedGhost\RIVET\Docs\WatcherDescent_Storyboard_v0.1.png")
# Composes the storyboard for The Watcher's descent (the in-game cutscene when Level 5 loads), from in-game stills posed
# by the scratchpad wpose.cs script (w0.png ... w4.png in $Src). For Matt's review before the cutscene is built.
Add-Type -AssemblyName System.Drawing
function C($hex) { [System.Drawing.ColorTranslator]::FromHtml("#$hex") }
$BG = C "2A2E35"; $GRID = C "30353D"; $ORANGE = C "F5A623"; $WHITE = C "E8EAED"; $GREY = C "9AA0A6"; $DIM = C "6F767E"
function Font($size, $style = "Regular") { New-Object System.Drawing.Font("Segoe UI", $size, [System.Drawing.FontStyle]$style, [System.Drawing.GraphicsUnit]::Pixel) }
function Text($g, $s, $font, $color, $x, $y, $w = 0) {
    $br = New-Object System.Drawing.SolidBrush($color)
    if ($w -gt 0) { $g.DrawString($s, $font, $br, (New-Object System.Drawing.RectangleF($x, $y, $w, 2000))) } else { $g.DrawString($s, $font, $br, $x, $y) }
}
$W = 2400; $H = 1500
$b = New-Object System.Drawing.Bitmap $W, $H
$g = [System.Drawing.Graphics]::FromImage($b)
$g.SmoothingMode = "AntiAlias"; $g.InterpolationMode = "HighQualityBicubic"; $g.TextRenderingHint = "AntiAliasGridFit"
$g.Clear($BG)
$pen = New-Object System.Drawing.Pen($GRID, 1)
for ($x = 0; $x -lt $W; $x += 32) { $g.DrawLine($pen, $x, 0, $x, $H) }
for ($y = 0; $y -lt $H; $y += 32) { $g.DrawLine($pen, 0, $y, $W, $y) }

Text $g "THE WATCHER DESCENDS" (Font 64 "Bold") $ORANGE 48 36
Text $g "In-game cutscene as Level 5 loads  |  storyboard v0.1, for review before it's built" (Font 28) $WHITE 52 120
Text $g "About 6 seconds, in the level itself (no letterbox images): the camera leaves Rivet at the arena door, rises into the dark well, the Watcher lowers into view, opens its eye on him, and the camera comes back to Rivet for the fight. Skippable with Jump or Esc. Rough stills from the game, posed by hand; lighting and timing to be finished once you're happy with the beats." (Font 22) $GREY 52 170 2280

$panels = @(
    @("w0", "1  |  0.0-1.2 s", "The camera drifts up from the door into the dark well. High above, magenta lenses and electrode tips glimmer. Deep hum, a creak of cables."),
    @("w1", "2  |  1.2-2.6 s", "It lowers out of the shadows on its cables, tentacles still coiled tight under the collar, the great eye shut. Cable whine, dust trickling."),
    @("w2", "3  |  2.6-3.8 s", "It stops above the floor with a jolt. The tentacles uncoil and spread down toward the floor, electrode tips crackling white-blue."),
    @("w3", "4  |  3.8-5.0 s", "The iris snaps open: the eye floods the well magenta and fixes on Rivet at the door. A rising shriek; the screen shakes once."),
    @("w4", "5  |  5.0-6.0 s", "Back to play at the door: THE WATCHER banner, its six red hexagons, the fight begins as Rivet rolls into the arena.")
)
$pw = 744; $ph = 419; $gap = 36; $x0 = 48; $y0 = 300
for ($i = 0; $i -lt $panels.Count; $i++) {
    $col = $i % 3; $row = [math]::Floor($i / 3)
    $x = $x0 + $col * ($pw + $gap); $y = $y0 + $row * ($ph + 170)
    $img = [System.Drawing.Image]::FromFile((Join-Path $Src ($panels[$i][0] + ".png")))
    $g.DrawImage($img, $x, $y, $pw, $ph); $img.Dispose()
    $g.DrawRectangle((New-Object System.Drawing.Pen((C "3A3F47"), 2)), $x, $y, $pw, $ph)
    Text $g $panels[$i][1] (Font 26 "Bold") $ORANGE $x ($y + $ph + 10)
    Text $g $panels[$i][2] (Font 21) $WHITE $x ($y + $ph + 46) $pw
}
$nx = $x0 + 2 * ($pw + $gap); $ny = $y0 + ($ph + 170)
Text $g "Also in this build" (Font 26 "Bold") $ORANGE $nx $ny
Text $g "The fight starts only after the descent. The ceiling band and bulkheads are gone from the Well; it stays the dark level of Deep Storage. Stills show placeholder framing: the final camera moves will be smooth." (Font 21) $GREY $nx ($ny + 40) $pw
Text $g "RIVET  |  Docs/WatcherDescent_Storyboard_v0.1.png  |  Tools/Docs/compose_watcher_descent_storyboard.ps1" (Font 18) $DIM 52 ($H - 40)
$b.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $b.Dispose()
"saved $Out"
