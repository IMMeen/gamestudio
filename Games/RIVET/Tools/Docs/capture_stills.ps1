param([string]$Out, [string[]]$Shots = @("5 exit L01_exit", "6 mid L02_mid", "7 exit L03_exit", "8 mid L04_mid", "9 start L05_start",
    "10 start L06_start", "11 exit L07_exit", "12 exit L08_exit", "13 exit L09_exit", "14 mid L10_mid"), [switch]$Cutscenes)
# Captures the design spec's level stills (and optionally the seven cutscene images) from the live Unity Editor at
# 1280x720. Each shot is "level spot name" (see shot_goto.cs). Output PNGs go to $Out.
$proj = Split-Path (Split-Path $PSScriptRoot)
New-Item -ItemType Directory -Force $Out | Out-Null
function Cap($name) {
    unity command --no-banner eval 'UnityEngine.Camera.main.aspect=16f/9f;return(1);' --result-only | Out-Null
    # the first capture returns the last presented frame (stale), so throw one away
    unity command --no-banner capture_game_view --width 1280 --height 720 --save_path "Temp/_stale.png" --result-only | Out-Null
    Start-Sleep -Milliseconds 300
    unity command --no-banner capture_game_view --width 1280 --height 720 --save_path "Temp/$name.png" --result-only | Out-Null
    Copy-Item -Force "$proj\Assets\Temp\$name.png" $Out
}
unity command --no-banner eval_file --file "$PSScriptRoot\set_res.cs" --result-only | Out-Null
unity command --no-banner editor_play --result-only | Out-Null; Start-Sleep 4
foreach ($shot in $Shots) {
    $p = $shot.Split(' ')
    Set-Content "$proj\Temp\shot.txt" "$($p[0]) $($p[1])" -NoNewline
    unity command --no-banner eval_file --file "$PSScriptRoot\shot_goto.cs" --result-only | Out-Null
    Start-Sleep 3
    Cap $p[2]
}
if ($Cutscenes) {
    foreach ($c in "Intro 0", "Intro 1", "Intro 2", "Intro 3", "Intro 4", "Teleporter 0", "Teleporter 1", "Teleporter 2", "Rooftop 0", "Rooftop 1", "Rooftop 2") {
        Set-Content "$proj\Temp\cut.txt" $c -NoNewline
        unity command --no-banner eval_file --file "$PSScriptRoot\cut_show.cs" --result-only | Out-Null
        Start-Sleep 4
        Cap ("cut_" + $c.Replace(' ', '_'))
    }
}
unity command --no-banner editor_stop --result-only | Out-Null
unity command --no-banner eval_file --file "$PSScriptRoot\clean_temp.cs" --result-only | Out-Null
