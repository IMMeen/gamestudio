// Options / scaling stills (v0.9.4, v0.9.5): sets the Game view to the size in Temp/opt.txt and opens a menu.
// Temp/opt.txt is "<width> <height> <title|options|before|confirm|cutscene>"; "before" is the title with the old
// scaling (match width/height 0.5) to show the 21:9 cut-off; "confirm" is the Keep / Revert box after switching to
// Windowed (previewed, never saved); "cutscene" is the rooftop scene 4 s in, to show the letterbox.
// Run in play mode via capture_options.ps1.
UnityEngine.Application.runInBackground = true;
var a = System.IO.File.ReadAllText("Temp/opt.txt").Trim().Split(' ');
int w = int.Parse(a[0]), h = int.Parse(a[1]);
UnityEditor.PlayModeWindow.SetCustomRenderingResolution((uint)w, (uint)h, $"RIVET {w}x{h}");
var ui = UnityEngine.Object.FindAnyObjectByType<Rivet.Game.RivetUI>();
var scaler = ui.GetComponent<UnityEngine.UI.CanvasScaler>();
scaler.screenMatchMode = a[2] == "before" ? UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight : UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand;
scaler.matchWidthOrHeight = 0.5f;
ui.ShowTitle();
UnityEngine.Camera.main.ResetAspect();
if (a[2] == "options" || a[2] == "confirm") ui.ShowOptions();
if (a[2] == "confirm") { ((Rivet.Game.OptionsMenu.ChoiceRow)ui.Options.RowList[1]).Set(1); ui.Options.Apply(); }
if (a[2] == "cutscene")
{
    var g = UnityEngine.Object.FindAnyObjectByType<Rivet.Game.RivetGame>();
    var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
    System.Action then = () => { };
    typeof(Rivet.Game.RivetGame).GetMethod("PlayCutscene", f).Invoke(g, new object[] { Rivet.Game.Cutscenes.Scene.Rooftop, then });
    var cs = (Rivet.Game.Cutscenes)typeof(Rivet.Game.RivetGame).GetField("cutscenes", f).GetValue(g);
    typeof(Rivet.Game.Cutscenes).GetField("prevIntroT", f).SetValue(cs, 3.98f);
    typeof(Rivet.Game.Cutscenes).GetField("introT", f).SetValue(cs, 3.99f);
}
return $"{w}x{h} {a[2]}";
