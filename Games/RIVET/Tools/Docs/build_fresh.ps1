# Builds the isolated test player (v0.13.5): the same build as Builds/RIVET-Windows-vX but with product name RIVETFresh, so its PlayerPrefs live in
# HKCU\Software\Matt\RIVETFresh and its logs in LocalLow\Matt\RIVETFresh, never in the real RIVET profile. The product name is put back after.
# Needs the Editor open on this project. Output: Builds/_Fresh/RIVET.exe.
$proj = Split-Path (Split-Path $PSScriptRoot)
$set = "$proj\Temp\prod.cs"
Set-Content $set 'UnityEditor.PlayerSettings.productName = "RIVETFresh"; return UnityEditor.PlayerSettings.productName;' -Encoding ascii
unity command --no-banner eval_file --file $set --result-only | Out-Null
unity command --no-banner build --confirm true --outputPath "$proj\Builds\_Fresh\RIVET.exe" --result-only | Out-Null
do { Start-Sleep 5; $s = unity command --no-banner build_status --result-only | Out-String } until ($s -match '"status": "completed"|"result": "(Failed|Cancelled)"')
Set-Content $set 'UnityEditor.PlayerSettings.productName = "RIVET"; return UnityEditor.PlayerSettings.productName;' -Encoding ascii
unity command --no-banner eval_file --file $set --result-only | Out-Null
$s -split "`n" | Select-String '"result"|totalErrors'
