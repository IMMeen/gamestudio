using System.Collections.Generic;
using NUnit.Framework;
using Rivet.Sim;
using UnityEngine;

namespace Rivet.Tests
{
    // The Mega Loader (Matt, 2026-11-09): 50% larger, spin slash, beaten by Burst (stun) then a double-jump Slam on the head.
    public class MegaLoaderTests
    {
        const float Dt = RivetSim.STEP, Floor = 460;

        // flat arena, the Mega Loader on x 500-2500 starting at 1500 facing left
        static RivetSim Arena(float startX = 1500)
        {
            var def = new LevelDef
            {
                name = "MegaArena", xMax = 3000,
                polys = new List<Vector2[]>
                {
                    new[] { new Vector2(-300, 1100), new Vector2(-300, -300), new Vector2(-60, -300), new Vector2(-60, Floor), new Vector2(2900, Floor), new Vector2(2900, 1100) },
                },
                checkpoints = new List<Vector2> { new(60, Floor) }, exit = new Vector2(2700, Floor),
            };
            def.loaders.Add(new LoaderDef(startX, Floor, 500, 2500, -1, 0, mega: true));
            return new RivetSim(def, 0, true, true) { canBurst = true, canShield = true, canSlam = true, canDouble = true };
        }

        static void Place(RivetSim sim, float x)
        {
            sim.x = x; sim.y = Floor - RivetSim.R - 1; sim.vx = sim.vy = 0; sim.prevY = sim.y; sim.grounded = true; sim.spawnGrace = 0;
        }

        static float Run(RivetSim sim, float seconds, System.Func<RivetSim, SimInput> policy, System.Func<RivetSim, bool> until = null)
        {
            int n = Mathf.RoundToInt(seconds / Dt);
            for (int i = 0; i < n; i++)
            {
                sim.events.Clear();
                sim.Step(Dt, policy(sim));
                if (until != null && until(sim)) return i * Dt;
            }
            return seconds;
        }

        static SimInput Still(RivetSim s) => default;

        [Test]
        public void ItIsFortyTwoPercentLarger_AndHasThreeRedHexagons()
        {
            var sim = Arena(); var l = sim.loaders[0];
            Assert.AreEqual(RivetSim.LOADER_HW * 1.425f, l.Hw, 1e-3f);
            Assert.AreEqual(1.425f, l.S, 1e-4f);
            Assert.Greater(l.H, RivetSim.LOADER_H * 1.3f, "a head high above a Heavy Loader's");
            Assert.AreEqual(3, l.hpMax);
            Assert.AreEqual(3f, l.hp, 1e-4f);
            Assert.AreEqual(RivetSim.LOADER_DAMAGE, 1f);
        }

        [Test]
        public void SpinSlash_IsTelegraphed_ThenRushesToTheEdgeOnRivetsSide_ThenRecalibrates()
        {
            var sim = Arena(); var l = sim.loaders[0]; Place(sim, 2100);   // 600 px to its right
            float tWind = -1, tRush = -1, tRecal = -1, t = 0; float xWind = 0;
            Run(sim, 12, Still, s =>
            {
                t += Dt;
                if (s.events.Contains(SimEvent.MegaSpinWind) && tWind < 0) { tWind = t; xWind = l.x; }
                if (s.events.Contains(SimEvent.MegaSpinRush) && tRush < 0) tRush = t;
                if (s.events.Contains(SimEvent.MegaRecal)) { tRecal = t; return true; }
                return false;
            });
            Assert.Greater(tWind, 0, "it started a spin");
            Assert.AreEqual(RivetSim.SPIN_WIND, tRush - tWind, 0.05f, "the wind-up is the telegraph");
            Assert.AreEqual(1, l.spinDir, "towards the side Rivet is on");
            Assert.AreEqual(2500, l.x, 1f, "to the end of the strip: the edge of the arena");
            Assert.AreEqual((2500 - xWind) / RivetSim.SPIN_SPEED, tRecal - tRush, 0.1f);
            Assert.AreEqual(LoaderStateOf(l), RivetSim.LoaderState.Recal);
        }

        static RivetSim.LoaderState LoaderStateOf(RivetSim.Loader l) => l.state;

        [Test]
        public void SpinSlash_GoesLeft_WhenRivetIsOnTheLeft()
        {
            var sim = Arena(); Place(sim, 800);
            Run(sim, 12, Still, s => s.loaders[0].state == RivetSim.LoaderState.Recal);
            Assert.AreEqual(500, sim.loaders[0].x, 1f);
            Assert.AreEqual(-1, sim.loaders[0].spinDir);
        }

        [Test]
        public void RollingLow_UnderTheBlades_IsSafe()
        {
            var sim = Arena(); Place(sim, 2000);
            float h0 = sim.health;
            Run(sim, 12, Still, s => s.loaders[0].state == RivetSim.LoaderState.Recal);
            Assert.AreEqual(RivetSim.LoaderState.Recal, sim.loaders[0].state);
            Assert.AreEqual(h0, sim.health, 1e-4f, "on the floor, Rivet is under the spinning claws");
        }

