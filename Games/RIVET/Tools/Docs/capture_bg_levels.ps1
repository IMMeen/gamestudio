param([string]$Out, [string]$Only = "")
# One capture per background Flinger (v0.13.4): Rivet 420 px before it, a stone in flight with its shadow on the floor. Needs the Editor open (edit mode).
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
function State() { (unity command --no-banner eval_file --file "$PSScriptRoot\bg_state.cs" --result-only | Out-String).Trim() }
function Speed([string]$ts) { Set-Content "$proj\Temp\fl_ts.txt" $ts -NoNewline; U flinger_time.cs | Out-Null }
function Wait-For([string]$pat, [int]$tries = 90) { for ($i = 0; $i -lt $tries; $i++) { $s = State; if ($s -match $pat) { return $s } } return $null }
U set_res.cs | Out-Null
$shots = @(@(27,0),@(28,0),@(29,0),@(30,0),@(31,0),@(32,0),@(33,0),@(33,1),@(34,0),@(36,0),@(37,0),@(37,1),@(38,0),@(39,0),@(40,0))
foreach ($s in $shots) {
    $lv = $s[0]; $ix = $s[1]
    if ($Only -ne "" -and "$lv,$ix" -ne $Only) { continue }
    unity command --no-banner editor_play --result-only | Out-Null; Start-Sleep 5
    Set-Content "$proj\Temp\bg.txt" "$lv $ix 420 0.1" -NoNewline
    U bg_goto.cs | Out-Null; Start-Sleep -Seconds 3; $r = U bg_goto.cs
    $st = Wait-For "Throw t=0\.[4-9].*rubble=1"
    Speed "0.05"; Start-Sleep -Milliseconds 400; Speed "0"; Start-Sleep -Milliseconds 800
    Cap "L$($lv + 1)_f$ix"; Write-Host "L$($lv + 1) f$ix : $st"
    unity command --no-banner editor_stop --result-only | Out-Null; Start-Sleep 3
}
U clean_temp.cs | Out-Null
