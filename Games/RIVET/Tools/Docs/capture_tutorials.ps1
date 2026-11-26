param([string]$Out)
# Captures every power tutorial card (v0.9.3) in the live Unity Editor at 1280x720 into $Out, then puts the player's
# seen-cards list back as it was.
$proj = Split-Path (Split-Path $PSScriptRoot)
New-Item -ItemType Directory -Force $Out | Out-Null
Remove-Item -ErrorAction SilentlyContinue "$proj\Temp\tut_prefs.txt"
unity command --no-banner eval_file --file "$PSScriptRoot\tutorial_prefs.cs" --result-only | Out-Null   # saves the seen list
unity command --no-banner eval_file --file "$PSScriptRoot\set_res.cs" --result-only | Out-Null
unity command --no-banner editor_play --result-only | Out-Null; Start-Sleep 5
foreach ($id in "move", "jump", "double", "slam", "magnet", "glide", "burst") {
    Set-Content "$proj\Temp\tut.txt" $id -NoNewline
    unity command --no-banner eval_file --file "$PSScriptRoot\tutorial_show.cs" --result-only
    Start-Sleep 2
    unity command --no-banner capture_game_view --width 1280 --height 720 --save_path "Temp/_stale.png" --result-only | Out-Null
    Start-Sleep -Milliseconds 400
    unity command --no-banner capture_game_view --width 1280 --height 720 --save_path "Temp/tutorial_$id.png" --result-only | Out-Null
    Copy-Item -Force "$proj\Assets\Temp\tutorial_$id.png" $Out
}
unity command --no-banner editor_stop --result-only | Out-Null
unity command --no-banner eval_file --file "$PSScriptRoot\tutorial_prefs.cs" --result-only   # puts it back
unity command --no-banner eval_file --file "$PSScriptRoot\clean_temp.cs" --result-only | Out-Null