        [Test]
        public void BeingInTheBand_WhileItSpins_CostsAHexagon()
        {
            var sim = Arena(); Place(sim, 2000);
            float h0 = sim.health; bool placed = false;
            Run(sim, 12, s =>
            {
                var l = s.loaders[0];
                if (!placed && l.state == RivetSim.LoaderState.SpinRush && Mathf.Abs(l.x - s.x) < 300 && l.x < s.x) { s.y = Floor - 120; s.grounded = false; s.vy = 0; s.vx = 0; placed = true; }
                return default;
            }, s => s.health < h0);
            Assert.IsTrue(placed);
            Assert.AreEqual(h0 - RivetSim.LOADER_DAMAGE, sim.health, 1e-4f, "a hexagon off, no more");
        }

        [Test]
        public void AShield_BlocksTheClaws()
        {
            var sim = Arena(); Place(sim, 2000);
            float h0 = sim.health; bool placed = false, blocked = false;
            Run(sim, 12, s =>
            {
                var l = s.loaders[0];
                if (!placed && l.state == RivetSim.LoaderState.SpinRush && Mathf.Abs(l.x - s.x) < 300 && l.x < s.x) { s.y = Floor - 120; s.grounded = false; s.vy = 0; s.vx = 0; placed = true; }
                return new SimInput { shieldHeld = placed };   // the shield goes up as the claws near (it only lasts a moment)
            }, s => { blocked |= s.events.Contains(SimEvent.ShieldBlock); return blocked; });
            Assert.IsTrue(blocked); Assert.AreEqual(h0, sim.health, 1e-4f);
        }

        [Test]
        public void ABurst_IsShruggedOff_UnlessItIsRecalibrating()
        {
            var sim = Arena(); var l = sim.loaders[0]; Place(sim, 1500 - 100);
            sim.PressBurst(); sim.Step(Dt, default);
            Assert.AreEqual(0, l.downT, "not recalibrating: no effect");
            Assert.AreEqual(3f, l.hp, 1e-4f);
            // now let it spin to the edge and recalibrate, and reach it
            sim = Arena(); l = sim.loaders[0]; Place(sim, 2100);
            Run(sim, 12, Still, s => s.loaders[0].state == RivetSim.LoaderState.Recal);
            Place(sim, l.x - l.Hw - 30);
            sim.burstCool = 0; sim.PressBurst(); sim.Step(Dt, default); sim.Step(Dt, default);
            Assert.Greater(l.downT, RivetSim.MEGA_STUB - 0.1f, "stubbed");
            Assert.AreEqual(3f, l.hp, 1e-4f, "a Burst does no damage");
            Assert.IsFalse(l.destroyed);
        }

        // Rivet above its head, slamming down onto it: the landing is detected on the head's top, since it is solid.
        static bool SlamOnto(RivetSim sim, RivetSim.Loader l, float dx)
        {
            sim.x = l.x + dx; sim.y = l.def.y - l.H - 120; sim.vx = 0; sim.vy = 0; sim.prevY = sim.y; sim.grounded = false;
            sim.PressSlam();
            bool landed = false;
            for (int i = 0; i < 2 / Dt && !landed; i++) { sim.events.Clear(); sim.Step(Dt, default); landed |= sim.events.Contains(SimEvent.SlamLand); }
            return landed;
        }

        [Test]
        public void ASlamOnTheHead_OfAStunnedMegaLoader_TakesHalfAHexagon()
        {
            var sim = Arena(); var l = sim.loaders[0]; l.state = RivetSim.LoaderState.Recal; l.recalT = 3; l.downT = RivetSim.MEGA_STUB; l.x = 1500;
            Assert.IsTrue(SlamOnto(sim, l, 10));
            Assert.AreEqual(3f - RivetSim.MEGA_SLAM_DAMAGE, l.hp, 1e-4f);
            Assert.LessOrEqual(l.downT, RivetSim.MEGA_JOLT + 0.05f, "jolted awake in a moment");
        }

        [Test]
        public void ASlam_OnItsHead_WhileItIsNotStunned_StillTakesHalfAHexagon()
        {
            var sim = Arena(); var l = sim.loaders[0];
            Assert.IsTrue(SlamOnto(sim, l, 10));
            Assert.AreEqual(3f - RivetSim.MEGA_SLAM_DAMAGE, l.hp, 1e-4f);
        }

        [Test]
        public void ASlam_WhileItSpins_DoesNothing()
        {
            var sim = Arena(); var l = sim.loaders[0]; l.state = RivetSim.LoaderState.SpinRush; l.spin = 1;
            SlamOnto(sim, l, 10);
            Assert.AreEqual(3f, l.hp, 1e-4f);
        }

