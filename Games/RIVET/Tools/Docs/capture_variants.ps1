param([string]$Out)
# Lookout/Climber in-game stills. Needs the Editor open. Shots: "level x y name act waitSeconds"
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
$shots = @(
 @("30 4000 460 lookout_lock lookout_lock 4 0.05", 0),
 @("30 4000 460 lookout_alarm lookout_alarm 4 0.05", 0),
 @("32 1900 460 climber_chase climber 0.7 1", 0),
 @("32 1900 460 climber_leap climber 1.5 0.2", 0)
)
Remove-Item -ErrorAction SilentlyContinue "$proj\Temp\tut_prefs.txt"
U tutorial_prefs.cs | Out-Null
U set_res.cs | Out-Null
unity command --no-banner editor_play --result-only | Out-Null; Start-Sleep 5
foreach ($sh in $shots) {
    $p = $sh[0].Split(' ')
    Set-Content "$proj\Temp\fl.txt" "$($p[0]) $($p[1]) $($p[2]) $($p[6]) $($p[4])" -NoNewline
    U variant_goto.cs | Out-Null; Start-Sleep -Milliseconds 700
    U variant_goto.cs | Out-Null
    Start-Sleep -Seconds ([double]$p[5])
    Cap "$($p[3])"
}
unity command --no-banner editor_stop --result-only | Out-Null
U tutorial_prefs.cs | Out-Null
U clean_temp.cs | Out-Null
