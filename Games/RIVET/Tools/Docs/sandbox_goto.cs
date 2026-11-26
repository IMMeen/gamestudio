// Sandbox stills: starts the sandbox (if needed) and puts Rivet at "x y [shield|burst|glide]" from Temp/sandbox.txt.
UnityEngine.Application.runInBackground = true;
var parts = System.IO.File.ReadAllText("Temp/sandbox.txt").Trim().Split(' ');
float X = float.Parse(parts[0]), Y = float.Parse(parts[1]);
string act = parts.Length > 2 ? parts[2] : "";
var game = UnityEngine.Object.FindAnyObjectByType<Rivet.Game.RivetGame>();
var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var T = typeof(Rivet.Game.RivetGame);
var sim = (Rivet.Sim.RivetSim)T.GetField("sim", f).GetValue(game);
if (sim == null || sim.level.name != "Sandbox") { T.GetMethod("PlaySandbox", f).Invoke(game, null); sim = (Rivet.Sim.RivetSim)T.GetField("sim", f).GetValue(game); }
T.GetField("fade", f).SetValue(game, 0f);   // no fade-in: frozen shots would stay black
UnityEngine.Time.timeScale = 1;
sim.x = X; sim.y = Y - Rivet.Sim.RivetSim.R - 1; sim.vx = 0; sim.vy = 0; sim.prevY = sim.y;
if (act == "shield") { sim.shieldT = Rivet.Sim.RivetSim.SHIELD_TIME; UnityEngine.Time.timeScale = 0; }   // frozen: the shield needs the button held
if (act == "burst") { sim.burstCool = 0; sim.PressBurst(); UnityEngine.Time.timeScale = 0.03f; }   // slow motion so the ring is still out at capture
if (act == "glide") { sim.y -= 120; sim.prevY = sim.y; sim.vx = 380; sim.glideArmed = true; sim.gliding = true; sim.vy = 70; UnityEngine.Time.timeScale = 0; }
T.GetField("prevX", f).SetValue(game, sim.x); T.GetField("prevY", f).SetValue(game, sim.y);   // the drawn position interpolates from these
T.GetMethod("UpdateCamera", f).Invoke(game, new object[] { 10f });
UnityEngine.Camera.main.aspect = 16f / 9f;
return $"at {X},{Y} {act}";
