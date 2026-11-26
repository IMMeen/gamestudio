// Watcher yank strip (v0.13.5): "t" in Temp/yk.txt = seconds into the yank (0 = the last tentacle breaks). First call for a level starts the Well and
// breaks every tentacle; time then stays frozen and WatcherVisuals' death clock is set to t, so each frame of the strip is exact.
UnityEngine.Application.runInBackground = true;
Rivet.Game.RivetGame.NoSaveWrites = true;
float tt = float.Parse(System.IO.File.ReadAllText("Temp/yk.txt").Trim());
var game = UnityEngine.Object.FindAnyObjectByType<Rivet.Game.RivetGame>();
var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var T = typeof(Rivet.Game.RivetGame);
var sim = (Rivet.Sim.RivetSim)T.GetField("sim", f).GetValue(game);
if (sim == null || sim.level.name != Rivet.Sim.Levels.Get(Rivet.Sim.Levels.WellLevel).name || sim.watcher == null || sim.watcher.state == Rivet.Sim.RivetSim.WatcherState.Dormant && tt >= 0)
{
    var tut = (Rivet.Game.PowerTutorial)T.GetField("tutorial", f).GetValue(game);
    tut.UseMemoryOnly("move,jump,double,slam,magnet,glide,burst"); if (tut.Open) tut.Close();
    T.GetMethod("SelectLevel", f).Invoke(game, new object[] { Rivet.Sim.Levels.WellLevel });
    T.GetMethod("Play", f).Invoke(game, null);
    sim = (Rivet.Sim.RivetSim)T.GetField("sim", f).GetValue(game);
}
T.GetField("fade", f).SetValue(game, 0f);
UnityEngine.Time.timeScale = 0; sim.spawnGrace = 0; sim.hurtT = 1000;
var w = sim.watcher;
sim.x = w.def.cx + 330; sim.y = w.def.y - Rivet.Sim.RivetSim.R - 1; sim.vx = 0; sim.vy = 0; sim.prevY = sim.y;
var wv = UnityEngine.Object.FindAnyObjectByType<Rivet.Game.WatcherVisuals>();
wv.hidden = false;
foreach (var tn in w.tentacles) tn.state = Rivet.Sim.RivetSim.TentacleState.Broken;
w.state = Rivet.Sim.RivetSim.WatcherState.Dying; w.dyingT = tt;
var WT = typeof(Rivet.Game.WatcherVisuals);
WT.GetField("deathT", f).SetValue(wv, tt);
WT.GetField("seenState", f).SetValue(wv, Rivet.Sim.RivetSim.WatcherState.Dying);
T.GetField("prevX", f).SetValue(game, sim.x); T.GetField("prevY", f).SetValue(game, sim.y);
T.GetMethod("UpdateCamera", f).Invoke(game, new object[] { 10f });
UnityEngine.Camera.main.aspect = 16f / 9f;
return $"t={tt} watcher={w.state}";