        [Test]
        public void AStaticBurst_NeverHurtsIt()
        {
            var sim = Arena(); var l = sim.loaders[0]; l.state = RivetSim.LoaderState.Recal; l.recalT = 3;
            Place(sim, l.x + l.Hw + 20);
            sim.PressBurst(); sim.Step(Dt, default); sim.Step(Dt, default);
            Assert.AreEqual(3f, l.hp, 1e-4f);
        }

        [Test]
        public void ASlam_OnTheFloor_BesideTheMegaLoader_TakesHalfAHexagon()
        {
            var sim = Arena(); var l = sim.loaders[0]; l.state = RivetSim.LoaderState.Recal; l.recalT = 3; l.downT = RivetSim.MEGA_STUB;
            sim.x = l.x + l.Hw + 40; sim.y = 300; sim.vy = 0; sim.prevY = sim.y; sim.grounded = false;
            sim.PressSlam();
            Run(sim, 2, Still, s => s.events.Contains(SimEvent.SlamLand));
            Assert.AreEqual(3f - RivetSim.MEGA_SLAM_DAMAGE, l.hp, 1e-4f);
        }

        [Test]
        public void AHeavyLoaderIsUnchanged_BurstStillTakesAHexagon()
        {
            var def = new LevelDef { name = "Plain", xMax = 3000, polys = new List<Vector2[]> { new[] { new Vector2(-300, 1100), new Vector2(-300, -300), new Vector2(-60, -300), new Vector2(-60, Floor), new Vector2(2900, Floor), new Vector2(2900, 1100) } }, checkpoints = new List<Vector2> { new(60, Floor) }, exit = new Vector2(2700, Floor) };
            def.loaders.Add(new LoaderDef(1500, Floor, 1300, 1700, -1));
            var sim = new RivetSim(def, 0, true, true) { canBurst = true };
            Place(sim, 1500 - RivetSim.LOADER_HW - 40);
            sim.PressBurst(); sim.Step(Dt, default); sim.Step(Dt, default);
            Assert.AreEqual(2f, sim.loaders[0].hp, 1e-4f);
            Assert.AreEqual(RivetSim.LOADER_HW, sim.loaders[0].Hw);
        }

        // The whole fight, by a bot: stay low while it spins, otherwise walk up to it, jump and Slam beside or on it. Six Slams.
        [Test]
        public void ABot_CanBeatIt_WithJumpAndSlam()
        {
            var times = new List<float>();
            foreach (int start in new[] { 1900, 1100, 2300 })
            {
                var sim = Arena(); var l = sim.loaders[0]; Place(sim, start);
                int slamsHit = 0; float lastHp = l.hp; bool jumped = false, slammed = false;
                float t = 0;
                for (int i = 0; i < 240 / Dt && !l.destroyed && sim.deaths == 0 && !sim.defeated; i++)
                {
                    sim.events.Clear();
                    var inp = default(SimInput);
                    float side = sim.x >= l.x ? 1 : -1;
                    if (l.state is RivetSim.LoaderState.SpinWind or RivetSim.LoaderState.SpinRush) { jumped = false; slammed = false; }   // low and still: under the blades
                    else
                    {
                        float gap = Mathf.Abs(sim.x - l.x) - l.Hw;
                        if (sim.grounded) { jumped = false; slammed = false; }
                        if (sim.grounded && gap > 70) inp.move = (int)-side;
                        else if (sim.grounded && !jumped) { sim.PressJump(); jumped = true; inp.jumpHeld = true; }
                        else if (!sim.grounded && jumped && !slammed && sim.vy > -60 && gap < 110) { sim.PressSlam(); slammed = true; }
                    }
                    sim.Step(Dt, inp); t += Dt;
                    if (l.hp < lastHp) { slamsHit++; lastHp = l.hp; }
                }
                Assert.IsTrue(l.destroyed, $"start {start}: beaten (hp {l.hp}, t={t:0}s, health {sim.health}, deaths {sim.deaths}, state {l.state})");
                Assert.AreEqual(6, slamsHit, "six half-hexagon Slams");
                Assert.AreEqual(0, sim.deaths);
                times.Add(t);
            }
            Debug.Log($"MEGA LOADER bot clear times: {string.Join(", ", times.ConvertAll(x => x.ToString("0.0") + "s"))}, average {Mathf.Round(times.ConvertAll(x => x).Count > 0 ? 10 * System.Linq.Enumerable.Average(times) : 0) / 10f}s");
        }

        [Test]
        public void LevelDoc_RoundTripsTheMegaFlag()
        {
            var back = LevelDoc.FromJson(LevelDoc.FromLevel(Arena().level).ToJson()).ToLevel();
            Assert.IsTrue(back.loaders[0].mega);
        }
    }
}
