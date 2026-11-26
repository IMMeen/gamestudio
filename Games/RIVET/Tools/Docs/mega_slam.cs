// Puts Rivet above the Mega Loader's head and slams (Temp/fl_ts.txt not used: runs at the scale in Temp/fl.txt's 4th value).
var game = UnityEngine.Object.FindAnyObjectByType<Rivet.Game.RivetGame>();
var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var sim = (Rivet.Sim.RivetSim)typeof(Rivet.Game.RivetGame).GetField("sim", f).GetValue(game);
var l = sim.loaders[0];
sim.x = l.x + 6; sim.y = l.def.y - l.H - 140; sim.vx = 0; sim.vy = 0; sim.prevY = sim.y; sim.grounded = false;
sim.coyote = 0;   // a teleported Rivet still has coyote time
sim.PressSlam();
UnityEngine.Time.timeScale = float.Parse(System.IO.File.ReadAllText("Temp/fl_ts.txt").Trim());
return "slam from " + sim.y;
