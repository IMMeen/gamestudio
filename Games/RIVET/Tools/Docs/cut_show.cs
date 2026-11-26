// Starts the cutscene named in Temp/cut.txt ("Intro", "Teleporter" or "Rooftop") and jumps its clock to the time given
// after it ("Teleporter 9.5"), so a capture lands there. Since build v0.8.3 every cutscene runs on one clock.
UnityEngine.Application.runInBackground = true;
var parts = System.IO.File.ReadAllText("Temp/cut.txt").Trim().Split(' ');
var which = (Rivet.Game.Cutscenes.Scene)System.Enum.Parse(typeof(Rivet.Game.Cutscenes.Scene), parts[0]);
float at = parts.Length > 1 ? float.Parse(parts[1]) : 0;
var g = UnityEngine.Object.FindAnyObjectByType<Rivet.Game.RivetGame>();
Rivet.Game.RivetGame.NoSaveWrites = true;
{ var tt = (Rivet.Game.PowerTutorial)typeof(Rivet.Game.RivetGame).GetField("tutorial", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(g); tt.UseMemoryOnly("move,jump,double,slam,magnet,glide,burst"); if (tt.Open) tt.Close(); }
var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var cs = (Rivet.Game.Cutscenes)typeof(Rivet.Game.RivetGame).GetField("cutscenes", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(UnityEngine.Object.FindAnyObjectByType<Rivet.Game.RivetGame>());
var sceneField = typeof(Rivet.Game.Cutscenes).GetField("scene", f);
if (cs == null || !cs.Playing || (Rivet.Game.Cutscenes.Scene)sceneField.GetValue(cs) != which)
{
    System.Action then = () => { };
    typeof(Rivet.Game.RivetGame).GetMethod("PlayCutscene", f).Invoke(g, new object[] { which, then });
    cs = (Rivet.Game.Cutscenes)typeof(Rivet.Game.RivetGame).GetField("cutscenes", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(UnityEngine.Object.FindAnyObjectByType<Rivet.Game.RivetGame>());
}
typeof(Rivet.Game.Cutscenes).GetField("prevIntroT", f).SetValue(cs, at - 0.02f);
typeof(Rivet.Game.Cutscenes).GetField("introT", f).SetValue(cs, at - 0.01f);
UnityEngine.Camera.main.aspect = 16f / 9f;
UnityEngine.Time.timeScale = parts.Length > 2 && parts[2] == "freeze" ? 0.02f : 1f;   // "Intro 17 freeze": the clock crawls so a capture lands where it was jumped to
return which + " " + at;
