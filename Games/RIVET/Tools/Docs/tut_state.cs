var game = UnityEngine.Object.FindAnyObjectByType<Rivet.Game.RivetGame>();
var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var T = typeof(Rivet.Game.RivetGame);
var tut = (Rivet.Game.PowerTutorial)T.GetField("tutorial", flags).GetValue(game);
var sim = (Rivet.Sim.RivetSim)T.GetField("sim", flags).GetValue(game);
return $"showing={tut.Showing ?? "none"} queuedMove={tut.Queued("move")} seenMove={tut.Seen("move")} introRoll={T.GetField("introRollT", flags).GetValue(game)} exiting={sim.exiting} infuse={sim.infuse} state={T.GetField("state", flags).GetValue(game)} timeScale={UnityEngine.Time.timeScale} x={sim.x}";
