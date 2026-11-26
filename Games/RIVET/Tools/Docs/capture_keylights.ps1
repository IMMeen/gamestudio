param([string]$Out, [string]$Suffix = "before", [string[]]$Shots = @("15 1700 460 L16", "18 2300 400 L19", "21 2400 300 L22"))
# Warehouse key-light preview stills (v1): "level x y name", level 0-based. Needs the Editor open.
$proj = Split-Path (Split-Path $PSScriptRoot)
New-Item -ItemType Directory -Force $Out | Out-Null
function U($file) { unity command --no-banner eval_file --file "$PSScriptRoot\$file" --result-only }
function Cap($name) {
    unity command --no-banner eval 'UnityEngine.Camera.main.aspect=16f/9f;return(1);' --result-only | Out-Null
    unity command --no-banner capture_game_view --width 1280 --height 720 --save_path "Temp/_stale.png" --result-only | Out-Null
    Start-Sleep -Milliseconds 300
    unity command --no-banner capture_game_view --width 1280 --height 720 --save_path "Temp/$name.png" --result-only | Out-Null
    Copy-Item -Force "$proj\Assets\Temp\$name.png" $Out
}
Remove-Item -ErrorAction SilentlyContinue "$proj\Temp\tut_prefs.txt"
U tutorial_prefs.cs | Out-Null
U set_res.cs | Out-Null
unity command --no-banner editor_play --result-only | Out-Null; Start-Sleep 5
foreach ($shot in $Shots) {
    $p = $shot.Split(' ')
    Set-Content "$proj\Temp\act2.txt" "$($p[0]) $($p[1]) $($p[2])" -NoNewline
    U act2_goto.cs | Out-Null; Start-Sleep -Milliseconds 700
    U act2_goto.cs | Out-Null; Start-Sleep 2
    Cap "$($p[3])_$Suffix"
}
unity command --no-banner editor_stop --result-only | Out-Null
U tutorial_prefs.cs | Out-Null
U clean_temp.cs | Out-Null
