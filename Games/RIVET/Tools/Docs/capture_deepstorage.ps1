param([string]$Out = "Docs\Reviews\DeepStorage_Captures_v1", [string[]]$Shots = @(
    "0 250 460 - L1_start", "0 2300 460 - L1_mid", "0 5560 460 - L1_bay",
    "1 420 460 - L2_start", "1 3250 460 - L2_wave", "1 4950 460 - L2_roller",
    "2 760 460 - L3_barrier", "2 2240 460 - L3_field", "2 5700 460 - L3_bay",
    "3 300 460 - L4_start", "3 760 -560 - L4_bay", "3 600 -1390 - L4_hatch",
    "4 400 460 - L5_corridor", "4 1130 460 run@2600 L5_descent", "4 1500 460 run@7000 -", "4 1500 460 pin@900 L5_pinned"))
# Deep Storage (Act One, Levels 1-5) art captures from the live Editor at 1280x720. Each shot is "level x y action name"
# (level 0-based; action: -, run@ms (time runs that long before the shot), pin@ms; name "-" takes no capture). See ds_goto.cs.
$proj = Split-Path (Split-Path $PSScriptRoot)
if (-not [IO.Path]::IsPathRooted($Out)) { $Out = Join-Path $proj $Out }
New-Item -ItemType Directory -Force $Out | Out-Null
function Cap($name) {
    unity command --no-banner eval 'UnityEngine.Camera.main.aspect=16f/9f;return(1);' --result-only | Out-Null
    unity command --no-banner capture_game_view --width 1280 --height 720 --save_path "Temp/_stale.png" --result-only | Out-Null
    Start-Sleep -Milliseconds 200
    unity command --no-banner capture_game_view --width 1280 --height 720 --save_path "Temp/$name.png" --result-only | Out-Null
    Copy-Item -Force "$proj\Assets\Temp\$name.png" $Out
}
Remove-Item -ErrorAction SilentlyContinue "$proj\Temp\tut_prefs.txt"
unity command --no-banner eval_file --file "$PSScriptRoot\tutorial_prefs.cs" --result-only | Out-Null   # saves the seen list
unity command --no-banner eval_file --file "$PSScriptRoot\set_res.cs" --result-only | Out-Null
unity command --no-banner editor_play --result-only | Out-Null; Start-Sleep 5
foreach ($shot in $Shots) {
    $p = $shot.Split(' ')
    $act = if ($p[3] -eq '-') { '' } else { $p[3].Split('@')[0] }
    $wait = if ($p[3].Contains('@')) { [int]$p[3].Split('@')[1] } else { 2000 }
    Set-Content "$proj\Temp\ds.txt" "$($p[0]) $($p[1]) $($p[2]) $act" -NoNewline
    unity command --no-banner eval_file --file "$PSScriptRoot\ds_goto.cs" --result-only | Out-Null; Start-Sleep -Milliseconds 600
    unity command --no-banner eval_file --file "$PSScriptRoot\ds_goto.cs" --result-only   # twice: a level's start resets Rivet
    Start-Sleep -Milliseconds $wait
    if ($p[4] -ne '-') { Cap $p[4] }
}
unity command --no-banner editor_stop --result-only | Out-Null
unity command --no-banner eval_file --file "$PSScriptRoot\tutorial_prefs.cs" --result-only | Out-Null   # restores it
unity command --no-banner eval_file --file "$PSScriptRoot\clean_temp.cs" --result-only | Out-Null
