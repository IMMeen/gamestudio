using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using Rivet.Sim;
using UnityEngine;

namespace Rivet.Tests
{
    public class VerticalLevelsTests
    {
        const float Dt = RivetSim.STEP;

        static RivetSim Load(int i)
        => Levels.NewSim(i, 0);

        struct Plat { public float x0, x1, y; public Plat(float x0, float x1, float y) { this.x0 = x0; this.x1 = x1; this.y = y; } }

        // Gantry-climbing bot for the shaft levels (spec section 15: "Levels 8, 9: complete with no falls").
        // Standing on a platform, it picks the nearest platform above, runs at it, jumps near the gap,
        // steers in the air and double-jumps at the top of the arc if it is still below the target.
        static string ClimbBot(RivetSim sim, Plat exitLedge, float seconds)
        {
            var plats = new List<Plat>();
            foreach (var c in sim.catwalks) plats.Add(new Plat(c.x, c.x + c.w, c.y));
            plats.Add(exitLedge);
            float exitMid = sim.level.exit.x + RivetSim.EXIT_W / 2;
            var log = new StringBuilder();
            Plat? target = null; bool jumped = false, doubled = false; int lastDeaths = 0;

            for (int i = 0; i < seconds / Dt && sim.exiting <= 0; i++)
            {
                var inp = new SimInput { jumpHeld = true };
                float feet = sim.y + RivetSim.R;
                if (sim.grounded)
                {
                    jumped = doubled = false;
                    // next platform up: the lowest one clearly above Rivet's feet
                    Plat? best = null;
                    foreach (var p in plats)
                        if (p.y < feet - 20 && (best == null || p.y > best.Value.y)) best = p;
                    target = best;
                    if (target == null)
                    {
                        inp.move = (int)Mathf.Sign(exitMid - sim.x);
                    }
                    else
                    {
                        var t = target.Value;
                        float aimX = sim.x < t.x0 ? t.x0 : sim.x > t.x1 ? t.x1 : sim.x;
                        float dx = aimX - sim.x;
                        inp.move = Mathf.Abs(dx) > 2 ? (int)Mathf.Sign(dx) : 0;
                        // jump once within reach of the target's near edge (or already under it)
                        if (Mathf.Abs(dx) < 70) { sim.PressJump(); jumped = true; }
                    }
                }
                else if (target != null)
                {
                    var t = target.Value;
                    // rolled off an edge before jumping: use coyote time
                    if (!jumped && sim.coyote > 0) { sim.PressJump(); jumped = true; }
                    float mid = (t.x0 + t.x1) / 2;
                    // once above the target, steer to its middle; while rising beside it, push toward it
                    inp.move = (int)Mathf.Sign(mid - sim.x);
                    if (jumped && !doubled && sim.canDouble && sim.vy > -40 && feet > t.y - 4) { sim.PressJump(); doubled = true; }
                }
                else inp.move = (int)Mathf.Sign(exitMid - sim.x);

                sim.Step(Dt, inp);
                if (sim.deaths != lastDeaths) { lastDeaths = sim.deaths; log.Append($"fell at t={sim.runTime:0.0} target y={target?.y}; "); }
            }
            return log.ToString();
        }

        [Test]
        public void Level8_StairwellShaft_BotClimbsWithNoFalls()
        {
            var sim = Load(Levels.WarehouseStart + 8);
            Assert.IsTrue(sim.level.vertical);
            string log = ClimbBot(sim, new Plat(800, 1100, -1600), 90);
            Assert.Greater(sim.exiting, 0f, $"Bot should reach the exit; stopped at ({sim.x:0},{sim.y:0}). {log}");
            Assert.AreEqual(0, sim.deaths, log);
        }

        [Test]
        public void Level9_RustedStack_BotClimbsWithNoFalls()
        {
            var sim = Load(Levels.WarehouseStart + 9);
            Assert.IsTrue(sim.canDouble, "Double Jump carries over from the Level 7 bay");
            string log = ClimbBot(sim, new Plat(800, 1100, -2000), 120);
            Assert.Greater(sim.exiting, 0f, $"Bot should reach the exit; stopped at ({sim.x:0},{sim.y:0}). {log}");
            Assert.AreEqual(0, sim.deaths, log);
        }

        [Test]
        public void Level9_SomeGapsNeedADoubleJump()
        {
            // Spec: "every fifth gap needs a double jump" - i.e. some rises exceed the 126 px single-jump reach.
            var def = Levels.Get(Levels.WarehouseStart + 9);
            var ys = new List<float>(); foreach (var c in def.catwalks) ys.Add(c.y);
            ys.Sort((a, b) => b.CompareTo(a));
            int tall = 0; float prev = 460;
            foreach (var y in ys) { if (prev - y > 126) tall++; prev = y; }
            Assert.Greater(tall, 0);
        }

        [Test]
        public void Level10_ChainsHangFromMidShaftAnchors_AndAreLatchable()
        {
            var sim = Load(Levels.WarehouseStart + 10);
            Assert.AreEqual(4, sim.chains.Count);
            Assert.IsTrue(sim.canMagnet && sim.canDouble);
            foreach (var ch in sim.chains)
            {
                var s = Load(Levels.WarehouseStart + 10);
                var c = s.chains[sim.chains.IndexOf(ch)];
                s.x = c.End.x - 10; s.y = c.End.y; s.vx = 0; s.vy = 0; s.grounded = false;
                s.PressMagnet();
                for (int i = 0; i < 20 && s.chain == null; i++) s.Step(Dt, new SimInput { magKeyHeld = true });
                Assert.AreSame(c, s.chain, $"Chain at x={c.x} anchored at y={c.ay} should latch");
            }
        }

        [Test]
        public void Level10_ClimbChain_LetGoAndDoubleJump_ReachesTheGantryAbove()
        {
            // "latch, climb, let go and double-jump up through the gantry above" - chain 1 (x 660, anchor -1000,
            // hook at -660) hangs just right of the gantry at x 410-600, y -910. Climbing to the top and letting
            // go puts Rivet onto that gantry, 250 px above where it latched.
            var sim = Load(Levels.WarehouseStart + 10);
            var ch = sim.chains[1];
            sim.x = ch.End.x; sim.y = ch.End.y; sim.grounded = false;
            sim.PressMagnet();
            for (int i = 0; i < 20 && sim.chain == null; i++) sim.Step(Dt, new SimInput { magKeyHeld = true });
            Assert.AreSame(ch, sim.chain);
            for (int i = 0; i < 4 / Dt; i++) sim.Step(Dt, new SimInput { climb = -1 }); // climb to the top
            Assert.That(ch.d, Is.EqualTo(45).Within(0.1f));

            sim.PressJump(); // let go
            bool doubled = false; float best = sim.y;
            for (int i = 0; i < 2 / Dt; i++)
            {
                if (!doubled && sim.chain == null && sim.vy > -40) { sim.PressJump(); doubled = true; }
                sim.Step(Dt, new SimInput { jumpHeld = true, move = sim.x > 480 ? -1 : 0 });
                best = Mathf.Min(best, sim.y);
                if (sim.grounded) break;
            }
            Assert.AreEqual(0, sim.deaths);
            Assert.IsTrue(sim.grounded, $"Should land on a gantry (best height y={best:0})");
            Assert.That(sim.y, Is.EqualTo(-910 - RivetSim.R).Within(2f), $"Should be standing on the gantry at y -910 (y={sim.y:0})");
        }
    }
}
