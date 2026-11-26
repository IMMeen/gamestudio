param([string]$Out)
# Captures the Jump card opening in Level 1 after the bay charges Rivet, and Level 1's first ramp (v0.9.6), in the live
# Unity Editor at 1280x720 into $Out, then puts the player's seen-cards list back as it was.
$proj = Split-Path (Split-Path $PSScriptRoot)
New-Item -ItemType Directory -Force $Out | Out-Null
Remove-Item -ErrorAction SilentlyContinue "$proj\Temp\tut_prefs.txt"
unity command --no-banner eval_file --file "$PSScriptRoot\tutorial_prefs.cs" --result-only | Out-Null   # saves the seen list
unity command --no-banner eval_file --file "$PSScriptRoot\set_res.cs" --result-only | Out-Null
unity command --no-banner editor_play --result-only | Out-Null; Start-Sleep 6
function Shot($name) {
    unity command --no-banner capture_game_view --width 1280 --height 720 --save_path "Temp/_stale.png" --result-only | Out-Null
    Start-Sleep -Milliseconds 400
    unity command --no-banner capture_game_view --width 1280 --height 720 --save_path "Temp/$name.png" --result-only | Out-Null
    Copy-Item -Force "$proj\Assets\Temp\$name.png" $Out
}
Set-Content "$proj\Temp\shot.txt" "ramp" -NoNewline
unity command --no-banner eval_file --file "$PSScriptRoot\jump_card_shot.cs" --result-only
Start-Sleep 3
unity command --no-banner eval_file --file "$PSScriptRoot\jump_card_state.cs" --result-only
Shot "level1_first_ramp"
Set-Content "$proj\Temp\shot.txt" "bay" -NoNewline
unity command --no-banner eval_file --file "$PSScriptRoot\jump_card_shot.cs" --result-only
Start-Sleep 9
unity command --no-banner eval_file --file "$PSScriptRoot\jump_card_state.cs" --result-only
Shot "jump_card_level1"
Remove-Item -ErrorAction SilentlyContinue "$proj\Temp\shot.txt"
unity command --no-banner editor_stop --result-only | Out-Null
unity command --no-banner eval_file --file "$PSScriptRoot\tutorial_prefs.cs" --result-only   # puts it back
unity command --no-banner eval_file --file "$PSScriptRoot\clean_temp.cs" --result-only | Out-Null
