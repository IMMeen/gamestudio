// Deep Storage art captures: starts a level (if needed) and puts Rivet at "level x y [action]" from Temp/ds.txt.
// level is 0-based (0-4 = Levels 1-5). Actions: none (frozen), run (time runs, e.g. to let the Watcher's descent play),
// pin (Level 5 in the fight: tentacle 2 rears and pins beside Rivet, then time crawls so the pinned lash holds),
// breakN (the first N tentacles broken: the damage states), die (all broken: the death and the wreck), hatch (the
// hatches broken), rcharge / rfire / rslam (the nearest Roller frozen charging, firing, or slammed).
UnityEngine.Application.runInBackground = true;
var parts = System.IO.File.ReadAllText("Temp/ds.txt").Trim().Split(' ');
int level = int.Parse(parts[0]); float X = float.Parse(parts[1]), Y = float.Parse(parts[2]);
string act = parts.Length > 3 ? parts[3] : "";
var game = UnityEngine.Object.FindAnyObjectByType<Rivet.Game.RivetGame>();
var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var T = typeof(Rivet.Game.RivetGame);
var sim = (Rivet.Sim.RivetSim)T.GetField("sim", f).GetValue(game);
if (sim == null || sim.level.name != Rivet.Sim.Levels.Get(level).name || T.GetField("state", f).GetValue(game).ToString() == "Title")
{
    T.GetMethod("SelectLevel", f).Invoke(game, new object[] { level });
    T.GetMethod("Play", f).Invoke(game, null);
    sim = (Rivet.Sim.RivetSim)T.GetField("sim", f).GetValue(game);
}
T.GetField("fade", f).SetValue(game, 0f);
// no power tutorial cards in art captures (the run saves and restores the seen list: tutorial_prefs.cs)
var tut = (Rivet.Game.PowerTutorial)T.GetField("tutorial", f).GetValue(game);
tut.ClearQueue(); if (tut.Open) tut.Close();
UnityEngine.Time.timeScale = 1;
sim.spawnGrace = 0;
sim.health = sim.HexMax; sim.hurtT = act == "run" ? 1000 : 0;   // no hits while time runs for a shot
if (act != "pin") { sim.x = X; sim.y = Y - Rivet.Sim.RivetSim.R - 1; sim.vx = 0; sim.vy = 0; sim.prevY = sim.y; }
if (act == "pin" && sim.watcher != null)
{
    sim.x = X; sim.y = Y - Rivet.Sim.RivetSim.R - 1; sim.vx = 0; sim.vy = 0; sim.prevY = sim.y;
    var tn = sim.watcher.tentacles[2];
    tn.state = Rivet.Sim.RivetSim.TentacleState.Rear; tn.t = Rivet.Sim.RivetSim.RearTime(sim.watcher.Phase) - 0.05f; tn.aim = X + 230;
    UnityEngine.Time.timeScale = 0.04f;
}
if (act.StartsWith("break") && sim.watcher != null)
{
    // damage states: the first N tentacles broken (time runs, Rivet unhurt)
    int n = int.Parse(act.Substring(5));
    for (int k = 0; k < n && k < sim.watcher.tentacles.Count; k++) sim.watcher.tentacles[k].state = Rivet.Sim.RivetSim.TentacleState.Broken;
    sim.hurtT = 1000;
}
if (act == "die" && sim.watcher != null)
{
    foreach (var tn in sim.watcher.tentacles) tn.state = Rivet.Sim.RivetSim.TentacleState.Broken;
    sim.hurtT = 1000;
    sim.watcher.state = Rivet.Sim.RivetSim.WatcherState.Dying; sim.watcher.dyingT = 0;
}
if (act == "hatch") { foreach (var h in sim.hatches) h.broken = true; sim.hurtT = 1000; }   // the hatch slammed open: time runs
if (act is "rcharge" or "rfire" or "rslam")
{
    // the Roller nearest Rivet, frozen in a state: two-thirds through its charge, firing, or slammed
    Rivet.Sim.RivetSim.Roller best = null;
    foreach (var r in sim.rollers) if (best == null || UnityEngine.Mathf.Abs(r.x - X) < UnityEngine.Mathf.Abs(best.x - X)) best = r;
    if (best != null)
    {
        best.state = act == "rcharge" ? Rivet.Sim.RivetSim.RollerState.Charge : act == "rfire" ? Rivet.Sim.RivetSim.RollerState.Fire : Rivet.Sim.RivetSim.RollerState.Destroyed;
        best.t = act == "rcharge" ? Rivet.Sim.RivetSim.ROLLER_CHARGE * 0.66f : 0.02f;
    }
    sim.hurtT = 1000; UnityEngine.Time.timeScale = act == "rslam" ? 1 : 0;
}
if (act == "") UnityEngine.Time.timeScale = 0;
T.GetField("prevX", f).SetValue(game, sim.x); T.GetField("prevY", f).SetValue(game, sim.y);
T.GetMethod("UpdateCamera", f).Invoke(game, new object[] { 10f });
UnityEngine.Camera.main.aspect = 16f / 9f;
return $"L{level + 1} at {X},{Y} {act} watcher={(sim.watcher == null ? "-" : sim.watcher.state.ToString())}";
