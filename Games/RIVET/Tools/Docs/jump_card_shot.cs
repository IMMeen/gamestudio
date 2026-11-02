// Jump card still (v0.9.6): starts Level 1 in the running game with Rivet at the Jump bay holding 6 orbs, so the bay
// drains, charges him and the game itself queues and opens the Jump card (about 5.5 s later). "ramp" in Temp/shot.txt
// instead puts him before the first ramp, with no card. The Roll card is marked seen first so it doesn't open: back up
// PlayerPrefs "rivet-tutorials-v1" around this (capture_jump_card.ps1 does). Run with eval_file (play mode).
UnityEngine.Application.runInBackground = true;
var what = System.IO.File.Exists("Temp/shot.txt") ? System.IO.File.ReadAllText("Temp/shot.txt").Trim() : "bay";
var game = UnityEngine.Object.FindAnyObjectByType<Rivet.Game.RivetGame>();
var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var T = typeof(Rivet.Game.RivetGame);
var tut = (Rivet.Game.PowerTutorial)T.GetField("tutorial", flags).GetValue(game);
tut.Close();
T.GetMethod("SelectLevel", flags).Invoke(game, new object[] { 0 });
T.GetMethod("Play", flags).Invoke(game, null);
tut.ClearQueue();
if (!tut.Seen("move")) { tut.Show("move"); tut.Close(); }
var sim = (Rivet.Sim.RivetSim)T.GetField("sim", flags).GetValue(game);
var c = sim.level.cubby;
if (what == "ramp") { sim.x = 640; sim.y = 460 - Rivet.Sim.RivetSim.R - 1; }
else { sim.wallet = 6; sim.x = (c.x0 + c.x1) / 2; sim.y = c.floor - Rivet.Sim.RivetSim.R - 1; }
sim.vx = 0; sim.vy = 0; sim.prevY = sim.y;
T.GetMethod("UpdateCamera", flags).Invoke(game, new object[] { 10f });
UnityEngine.Camera.main.aspect = 16f / 9f;
return $"{what}: L1 at x {sim.x}, wallet {sim.wallet}, jump seen {tut.Seen("jump")}";
