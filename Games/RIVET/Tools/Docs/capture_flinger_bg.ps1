param([string]$Out, [ValidateSet("before","after")][string]$Mode = "after", [int]$Level = 28, [float]$FarX = 3000, [float]$NearX = 3900)
# Background-Flinger pilot stills (Level 29, v0.13.2). Needs the Editor open. -Mode before = the Flinger on the street (old look),
# after = on its background roof. Catches the states at a slow time scale, freezes, captures.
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
function Wait-For([string]$pat, [int]$tries = 80) { for ($i = 0; $i -lt $tries; $i++) { $s = State; if ($s -match $pat) { return $s } } return $null }
$bg = if ($Mode -eq "after") { "true" } else { "false" }
unity command --no-banner eval "Rivet.Sim.Levels.BackgroundFlingers=$bg;return(1);" --result-only | Out-Null
U tutorial_prefs.cs | Out-Null
unity command --no-banner eval 'UnityEngine.PlayerPrefs.SetString("rivet-tutorials-v1","move,jump,double,magnet,slam,glide,burst");UnityEngine.PlayerPrefs.Save();return(1);' --result-only | Out-Null
U set_res.cs | Out-Null
unity command --no-banner editor_play --result-only | Out-Null; Start-Sleep 5
function Start-Run($x, $ts) { Set-Content "$proj\Temp\fl.txt" "$Level $x 460 $ts" -NoNewline; U flinger_goto.cs | Out-Null; Start-Sleep -Milliseconds 700; U flinger_goto.cs | Out-Null }
Start-Run $FarX 0.1; Freeze; Start-Sleep 1; Cap "B1_far_$Mode"
Start-Run $NearX 0.12
$s = Wait-For "Alert"; Freeze; Start-Sleep 1; Cap "B2_alert_$Mode"; Write-Host $s
Set-Content "$proj\Temp\fl_ts.txt" "0.12" -NoNewline; U flinger_time.cs | Out-Null
$s = Wait-For "Windup t=0\.[6-9]"; Freeze; Start-Sleep 1; Cap "B3_windup_$Mode"; Write-Host $s
Set-Content "$proj\Temp\fl_ts.txt" "0.1" -NoNewline; U flinger_time.cs | Out-Null
$s = Wait-For "rubble=1"; Freeze; Start-Sleep 1; Cap "B4_throw_$Mode"; Write-Host $s
Set-Content "$proj\Temp\fl_ts.txt" "0.08" -NoNewline; U flinger_time.cs | Out-Null
Start-Sleep -Milliseconds 1500; Freeze; Start-Sleep 1; Cap "B5_flight_$Mode"; Write-Host (State)
Set-Content "$proj\Temp\fl_ts.txt" "0.08" -NoNewline; U flinger_time.cs | Out-Null
Start-Sleep -Milliseconds 2500; Freeze; Start-Sleep 1; Cap "B6_late_$Mode"; Write-Host (State)
unity command --no-banner editor_stop --result-only | Out-Null
U tutorial_prefs.cs | Out-Null
U clean_temp.cs | Out-Null
unity command --no-banner eval "Rivet.Sim.Levels.BackgroundFlingers=true;return(1);" --result-only | Out-Null
