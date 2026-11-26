param([string]$Out, [string]$Suffix = "v1")
# Mega Loader in-game stills (Level 30, The Bus Depot test placement). Needs the Editor open.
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
function State() { (unity command --no-banner eval_file --file "$PSScriptRoot\mega_state.cs" --result-only | Out-String).Trim() }
function SetTs($v) { Set-Content "$proj\Temp\fl_ts.txt" "$v" -NoNewline; U flinger_time.cs | Out-Null }
function Wait-For([string]$pat, [int]$tries = 80) { for ($i = 0; $i -lt $tries; $i++) { $s = State; if ($s -match $pat) { return $s } } return $null }
function Start-Run($x, $ts, $act = "", $y = 460) { Set-Content "$proj\Temp\fl.txt" "29 $x $y $ts $act" -NoNewline; U flinger_goto.cs | Out-Null; Start-Sleep -Milliseconds 700; U flinger_goto.cs | Out-Null }
Remove-Item -ErrorAction SilentlyContinue "$proj\Temp\tut_prefs.txt"
U tutorial_prefs.cs | Out-Null
U set_res.cs | Out-Null
unity command --no-banner editor_play --result-only | Out-Null; Start-Sleep 5
# 1. size: Rivet 330 px from it, frozen at once (it has not sensed him yet)
Start-Run 2170 0; Start-Sleep 1; Cap "M1_size_$Suffix"
# 2. the spin-up telegraph, and 3. the rush (Rivet low on the floor to its right)
Start-Run 2830 0.12
$s = Wait-For "SpinWind t=0\.[8-9]"; SetTs 0; Start-Sleep 1; Cap "M2_spinwind_$Suffix"; Write-Host $s
SetTs 0.12
$s = Wait-For "SpinRush t=0\.[3-9]"; SetTs 0; Start-Sleep 1; Cap "M3_spinrush_$Suffix"; Write-Host $s
SetTs 0.12
# 4. recalibrating at the edge
$s = Wait-For "Recal t=0\.[6-9]"; SetTs 0; Start-Sleep 1; Cap "M4_recal_$Suffix"; Write-Host $s
# 5. Burst: stubbed
Start-Run 2958 0.1 burst
$s = Wait-For "downT=[34]"; SetTs 0; Start-Sleep 1; Cap "M5_stunned_$Suffix"; Write-Host $s
# 6. the Slam on the head
SetTs 0.08; U mega_slam.cs | Out-Null
$s = Wait-For "hp=2\.5"; Start-Sleep -Milliseconds 300; SetTs 0; Start-Sleep 1; Cap "M6_slamhit_$Suffix"; Write-Host $s
unity command --no-banner editor_stop --result-only | Out-Null
U tutorial_prefs.cs | Out-Null
U clean_temp.cs | Out-Null
