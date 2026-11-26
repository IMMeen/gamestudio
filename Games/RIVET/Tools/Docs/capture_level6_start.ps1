param([string]$Out)
# Level 6 start (v0.9.7): plays the end of Level 5 into Level 6 in the live Unity Editor twice, once through the
# teleporter cutscene and once skipping it, and reports and captures Rivet a few seconds into Level 6. The game loads
# the player's saved level edits (rivet-levels-v1.json) just as a build does. A power card that opens is closed first.
$proj = Split-Path (Split-Path $PSScriptRoot)
New-Item -ItemType Directory -Force $Out | Out-Null
Remove-Item -ErrorAction SilentlyContinue "$proj\Temp\tut_prefs.txt"
unity command --no-banner eval_file --file "$PSScriptRoot\tutorial_prefs.cs" --result-only | Out-Null   # saves the seen list (cards may open)
unity command --no-banner eval_file --file "$PSScriptRoot\set_res.cs" --result-only | Out-Null
unity command --no-banner editor_play --result-only | Out-Null; Start-Sleep 6
function Shot($name) {
    unity command --no-banner capture_game_view --width 1280 --height 720 --save_path "Temp/_stale.png" --result-only | Out-Null
    Start-Sleep -Milliseconds 400
    unity command --no-banner capture_game_view --width 1280 --height 720 --save_path "Temp/$name.png" --result-only | Out-Null
    Copy-Item -Force "$proj\Assets\Temp\$name.png" $Out
}
function Run($what, $wait) {
    Set-Content "$proj\Temp\shot.txt" $what -NoNewline
    unity command --no-banner eval_file --file "$PSScriptRoot\level6_start.cs" --result-only | Select-String '"result"'
    Start-Sleep $wait
    Set-Content "$proj\Temp\shot.txt" "state" -NoNewline
    unity command --no-banner eval_file --file "$PSScriptRoot\level6_start.cs" --result-only | Select-String '"result"'
    Shot "level6_start_$what"
}
Run "skip" 5
Run "cut" 19
Remove-Item -ErrorAction SilentlyContinue "$proj\Temp\shot.txt"
unity command --no-banner editor_stop --result-only | Out-Null
unity command --no-banner eval_file --file "$PSScriptRoot\tutorial_prefs.cs" --result-only   # puts it back
unity command --no-banner eval_file --file "$PSScriptRoot\clean_temp.cs" --result-only | Out-Null
