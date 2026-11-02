// Level 6 start check (v0.9.7) in the running game, with the player's saved level edits as the game loads them.
// Temp/shot.txt: "cut" plays the end of Level 5 into the teleporter cutscene and its hand-off (about 15 s), "skip" does
// the same and skips the cutscene, "state" reports where Rivet is. Run with eval_file (play mode).
UnityEngine.Application.runInBackground = true;
var what = System.IO.File.ReadAllText("Temp/shot.txt").Trim();
var game = UnityEngine.Object.FindAnyObjectByType<Rivet.Game.RivetGame>();
var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var T = typeof(Rivet.Game.RivetGame);
var sim = (Rivet.Sim.RivetSim)T.GetField("sim", flags).GetValue(game);
if (what == "state")
{
    var tut = (Rivet.Game.PowerTutorial)T.GetField("tutorial", flags).GetValue(game);
    tut.ClearQueue(); tut.Close();   // the power cards waiting at the level start would cover the floor
    return $"level {(int)T.GetField("levelIndex", flags).GetValue(game) + 1} '{sim.level.name}', state {T.GetField("state", flags).GetValue(game)}, x {sim.x:0} y {sim.y:0}, grounded {sim.grounded}, deaths {sim.deaths}, floor top at x 60: {(sim.InSolid(60, 433) ? "432 (saved edit)" : "460 (code)")}";
}
T.GetMethod("SelectLevel", flags).Invoke(game, new object[] { Rivet.Sim.Levels.WarehouseStart - 1 });
T.GetMethod("Play", flags).Invoke(game, null);
T.GetMethod("AdvanceFromCleared", flags).Invoke(game, null);
if (what == "skip")
{
    var cuts = T.GetField("cutscenes", flags).GetValue(game);
    var all = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
    cuts.GetType().GetProperty("Skipped", all).GetSetMethod(true).Invoke(cuts, new object[] { true });   // as the Skip button / Esc
    cuts.GetType().GetMethod("Finish", all, null, System.Type.EmptyTypes, null).Invoke(cuts, null);
}
return what + " started";
