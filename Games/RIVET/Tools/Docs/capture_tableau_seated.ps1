param([string]$Name = "L17_seated_c", [int]$Level = 16, [int]$X = 1450, [string]$Out = "Docs\Reviews\Warehouse_Tableaux_v3", [string]$Cam = "Dead Loader 0 4.5 26 0.5")
# Close-up of the dead Heavy Loader tableau (Levels 17 and 21). Level is 0-based. Needs the Editor open.
$proj = Split-Path (Split-Path $PSScriptRoot)
$Out = Join-Path $proj $Out
function U($file) { unity command --no-banner eval_file --file "$PSScriptRoot\$file" --result-only }
function Cap($name) {
    unity command --no-banner capture_game_view --width 1280 --height 720 --save_path "Temp/_stale.png" --result-only | Out-Null
    Start-Sleep -Milliseconds 300
    unity command --no-banner capture_game_view --width 1280 --height 720 --save_path "Temp/$name.png" --result-only | Out-Null
    Copy-Item -Force "$proj\Assets\Temp\$name.png" $Out
}
Remove-Item -ErrorAction SilentlyContinue "$proj\Temp\tut_prefs.txt"
U tutorial_prefs.cs | Out-Null
U set_res.cs | Out-Null
unity command --no-banner editor_play --result-only | Out-Null; Start-Sleep 5
Set-Content "$proj\Temp\ds.txt" "$Level $X 460" -NoNewline
U ds_goto.cs | Out-Null; Start-Sleep -Milliseconds 600; U ds_goto.cs | Out-Null; Start-Sleep -Milliseconds 1500
Set-Content "$proj\Temp\closeup.txt" $Cam -NoNewline
U closeup_cam.cs; Start-Sleep -Milliseconds 400
Cap $Name
Set-Content "$proj\Temp\closeup.txt" "off" -NoNewline; U closeup_cam.cs | Out-Null
unity command --no-banner editor_stop --result-only | Out-Null
U tutorial_prefs.cs | Out-Null
U clean_temp.cs | Out-Null

