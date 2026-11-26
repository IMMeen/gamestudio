// Power-card flow check in the running game (v0.13.5): fresh in-memory profile, picks Level 1 or 29 through the game's own
// SelectLevel/Play and reports the state every half second via Temp/tut_log.txt. Run with eval_file in play mode.
UnityEngine.Application.runInBackground = true;
Rivet.Game.RivetGame.NoSaveWrites = true;
var game = UnityEngine.Object.FindAnyObjectByType<Rivet.Game.RivetGame>();
var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var T = typeof(Rivet.Game.RivetGame);
var tut = (Rivet.Game.PowerTutorial)T.GetField("tutorial", flags).GetValue(game);
tut.Close();
int lvl = int.Parse(System.IO.File.ReadAllText("Temp/tut_level.txt").Trim());
tut.UseMemoryOnly(System.IO.File.Exists("Temp/tut_seen.txt") ? System.IO.File.ReadAllText("Temp/tut_seen.txt").Trim() : "");
T.GetMethod("SelectLevel", flags).Invoke(game, new object[] { lvl });
T.GetMethod("Play", flags).Invoke(game, null);
return $"level {lvl + 1} selected; queuedMove={tut.Queued("move")}";
