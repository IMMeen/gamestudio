param([string]$Label = "before", [double[]]$At = @(16.0, 17.4), [string]$Scene = "Intro", [string]$Folder = "IntroCloseup_v0.13.5")
# Cutscene frames at given times (v0.13.5), from the live Editor at 1280x720: cut_show.cs starts the scene and jumps its clock, then time crawls
# (timeScale 0.02) so the capture lands where it was jumped to. Intro 16-17.4 = the eye-wakes close-up; Rooftop 9.2 = the beacon, 12.0-12.6 = his eye going green.
$proj = Split-Path (Split-Path $PSScriptRoot)
$Out = Join-Path $proj ("Docs\Reviews\" + $Folder); New-Item -ItemType Directory -Force $Out | Out-Null
unity command --no-banner eval_file --file "$PSScriptRoot\set_res.cs" --result-only | Out-Null
unity command --no-banner editor_play --result-only | Out-Null; Start-Sleep 5
foreach ($t in $At) {
    Set-Content "$proj\Temp\cut.txt" ("{0} {1} freeze" -f $Scene, $t) -NoNewline
    unity command --no-banner eval_file --file "$PSScriptRoot\cut_show.cs" --result-only | Out-Null
    Start-Sleep 2
    unity command --no-banner eval 'UnityEngine.Camera.main.aspect=16f/9f;return(1);' --result-only | Out-Null
    unity command --no-banner capture_game_view --width 1280 --height 720 --save_path "Temp/_s.png" --result-only | Out-Null; Start-Sleep -Milliseconds 300
    $n = "{0}_{1}_{2:0.00}" -f $Scene.ToLower(), $Label, $t
    unity command --no-banner capture_game_view --width 1280 --height 720 --save_path "Temp/$n.png" --result-only | Out-Null
    Copy-Item -Force "$proj\Assets\Temp\$n.png" $Out
}
unity command --no-banner editor_stop --result-only | Out-Null
unity command --no-banner eval_file --file "$PSScriptRoot\clean_temp.cs" --result-only | Out-Null
