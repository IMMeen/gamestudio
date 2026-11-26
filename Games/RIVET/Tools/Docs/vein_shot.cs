// Vein/teleporter captures (v0.13.5): "level on" in Temp/vs.txt (level 0-based; on 1 = the keep-out, 0 = the old veins). Rebuilds the level through the
// game's own SelectLevel/Play and stands Rivet just before the exit, frozen. No tutorial cards, no progress written.
UnityEngine.Application.runInBackground = true;
Rivet.Game.RivetGame.NoSaveWrites = true;
var parts = System.IO.File.ReadAllText("Temp/vs.txt").Trim().Split(' ');
int level = int.Parse(parts[0]); Rivet.Game.DeepStorageVisuals.VeinKeepOutOn = parts[1] == "1";
var game = UnityEngine.Object.FindAnyObjectByType<Rivet.Game.RivetGame>();
var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var T = typeof(Rivet.Game.RivetGame);
var tut = (Rivet.Game.PowerTutorial)T.GetField("tutorial", f).GetValue(game);
tut.UseMemoryOnly("move,jump,double,slam,magnet,glide,burst"); if (tut.Open) tut.Close();
T.GetMethod("SelectLevel", f).Invoke(game, new object[] { level });
T.GetMethod("Play", f).Invoke(game, null);
var sim = (Rivet.Sim.RivetSim)T.GetField("sim", f).GetValue(game);
T.GetField("fade", f).SetValue(game, 0f);
UnityEngine.Time.timeScale = 1; sim.spawnGrace = 0; sim.hurtT = 1000;
float X = sim.level.exit.x - 200, Y = sim.level.exit.y;
sim.x = X; sim.y = Y - Rivet.Sim.RivetSim.R - 1; sim.vx = 0; sim.vy = 0; sim.prevY = sim.y;
UnityEngine.Time.timeScale = 0;
T.GetField("prevX", f).SetValue(game, sim.x); T.GetField("prevY", f).SetValue(game, sim.y);
T.GetMethod("UpdateCamera", f).Invoke(game, new object[] { 10f });
UnityEngine.Camera.main.aspect = 16f / 9f;
return $"L{level + 1} exit {sim.level.exit.x},{sim.level.exit.y} keepOut={parts[1]}";
