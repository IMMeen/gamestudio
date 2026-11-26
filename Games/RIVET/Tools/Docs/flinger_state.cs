// Returns the first Flinger's state, clip timer, chunk count and Rivet's health, for polling.
var game = UnityEngine.Object.FindAnyObjectByType<Rivet.Game.RivetGame>();
var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var sim = (Rivet.Sim.RivetSim)typeof(Rivet.Game.RivetGame).GetField("sim", f).GetValue(game);
var fl = sim.flingers[0];
return $"{fl.state} t={fl.t:0.00} rubble={sim.rubble.Count} destroyed={fl.destroyed} health={sim.health} x={sim.x:0}";
