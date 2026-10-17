param([string]$Out, [string[]]$Shots = @(
    "10 3700 460 - A11_street", "10 5950 160 - A11_chamber", "10 4150 160 - A11_deck",
    "11 250 460 - A12_signs", "11 4700 460 pile3 A12_pile", "11 3600 460 tremor A12_tremor",
    "12 1350 420 glide A13_glide", "12 4300 460 - A13_street"), [int]$TremorWaitMs = 1100)
# Captures the Act Two stills for the design spec from the live Editor at 1280x720. Each shot is
# "level x y action name" (level 0-based; action: -, pileN, glide, tremor, burst; see act2_goto.cs).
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
    $act = if ($p[3] -eq '-') { '' } else { $p[3] }
    Set-Content "$proj\Temp\act2.txt" "$($p[0]) $($p[1]) $($p[2]) $act" -NoNewline
    unity command --no-banner eval_file --file "$PSScriptRoot\act2_goto.cs" --result-only
    if ($act -eq 'tremor') { Start-Sleep -Milliseconds $TremorWaitMs }
    elseif ($act -eq 'glide' -or $act -eq 'burst') { Start-Sleep -Milliseconds 100 }
    else { Start-Sleep 2 }
    Cap $p[4]
}
unity command --no-banner editor_stop --result-only | Out-Null
unity command --no-banner eval_file --file "$PSScriptRoot\clean_temp.cs" --result-only | Out-Null
