param([string]$Out, [string[]]$Shots = @(
    "700 460 - S1_roll", "3300 350 - S2_jump", "5200 460 - S3_magnetism", "7400 300 - S4_double",
    "9380 460 - S5_wall_a", "10215 100 - S5_wall_b", "12300 260 glide S6_glide", "14650 460 shield S7_shield",
    "15350 460 - S7_turrets", "16220 460 burst S8_burst", "17800 460 - S8_pack"), [float]$Slow = 0)
# Captures sandbox stills from the live Editor at 1280x720. Each shot is "x y action name" (action: -, shield, burst, glide).
$proj = Split-Path (Split-Path $PSScriptRoot)
New-Item -ItemType Directory -Force $Out | Out-Null
function Cap($name) {
    unity command --no-banner eval 'UnityEngine.Camera.main.aspect=16f/9f;return(1);' --result-only | Out-Null
    unity command --no-banner capture_game_view --width 1280 --height 720 --save_path "Temp/_stale.png" --result-only | Out-Null
    Start-Sleep -Milliseconds 200
    unity command --no-banner capture_game_view --width 1280 --height 720 --save_path "Temp/$name.png" --result-only | Out-Null
    Copy-Item -Force "$proj\Assets\Temp\$name.png" $Out
}
unity command --no-banner eval_file --file "$PSScriptRoot\set_res.cs" --result-only | Out-Null
unity command --no-banner editor_play --result-only | Out-Null; Start-Sleep 4
foreach ($shot in $Shots) {
    $p = $shot.Split(' ')
    $act = if ($p[2] -eq '-') { '' } else { $p[2] }
    Set-Content "$proj\Temp\sandbox.txt" "$($p[0]) $($p[1]) $act" -NoNewline
    unity command --no-banner eval_file --file "$PSScriptRoot\sandbox_goto.cs" --result-only | Out-Null
    if ($act -eq 'burst' -or $act -eq 'glide') { Start-Sleep -Milliseconds 100 } else { Start-Sleep 2 }
    Cap $p[3]
}
unity command --no-banner editor_stop --result-only | Out-Null
unity command --no-banner eval_file --file "$PSScriptRoot\clean_temp.cs" --result-only | Out-Null
