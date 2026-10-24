// Act Two spec stills: starts a level (if needed) and puts Rivet at "level x y [action]" from Temp/act2.txt.
// level is 0-based (16-18 for Levels 17-19 since build v0.8.0). Run it twice for a new level: the level's start resets Rivet. Actions:
// none (frozen), pileN (the N nearest Scampers cling on, frozen), glide (gliding right, frozen), tremor (time runs, so
// the tremor started at x can loosen debris), burst (fire a Static Burst, slow).
UnityEngine.Application.runInBackground = true;
var parts = System.IO.File.ReadAllText("Temp/act2.txt").Trim().Split(' ');
int level = int.Parse(parts[0]); float X = float.Parse(parts[1]), Y = float.Parse(parts[2]);
string act = parts.Length > 3 ? parts[3] : "";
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
UnityEngine.Time.timeScale = 1;
sim.spawnGrace = 0;
sim.x = X; sim.y = Y - Rivet.Sim.RivetSim.R - 1; sim.vx = 0; sim.vy = 0; sim.prevY = sim.y;
if (act.StartsWith("pile"))
{
    int n = int.Parse(act.Substring(4));
    sim.clingers.Clear();
    var near = new System.Collections.Generic.List<Rivet.Sim.RivetSim.Scamper>(sim.scampers);
    near.Sort((a, b) => UnityEngine.Mathf.Abs(a.x - X).CompareTo(UnityEngine.Mathf.Abs(b.x - X)));
    for (int k = 0; k < n && k < near.Count; k++) { near[k].state = Rivet.Sim.RivetSim.ScamperState.Cling; sim.clingers.Add(near[k]); }
    for (int k = 0; k < sim.clingers.Count; k++) { var o = Rivet.Sim.RivetSim.PileOffset(k); sim.clingers[k].x = sim.x + o.x; sim.clingers[k].y = sim.y + o.y; }
}
if (act == "glide") { sim.y -= 120; sim.prevY = sim.y; sim.vx = 380; sim.glideArmed = true; sim.gliding = true; sim.vy = 70; UnityEngine.Time.timeScale = 0; }
if (act == "" || act.StartsWith("pile")) UnityEngine.Time.timeScale = 0;   // frozen where it was put
if (act == "burst") { sim.burstCool = 0; sim.PressBurst(); UnityEngine.Time.timeScale = 0.03f; }
T.GetField("prevX", f).SetValue(game, sim.x); T.GetField("prevY", f).SetValue(game, sim.y);
T.GetMethod("UpdateCamera", f).Invoke(game, new object[] { 10f });
UnityEngine.Camera.main.aspect = 16f / 9f;
return $"L{level + 1} at {X},{Y} {act}";
