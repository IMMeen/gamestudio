// Spec stills: jumps the running game to a level and puts Rivet at a named spot. Reads "level spot" from
// Temp/shot.txt, where level is 0-13 (0-based) and spot is "start", "mid" (the middle checkpoint) or "exit" (just before the exit).
// Run with: unity command eval_file --file Tools/Docs/shot_goto.cs (play mode).
UnityEngine.Application.runInBackground = true;
var parts = System.IO.File.ReadAllText("Temp/shot.txt").Trim().Split(' ');
int level = int.Parse(parts[0]); string spot = parts[1];
var game = UnityEngine.Object.FindAnyObjectByType<Rivet.Game.RivetGame>();
var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
typeof(Rivet.Game.RivetGame).GetMethod("SelectLevel", flags).Invoke(game, new object[] { level });
typeof(Rivet.Game.RivetGame).GetMethod("Play", flags).Invoke(game, null);
var sim = (Rivet.Sim.RivetSim)typeof(Rivet.Game.RivetGame).GetField("sim", flags).GetValue(game);
UnityEngine.Vector2 p;
if (spot == "exit") p = new UnityEngine.Vector2(sim.level.exit.x - 70, sim.level.exit.y);
else if (spot == "mid") p = sim.checkpoints[sim.checkpoints.Count / 2].pos;
else p = sim.checkpoints[0].pos;
sim.x = p.x; sim.y = p.y - Rivet.Sim.RivetSim.R - 1; sim.vx = 0; sim.vy = 0; sim.prevY = sim.y;
typeof(Rivet.Game.RivetGame).GetMethod("UpdateCamera", flags).Invoke(game, new object[] { 10f });
UnityEngine.Camera.main.aspect = 16f / 9f;
return $"L{level + 1} {spot} at {p}";
