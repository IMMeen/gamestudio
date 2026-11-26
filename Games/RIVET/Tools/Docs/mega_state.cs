// Returns the first Loader's state, hexagons and stun timer, for polling (Mega Loader captures).
var game = UnityEngine.Object.FindAnyObjectByType<Rivet.Game.RivetGame>();
var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var sim = (Rivet.Sim.RivetSim)typeof(Rivet.Game.RivetGame).GetField("sim", f).GetValue(game);
var l = sim.loaders[0];
return $"{l.state} t={l.t:0.00} recalT={l.recalT:0.00} hp={l.hp} downT={l.downT:0.00} x={l.x:0} spin={l.spin:0.00} health={sim.health} rx={sim.x:0}";
