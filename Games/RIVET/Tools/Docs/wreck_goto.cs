// Wreck stills (v0.13.3): starts the level and stands Rivet on the first floor found below y 0 at x ("level x [fromY]" in Temp/wr.txt), frozen,
// so a wreck's roof or an upside-down wreck's underside can be seen with his feet on it.
UnityEngine.Application.runInBackground = true;
var parts = System.IO.File.ReadAllText("Temp/wr.txt").Trim().Split(' ');
int level = int.Parse(parts[0]); float X = float.Parse(parts[1]); float fromY = parts.Length > 2 ? float.Parse(parts[2]) : 0;
var game = UnityEngine.Object.FindAnyObjectByType<Rivet.Game.RivetGame>();
var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var T = typeof(Rivet.Game.RivetGame);
var sim = (Rivet.Sim.RivetSim)T.GetField("sim", f).GetValue(game);
if (sim == null || sim.level.name != Rivet.Sim.Levels.Get(level).name)
{
    T.GetMethod("SelectLevel", f).Invoke(game, new object[] { level });
    T.GetMethod("Play", f).Invoke(game, null);
    sim = (Rivet.Sim.RivetSim)T.GetField("sim", f).GetValue(game);
    UnityEngine.Time.timeScale = 1;   // let the level start (the title fade needs time to pass); the next call places him
    return "started";
}
T.GetField("fade", f).SetValue(game, 0f);
var tut = (Rivet.Game.PowerTutorial)T.GetField("tutorial", f).GetValue(game);
tut.ClearQueue(); if (tut.Open) tut.Close();
sim.spawnGrace = 0; sim.scampers.Clear(); sim.flingers.Clear(); sim.debrisOff = true; sim.health = 5;
float floor = sim.FloorBelow(X, fromY);
sim.x = X; sim.y = floor - Rivet.Sim.RivetSim.R - 0.5f; sim.vx = 0; sim.vy = 0; sim.prevY = sim.y; sim.grounded = true;
UnityEngine.Time.timeScale = 0;
T.GetField("prevX", f).SetValue(game, sim.x); T.GetField("prevY", f).SetValue(game, sim.y);
T.GetMethod("UpdateCamera", f).Invoke(game, new object[] { 10f });
UnityEngine.Camera.main.aspect = 16f / 9f;
return $"L{level + 1} x {X} floor {floor:0} y {sim.y:0}";
