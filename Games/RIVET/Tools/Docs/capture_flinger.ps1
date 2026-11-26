param([string]$Out, [string]$Suffix = "v1")
# Flinger in-game stills (Level 28 test placement). Needs the Editor open. Catches the states at a slow time scale, freezes, captures.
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
function State() { (unity command --no-banner eval_file --file "$PSScriptRoot\flinger_state.cs" --result-only | Out-String).Trim() }
function Freeze() { Set-Content "$proj\Temp\fl_ts.txt" "0" -NoNewline; U flinger_time.cs | Out-Null }
function Wait-For([string]$pat, [int]$tries = 60) { for ($i = 0; $i -lt $tries; $i++) { $s = State; if ($s -match $pat) { return $s }; } return $null }
Remove-Item -ErrorAction SilentlyContinue "$proj\Temp\tut_prefs.txt"
U tutorial_prefs.cs | Out-Null
unity command --no-banner eval 'UnityEngine.PlayerPrefs.SetString("rivet-tutorials-v1","move,jump,double,magnet,slam,glide,burst");UnityEngine.PlayerPrefs.Save();return(1);' --result-only | Out-Null
U set_res.cs | Out-Null
unity command --no-banner editor_play --result-only | Out-Null; Start-Sleep 5
function Start-Run($x, $ts, $act = "") { Set-Content "$proj\Temp\fl.txt" "27 $x 460 $ts $act" -NoNewline; U flinger_goto.cs | Out-Null; Start-Sleep -Milliseconds 700; U flinger_goto.cs | Out-Null }
# 1. patrol: Rivet well outside its sight, frozen
Start-Run 5900 0.1 "" 190; Freeze; Start-Sleep 1; Cap "F1_patrol_$Suffix"
# 2. alert and wind-up: Rivet 380 px away
Start-Run 6420 0.12 "" 190
$s = Wait-For "Alert"; Freeze; Start-Sleep 1; Cap "F2_alert_$Suffix"; Write-Host $s
Set-Content "$proj\Temp\fl_ts.txt" "0.12" -NoNewline; U flinger_time.cs | Out-Null
$s = Wait-For "Windup t=0\.[5-9]"; Freeze; Start-Sleep 1; Cap "F3_windup_$Suffix"; Write-Host $s
Set-Content "$proj\Temp\fl_ts.txt" "0.1" -NoNewline; U flinger_time.cs | Out-Null
$s = Wait-For "rubble=1"; Freeze; Start-Sleep 1; Cap "F4_throw_$Suffix"; Write-Host $s
Set-Content "$proj\Temp\fl_ts.txt" "0.1" -NoNewline; U flinger_time.cs | Out-Null
$s = Wait-For "Reload t=0\.[3-9]"; Freeze; Start-Sleep 1; Cap "F5_reload_$Suffix"; Write-Host $s
# 3. the shadow, mid-flight: a second throw
Set-Content "$proj\Temp\fl_ts.txt" "0.1" -NoNewline; U flinger_time.cs | Out-Null
$s = Wait-For "Throw t=0\.[0-4]"; Set-Content "$proj\Temp\fl_ts.txt" "0.06" -NoNewline; U flinger_time.cs | Out-Null
$s = Wait-For "rubble=1"; Start-Sleep -Milliseconds 400; Freeze; Start-Sleep 1; Cap "F6_shadow_$Suffix"; Write-Host $s
# 4. wrecked by a Burst up against it
Start-Run 6718 0.1 burst
$s = Wait-For "destroyed=True"; Start-Sleep -Milliseconds 1500; Freeze; Start-Sleep 1; Cap "F7_wreck_$Suffix"; Write-Host $s
unity command --no-banner editor_stop --result-only | Out-Null
U tutorial_prefs.cs | Out-Null
U clean_temp.cs | Out-Null
