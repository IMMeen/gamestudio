param([string]$Out = "Docs\Reviews\WatcherYank_v0.13.5", [double[]]$Times = @(0.4, 1.1, 1.45, 1.75, 2.0, 2.2, 2.6))
# The Watcher's defeat as a strip (v0.13.5): the cables yank it up and out of sight. Live Editor, 1280x720. See yank_shot.cs.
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
$i = 0
foreach ($t in $Times) {
    Set-Content "$proj\Temp\yk.txt" "$t" -NoNewline
    unity command --no-banner eval_file --file "$PSScriptRoot\yank_shot.cs" --result-only | Out-Null; Start-Sleep -Milliseconds 600
    unity command --no-banner eval_file --file "$PSScriptRoot\yank_shot.cs" --result-only | Out-Null; Start-Sleep -Milliseconds 600
    Cap ("yank_{0}_t{1:0.00}" -f $i, $t); $i++
}
unity command --no-banner editor_stop --result-only | Out-Null
unity command --no-banner eval_file --file "$PSScriptRoot\clean_temp.cs" --result-only | Out-Null
