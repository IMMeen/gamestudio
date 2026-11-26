param([string]$Out, [string]$Suffix = "v1", [string]$ShotsFile = "")
# Per-level stills for the city levels: "level(0-based) x name". Rivet is put on the floor below x; scampers stay (time nearly frozen).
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
 "29 1500 L30a", "29 5100 L30b_megaloader",
 "30 1500 L31a", "30 3900 L31b_lookout",
 "31 1000 L32a", "31 3200 L32b",
 "32 2150 L33a_hexagon_bay", "32 4800 L33b_lookout",
 "33 1500 L34a", "33 4000 L34b",
 "34 1500 L35a", "34 3800 L35b_climbers",
 "35 1800 L36a", "35 4200 L36b",
 "36 1800 L37a", "36 4200 L37b_lookout",
 "37 1500 L38a", "37 3600 L38b_climbers",
 "38 1500 L39a", "38 3000 L39b_lookout",
 "39 1500 L40a", "39 4200 L40b",
 "40 1500 L41a", "40 3000 L41b_lookout"
)
if ($args.Count -gt 0) { $shots = $args }
if ($ShotsFile -ne "") { $shots = @(Get-Content $ShotsFile | Where-Object { $_.Trim() -ne "" }) }
Remove-Item -ErrorAction SilentlyContinue "$proj\Temp\tut_prefs.txt"
U tutorial_prefs.cs | Out-Null
U set_res.cs | Out-Null
unity command --no-banner editor_play --result-only | Out-Null; Start-Sleep 5
foreach ($shot in $shots) {
    $p = $shot.Split(' ')
    Set-Content "$proj\Temp\fl.txt" "$($p[0]) $($p[1]) 0 0.05 all" -NoNewline
    U variant_goto.cs | Out-Null; Start-Sleep -Milliseconds 700
    U variant_goto.cs | Out-Null; Start-Sleep 2
    if ($p[2] -like "L40*") { U beacon_hold.cs | Out-Null; Start-Sleep 1 }
    Cap "$($p[2])_$Suffix"
}
unity command --no-banner editor_stop --result-only | Out-Null
U tutorial_prefs.cs | Out-Null
U clean_temp.cs | Out-Null
