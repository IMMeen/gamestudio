var game = UnityEngine.Object.FindAnyObjectByType<Rivet.Game.RivetGame>();
var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var sim = (Rivet.Sim.RivetSim)typeof(Rivet.Game.RivetGame).GetField("sim", f).GetValue(game);
var parts = System.IO.File.ReadAllText("Temp/bg.txt").Trim().Split(' '); int idx = int.Parse(parts[1]);
var fl = sim.flingers[idx];
return $"{fl.state} t={fl.t:0.00} rubble={sim.rubble.Count} health={sim.health} x={sim.x:0} sees={fl.sees}";
