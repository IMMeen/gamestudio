// Background-Flinger stills (v0.13.4): starts the level (the first call) and stands Rivet dx px before the chosen Flinger on the floor there, frozen
// settings from Temp/bg.txt: "level flingerIndex dx timeScale". Other Flingers are held off so only the chosen one throws.
UnityEngine.Application.runInBackground = true;
var parts = System.IO.File.ReadAllText("Temp/bg.txt").Trim().Split(' ');
int level = int.Parse(parts[0]), idx = int.Parse(parts[1]); float dx = float.Parse(parts[2]), ts = float.Parse(parts[3]);
var game = UnityEngine.Object.FindAnyObjectByType<Rivet.Game.RivetGame>();
var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var T = typeof(Rivet.Game.RivetGame);
var sim = (Rivet.Sim.RivetSim)T.GetField("sim", f).GetValue(game);
Rivet.Game.RivetGame.NoSaveWrites = true;   // never overwrite the player's saved progress
if (sim == null || sim.level.name != Rivet.Sim.Levels.Get(level).name)
{
    typeof(Rivet.Game.PowerTutorial).GetMethod("UseMemoryOnly").Invoke((Rivet.Game.PowerTutorial)T.GetField("tutorial", f).GetValue(game), new object[] { "move,jump,double,magnet,slam,glide,burst" });   // no cards, nothing saved
    T.GetMethod("SelectLevel", f).Invoke(game, new object[] { level });
    T.GetMethod("Play", f).Invoke(game, null);
    UnityEngine.Time.timeScale = 1;
    return "started";
}
T.GetField("fade", f).SetValue(game, 0f);
var tut = (Rivet.Game.PowerTutorial)T.GetField("tutorial", f).GetValue(game);
tut.ClearQueue(); if (tut.Open) tut.Close();
sim.spawnGrace = 0; sim.scampers.Clear(); sim.debrisOff = true; sim.health = 5; sim.rubble.Clear();
for (int k = 0; k < sim.flingers.Count; k++) { var fl = sim.flingers[k]; fl.state = Rivet.Sim.RivetSim.FlingerState.Patrol; fl.t = 0; fl.x = fl.def.x; fl.destroyed = false; if (k != idx) fl.destroyed = true; }
var target = sim.flingers[idx];
float X = target.def.x - dx, floor = sim.FloorBelow(X, 0);
for (int tries = 0; tries < 12 && floor > 3000; tries++) { X -= 50; floor = sim.FloorBelow(X, 0); }
sim.x = X; sim.y = floor - Rivet.Sim.RivetSim.R - 1; sim.vx = 0; sim.vy = 0; sim.prevY = sim.y; sim.grounded = true;
UnityEngine.Time.timeScale = ts;
T.GetField("prevX", f).SetValue(game, sim.x); T.GetField("prevY", f).SetValue(game, sim.y);
T.GetMethod("UpdateCamera", f).Invoke(game, new object[] { 10f });
UnityEngine.Camera.main.aspect = 16f / 9f;
return $"L{level + 1} flinger {idx} at {target.def.x} Rivet {X} floor {floor:0}";
