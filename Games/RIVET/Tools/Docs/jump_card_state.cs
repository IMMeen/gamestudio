// Reports the running game's tutorial card and Rivet's state (for capture_jump_card.ps1).
var game = UnityEngine.Object.FindAnyObjectByType<Rivet.Game.RivetGame>();
var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var T = typeof(Rivet.Game.RivetGame);
var tut = (Rivet.Game.PowerTutorial)T.GetField("tutorial", flags).GetValue(game);
var sim = (Rivet.Sim.RivetSim)T.GetField("sim", flags).GetValue(game);
return $"showing {tut.Showing ?? "none"}, canJump {sim.canJump}, infuse {sim.infuse:0.0}, bayOpen {sim.bayOpen}, wallet {sim.wallet}, orbs {sim.orbs.Count}";
