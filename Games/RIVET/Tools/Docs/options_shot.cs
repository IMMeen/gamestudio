// Options / scaling stills (v0.9.4): sets the Game view to the size in Temp/opt.txt and opens a menu.
// Temp/opt.txt is "<width> <height> <title|options|before>"; "before" is the title with the old scaling
// (match width/height 0.5) to show the 21:9 cut-off. Run in play mode via capture_options.ps1.
UnityEngine.Application.runInBackground = true;
var a = System.IO.File.ReadAllText("Temp/opt.txt").Trim().Split(' ');
int w = int.Parse(a[0]), h = int.Parse(a[1]);
UnityEditor.PlayModeWindow.SetCustomRenderingResolution((uint)w, (uint)h, $"RIVET {w}x{h}");
var ui = UnityEngine.Object.FindAnyObjectByType<Rivet.Game.RivetUI>();
var scaler = ui.GetComponent<UnityEngine.UI.CanvasScaler>();
scaler.screenMatchMode = a[2] == "before" ? UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight : UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand;
scaler.matchWidthOrHeight = 0.5f;
ui.ShowTitle();
if (a[2] == "options") ui.ShowOptions();
return $"{w}x{h} {a[2]}";
