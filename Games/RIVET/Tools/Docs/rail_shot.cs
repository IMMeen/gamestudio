// Watcher rail captures (v0.13.5): Temp/rs.txt = "window level t" (the level's kind-0 glimpse frozen t seconds into its pass) or "descent level t" (the Well's descent clock frozen at t).
UnityEngine.Application.runInBackground = true;
Rivet.Game.RivetGame.NoSaveWrites = true;
var parts = System.IO.File.ReadAllText("Temp/rs.txt").Trim().Split(' ');
string what = parts[0]; int level = int.Parse(parts[1]); float tt = float.Parse(parts[2]);
var game = UnityEngine.Object.FindAnyObjectByType<Rivet.Game.RivetGame>();
var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var T = typeof(Rivet.Game.RivetGame);
var sim = (Rivet.Sim.RivetSim)T.GetField("sim", f).GetValue(game);
if (sim == null || sim.level.name != Rivet.Sim.Levels.Get(level).name)
{
    var tut = (Rivet.Game.PowerTutorial)T.GetField("tutorial", f).GetValue(game);
    tut.UseMemoryOnly("move,jump,double,slam,magnet,glide,burst"); if (tut.Open) tut.Close();
    T.GetMethod("SelectLevel", f).Invoke(game, new object[] { level });
    T.GetMethod("Play", f).Invoke(game, null);
    sim = (Rivet.Sim.RivetSim)T.GetField("sim", f).GetValue(game);
}
T.GetField("fade", f).SetValue(game, 0f);
sim.spawnGrace = 0; sim.hurtT = 1000;
UnityEngine.Time.timeScale = 0;
if (what == "window")
{
    var vf = (Rivet.Game.DeepStorageVisuals)T.GetField("vaultFx", f).GetValue(game);
    var list = (System.Collections.IList)typeof(Rivet.Game.DeepStorageVisuals).GetField("glimpseViews", f).GetValue(vf);
    foreach (var v in list)
    {
        var vt = v.GetType(); var def = (UnityEngine.Vector4)vt.GetField("def").GetValue(v);
        if ((int)def.w != 0) continue;
        vt.GetField("t").SetValue(v, tt);
        var slot = (UnityEngine.Rect)vt.GetField("slot").GetValue(v);
        sim.x = slot.center.x * 100f - 120; sim.y = 460 - Rivet.Sim.RivetSim.R - 1; sim.vx = 0; sim.vy = 0; sim.prevY = sim.y;
        break;
    }
}
else
{
    var w = sim.watcher;
    sim.x = w.def.doorX + 200; sim.y = w.def.y - Rivet.Sim.RivetSim.R - 1; sim.vx = 0; sim.vy = 0; sim.prevY = sim.y;
    var wv = UnityEngine.Object.FindAnyObjectByType<Rivet.Game.WatcherVisuals>();
    wv.hidden = false; wv.descentT = tt;
}
T.GetField("prevX", f).SetValue(game, sim.x); T.GetField("prevY", f).SetValue(game, sim.y);
T.GetMethod("UpdateCamera", f).Invoke(game, new object[] { 10f });
UnityEngine.Camera.main.aspect = 16f / 9f;
return $"{what} L{level + 1} t={tt}";
