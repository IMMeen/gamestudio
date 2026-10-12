// Shows cutscene image N of the scene named in Temp/cut.txt ("Intro 2"), starting the cutscene if needed.
UnityEngine.Application.runInBackground = true;
var parts = System.IO.File.ReadAllText("Temp/cut.txt").Split(' ');
var which = parts[0] == "Intro" ? Rivet.Game.Cutscenes.Scene.Intro : Rivet.Game.Cutscenes.Scene.Rooftop;
int n = int.Parse(parts[1]);
var g = UnityEngine.Object.FindAnyObjectByType<Rivet.Game.RivetGame>();
var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var cs = UnityEngine.Object.FindAnyObjectByType<Rivet.Game.Cutscenes>();
var sceneField = typeof(Rivet.Game.Cutscenes).GetField("scene", f);
if (cs == null || !cs.Playing || (Rivet.Game.Cutscenes.Scene)sceneField.GetValue(cs) != which)
{
    System.Action then = () => { };
    typeof(Rivet.Game.RivetGame).GetMethod("PlayCutscene", f).Invoke(g, new object[] { which, then });
    cs = UnityEngine.Object.FindAnyObjectByType<Rivet.Game.Cutscenes>();
}
typeof(Rivet.Game.Cutscenes).GetMethod("ShowImage", f).Invoke(cs, new object[] { n });
UnityEngine.Camera.main.aspect = 16f / 9f;
return which + " " + n;
