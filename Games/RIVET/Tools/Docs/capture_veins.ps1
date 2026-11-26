param([string]$Out = "Docs\Reviews\Veins_v0.13.5", [int[]]$Levels = @(3,5,8,9,11,12,13,14))
# Before/after captures of the teleporter area in the Deep Storage levels whose veins the keep-out trimmed (v0.13.5), from the live Editor at 1280x720.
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
foreach ($l in $Levels) { foreach ($on in 0,1) {
    Set-Content "$proj\Temp\vs.txt" "$l $on" -NoNewline
    unity command --no-banner eval_file --file "$PSScriptRoot\vein_shot.cs" --result-only | Out-Null; Start-Sleep -Milliseconds 700
    unity command --no-banner eval_file --file "$PSScriptRoot\vein_shot.cs" --result-only | Out-Null; Start-Sleep -Milliseconds 700
    Cap ("L{0:00}_{1}" -f ($l + 1), $(if ($on -eq 1) { "after" } else { "before" }))
} }
unity command --no-banner editor_stop --result-only | Out-Null
unity command --no-banner eval_file --file "$PSScriptRoot\clean_temp.cs" --result-only | Out-Null
