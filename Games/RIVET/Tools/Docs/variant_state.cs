// returns "laser lock alarmT state" of the first Lookout/Climber (kind in Temp/fl.txt's 5th word: lookout|climber)
var game = UnityEngine.Object.FindAnyObjectByType<Rivet.Game.RivetGame>();
var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var sim = (Rivet.Sim.RivetSim)typeof(Rivet.Game.RivetGame).GetField("sim", f).GetValue(game);
var kind = System.IO.File.ReadAllText("Temp/fl.txt").Trim().Split(' ')[4] == "lookout" ? 1 : 2;
foreach (var s in sim.scampers) if (s.def.kind == kind) return $"{s.laser} {s.lock_} {s.alarmT} {s.state} {s.climbing}";
return "none";
