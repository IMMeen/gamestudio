param([string]$Out)
# Rivet standing on a wreck's roof and on an upside-down wreck's underside (v0.13.3). Needs the Editor open (not in play mode).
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
unity command --no-banner eval 'UnityEngine.PlayerPrefs.SetString("rivet-tutorials-v1","move,jump,double,magnet,slam,glide,burst");UnityEngine.PlayerPrefs.Save();return(1);' --result-only | Out-Null
U set_res.cs | Out-Null
unity command --no-banner editor_play --result-only | Out-Null; Start-Sleep 5
$shots = @(
  @("W1_car_roof",          27, 750,  0),
  @("W2_van_roof",          27, 3100, 0),
  @("W3_upsidedown_under",  27, 4220, 300),
  @("W4_upsidedown_ends",   27, 4040, 300))
foreach ($s in $shots) {
    Set-Content "$proj\Temp\wr.txt" "$($s[1]) $($s[2]) $($s[3])" -NoNewline
    U wreck_goto.cs | Out-Null; Start-Sleep -Seconds 3; $r = U wreck_goto.cs; Start-Sleep -Milliseconds 1200
    Cap $s[0]; Write-Host "$($s[0]) : $r"
}
unity command --no-banner editor_stop --result-only | Out-Null
U tutorial_prefs.cs | Out-Null
U clean_temp.cs | Out-Null
