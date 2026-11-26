// Flinger stills: starts the level (if needed) and puts Rivet at "level x y timeScale [burst]" from Temp/fl.txt, then lets
// time run at timeScale so the Flinger's states can be caught one by one (poll with flinger_state.cs).
UnityEngine.Application.runInBackground = true;
var parts = System.IO.File.ReadAllText("Temp/fl.txt").Trim().Split(' ');
int level = int.Parse(parts[0]); float X = float.Parse(parts[1]), Y = float.Parse(parts[2]); float ts = float.Parse(parts[3]);
string act = parts.Length > 4 ? parts[4] : "";
var game = UnityEngine.Object.FindAnyObjectByType<Rivet.Game.RivetGame>();
var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var T = typeof(Rivet.Game.RivetGame);
var sim = (Rivet.Sim.RivetSim)T.GetField("sim", f).GetValue(game);
if (sim == null || sim.level.name != Rivet.Sim.Levels.Get(level).name)
{
    T.GetMethod("SelectLevel", f).Invoke(game, new object[] { level });
    T.GetMethod("Play", f).Invoke(game, null);
    sim = (Rivet.Sim.RivetSim)T.GetField("sim", f).GetValue(game);
}
T.GetField("fade", f).SetValue(game, 0f);
var tut = (Rivet.Game.PowerTutorial)T.GetField("tutorial", f).GetValue(game);
tut.ClearQueue(); if (tut.Open) tut.Close();   // no power cards over the stills
if (Y <= 0) Y = sim.FloorBelow(X, 150);
sim.spawnGrace = 0; sim.debrisOff = true; sim.health = 5;
int keep = act.StartsWith("lookout") ? 1 : act == "climber" ? 2 : 0;
foreach (var sc in sim.scampers) if (act != "all" && sc.def.kind != keep) sc.state = Rivet.Sim.RivetSim.ScamperState.Destroyed; else { sc.state = Rivet.Sim.RivetSim.ScamperState.Wander; sc.x = sc.def.x; sc.y = sc.def.y; sc.laser = false; sc.lock_ = 0; sc.alarmT = 0; sc.alarmCool = 0; }
foreach (var fl in sim.flingers) { fl.destroyed = false; fl.state = Rivet.Sim.RivetSim.FlingerState.Patrol; fl.t = 0; fl.x = fl.def.x; }
sim.rubble.Clear();
sim.x = X; sim.y = Y - Rivet.Sim.RivetSim.R - 1; sim.vx = 0; sim.vy = 0; sim.prevY = sim.y;
foreach (var sc in sim.scampers) if (sc.def.kind == 1)
{
    if (act == "lookout_lock") { sc.laser = true; sc.lock_ = 0.6f; sc.alarmCool = 99; sc.alarmT = 0; }
    if (act == "lookout_alarm") { sc.laser = true; sc.lock_ = 1f; sc.alarmCool = 99; sc.alarmT = 1.3f; sc.flash = 0.5f; }
}
UnityEngine.Time.timeScale = ts;
if (act == "burst") { sim.burstCool = 0; sim.PressBurst(); }
T.GetField("prevX", f).SetValue(game, sim.x); T.GetField("prevY", f).SetValue(game, sim.y);
T.GetMethod("UpdateCamera", f).Invoke(game, new object[] { 10f });
UnityEngine.Camera.main.aspect = 16f / 9f;
return $"L{level + 1} at {X},{Y} ts {ts} {act}";
