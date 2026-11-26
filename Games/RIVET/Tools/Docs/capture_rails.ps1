param([string]$Out = "Docs\Reviews\WatcherRails_v0.13.5", [string[]]$Shots = @("window 3 0.7 window_L4_sliding_in", "window 3 1.4 window_L4_arriving", "window 3 2.1 window_L4_settled_looking", "window 3 3.6 window_L4_sliding_out", "descent 14 1.6 descent_lowering", "descent 14 3.2 descent_jolt_sway", "descent 14 6.0 descent_hanging"))
# The Watcher on its rails and cables (v0.13.5): a window pass (Level 4's first glimpse) and the Well's descent on the winch cables, frozen at chosen
# moments, live Editor at 1280x720. Shot = "window|descent level0 t name". See rail_shot.cs.
$proj = Split-Path (Split-Path $PSScriptRoot)
if (-not [IO.Path]::IsPathRooted($Out)) { $Out = Join-Path $proj $Out }
New-Item -ItemType Directory -Force $Out | Out-Null
function Cap($name) {
    unity command --no-banner eval 'UnityEngine.Camera.main.aspect=16f/9f;return(1);' --result-only | Out-Null
    unity command --no-banner capture_game_view --width 1280 --height 720 --save_path "Temp/_stale.png" --result-only | Out-Null
    Start-Sleep -Milliseconds 300
    unity command --no-banner capture_game_view --width 1280 --height 720 --save_path "Temp/$name.png" --result-only | Out-Null
    Copy-Item -Force "$proj\Assets\Temp\$name.png" $Out
}
unity command --no-banner eval_file --file "$PSScriptRoot\set_res.cs" --result-only | Out-Null
unity command --no-banner editor_play --result-only | Out-Null; Start-Sleep 6
foreach ($shot in $Shots) {
    $p = $shot.Split(' ')
    Set-Content "$proj\Temp\rs.txt" "$($p[0]) $($p[1]) $($p[2])" -NoNewline
    unity command --no-banner eval_file --file "$PSScriptRoot\rail_shot.cs" --result-only | Out-Null; Start-Sleep -Milliseconds 700
    unity command --no-banner eval_file --file "$PSScriptRoot\rail_shot.cs" --result-only | Out-Null; Start-Sleep -Milliseconds 700
    Cap $p[3]
}
unity command --no-banner editor_stop --result-only | Out-Null
unity command --no-banner eval_file --file "$PSScriptRoot\clean_temp.cs" --result-only | Out-Null
