param([string]$Out = "Docs\Reviews\Roller_Ceramic_v1")
# Close-up stills for review sheets: the Roller (Level 3 ceramic test shell vs Level 2's black dome) and The Watcher at
# gameplay distance in Level 5 (with the camera numbers, so a Blender render can match the framing). See closeup_cam.cs.
$proj = Split-Path (Split-Path $PSScriptRoot)
if (-not [IO.Path]::IsPathRooted($Out)) { $Out = Join-Path $proj $Out }
New-Item -ItemType Directory -Force $Out | Out-Null
function U($file) { unity command --no-banner eval_file --file "$PSScriptRoot\$file" --result-only }
function Cap($name) {
    unity command --no-banner capture_game_view --width 1280 --height 720 --save_path "Temp/_stale.png" --result-only | Out-Null
    Start-Sleep -Milliseconds 300
    unity command --no-banner capture_game_view --width 1280 --height 720 --save_path "Temp/$name.png" --result-only | Out-Null
    Copy-Item -Force "$proj\Assets\Temp\$name.png" $Out
}
function Goto($s, $wait = 1500) {
    Set-Content "$proj\Temp\ds.txt" $s -NoNewline
    U ds_goto.cs | Out-Null; Start-Sleep -Milliseconds 600; U ds_goto.cs; Start-Sleep -Milliseconds $wait
}
function Close($s) { Set-Content "$proj\Temp\closeup.txt" $s -NoNewline; U closeup_cam.cs; Start-Sleep -Milliseconds 400 }
Remove-Item -ErrorAction SilentlyContinue "$proj\Temp\tut_prefs.txt"
U tutorial_prefs.cs | Out-Null
U set_res.cs | Out-Null
unity command --no-banner editor_play --result-only | Out-Null; Start-Sleep 5
Goto "2 4300 460"
Close "Roller 0 2.2 26 0.3"; Cap "Roller_ceramic_front"
Close "Roller -38 2.2 26 0.3"; Cap "Roller_ceramic_34"
Close "off" | Out-Null
Goto "1 4950 460"
Close "Roller 0 2.2 26 0.3"; Cap "Roller_black_front"
Close "Roller -38 2.2 26 0.3"; Cap "Roller_black_34"
Close "off" | Out-Null
Goto "4 1130 460 run" 7000
Goto "4 1500 460 run" 2500
Set-Content "$proj\Temp\caminfo.txt" "Watcher" -NoNewline; U cam_info.cs
Set-Content "$proj\Temp\ds.txt" "4 1500 460" -NoNewline; U ds_goto.cs | Out-Null   # frozen in the fight
Start-Sleep -Milliseconds 500
U cam_info.cs
Cap "Watcher_v03_gameplay"
unity command --no-banner editor_stop --result-only | Out-Null
U tutorial_prefs.cs | Out-Null
U clean_temp.cs | Out-Null
