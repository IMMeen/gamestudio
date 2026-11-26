param([string]$Out, [int]$Level = 28, [float]$NearX = 3900, [string]$Tag = "ground", [string]$Bg = "false")
# Flinger throw cycle strip (v0.13.3): windup, the arm going over, the stone leaving the hand, the follow-through, the arm coming
# round behind and a new stone loading. Needs the Editor open. Catches each state at a slow time scale, freezes, captures.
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
function Speed([string]$ts) { Set-Content "$proj\Temp\fl_ts.txt" $ts -NoNewline; U flinger_time.cs | Out-Null }
function Wait-For([string]$pat, [int]$tries = 120) { for ($i = 0; $i -lt $tries; $i++) { $s = State; if ($s -match $pat) { return $s } } return $null }
Remove-Item -ErrorAction SilentlyContinue "$proj\Temp\tut_prefs.txt"
U tutorial_prefs.cs | Out-Null
unity command --no-banner eval 'UnityEngine.PlayerPrefs.SetString("rivet-tutorials-v1","move,jump,double,magnet,slam,glide,burst");UnityEngine.PlayerPrefs.Save();return(1);' --result-only | Out-Null
U set_res.cs | Out-Null
unity command --no-banner editor_play --result-only | Out-Null; Start-Sleep 5
Set-Content "$proj\Temp\fl.txt" "$Level $NearX 460 0.1" -NoNewline; U flinger_goto.cs | Out-Null; Start-Sleep -Milliseconds 700; U flinger_goto.cs | Out-Null
$steps = @(
  @("01_windup_start", "Windup t=0\.0"), @("02_windup_cocked", "Windup t=0\.9"),
  @("03_throw_swing", "Throw t=0\.2"), @("04_throw_top", "Throw t=0\.3[0-3]"), @("05_release", "Throw t=0\.3[5-9]"),
  @("06_followthrough", "Throw t=0\.5"), @("07_down_front", "Throw t=0\.8"),
  @("08_reload_under", "Reload t=0\.4"), @("09_reload_behind", "Reload t=0\.9"), @("10_new_stone", "Reload t=1\.[3-5]"))
foreach ($st in $steps) {
    $name = "$($st[0])_$Tag"
    $slow = if ($st[0] -like "04*" -or $st[0] -like "05*") { "0.03" } else { "0.1" }
    Speed $slow
    $s = Wait-For $st[1]; Freeze; Start-Sleep -Milliseconds 800; Cap $name; Write-Host "$name : $s"
}
unity command --no-banner editor_stop --result-only | Out-Null
U tutorial_prefs.cs | Out-Null
U clean_temp.cs | Out-Null
unity command --no-banner eval "Rivet.Sim.Levels.BackgroundFlingers=true;return(1);" --result-only | Out-Null
