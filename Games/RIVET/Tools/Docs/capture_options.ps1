param([string]$Out, [string[]]$Shots)
# Captures the title menu and the Options menu (v0.9.4) in the live Unity Editor at 3840x1600, 1920x1080 and
# 1280x1024 into $Out, plus the title at 3840x1600 with the old canvas scaling (the cut-off it fixed). Each shot
# starts a fresh play session, so a cutscene or confirm box from the one before can't leak into it.
$proj = Split-Path (Split-Path $PSScriptRoot)
New-Item -ItemType Directory -Force $Out | Out-Null
# default: the v0.9.4 set; pass -Shots "3840 1600 confirm", "1920 1080 cutscene", ... for others
$shots = $Shots
if (-not $shots) {
    $shots = @("3840 1600 before")
    foreach ($r in "3840 1600", "1920 1080", "1280 1024") { $shots += "$r title"; $shots += "$r options" }
}
foreach ($s in $shots) {
    $w, $h, $what = $s.Split(' ')
    unity command --no-banner editor_play --result-only | Out-Null; Start-Sleep 6
    Set-Content "$proj\Temp\opt.txt" $s -NoNewline
    unity command --no-banner eval_file --file "$PSScriptRoot\options_shot.cs" --result-only | Out-Null
    Start-Sleep 2
    $name = "options_${w}x${h}_$what.png"
    unity command --no-banner capture_game_view --width $w --height $h --save_path "Temp/_stale.png" --result-only | Out-Null
    Start-Sleep -Milliseconds 400
    unity command --no-banner capture_game_view --width $w --height $h --save_path "Temp/$name" --result-only | Out-Null
    Copy-Item -Force "$proj\Assets\Temp\$name" $Out
    unity command --no-banner editor_stop --result-only | Out-Null; Start-Sleep 2
}
unity command --no-banner eval_file --file "$PSScriptRoot\clean_temp.cs" --result-only | Out-Null
