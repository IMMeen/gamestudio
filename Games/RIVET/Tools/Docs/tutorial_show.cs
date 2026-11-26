// Power tutorial stills (v0.9.3): jumps the running game to a level, puts Rivet where he'd see the card (the bay that
// grants the power, or the level start) and opens the card. Reads the card id from Temp/tut.txt.
// Run with: unity command eval_file --file Tools/Docs/tutorial_show.cs (play mode). Opening a card marks it seen in
// PlayerPrefs ("rivet-tutorials-v1"): back that key up first and put it back afterwards (capture_tutorials.ps1 does).
UnityEngine.Application.runInBackground = true;
var id = System.IO.File.ReadAllText("Temp/tut.txt").Trim();
var game = UnityEngine.Object.FindAnyObjectByType<Rivet.Game.RivetGame>();
var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var T = typeof(Rivet.Game.RivetGame);
var tut = (Rivet.Game.PowerTutorial)T.GetField("tutorial", flags).GetValue(game);
tut.Close();
int level = 0;
if (id == "burst") level = Rivet.Sim.Levels.CityStart;
else if (id != "move") for (int i = 0; i < Rivet.Sim.Levels.Count; i++) if (Rivet.Sim.Levels.Get(i).cubby?.grants == id) { level = i; break; }
T.GetMethod("SelectLevel", flags).Invoke(game, new object[] { level });
T.GetMethod("Play", flags).Invoke(game, null);
tut.ClearQueue();
var sim = (Rivet.Sim.RivetSim)T.GetField("sim", flags).GetValue(game);
var c = sim.level.cubby;
if (id == "move") sim.x = 250;
else if (id != "burst" && c != null) { sim.x = (c.x0 + c.x1) / 2; sim.y = c.floor - Rivet.Sim.RivetSim.R - 1; }
sim.vx = 0; sim.vy = 0; sim.prevY = sim.y;
T.GetMethod("UpdateCamera", flags).Invoke(game, new object[] { 10f });
UnityEngine.Camera.main.aspect = 16f / 9f;
tut.Show(id);
return $"{id} over L{level + 1}";
