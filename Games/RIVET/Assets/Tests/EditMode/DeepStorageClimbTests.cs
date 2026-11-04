using System.Collections.Generic;
using NUnit.Framework;
using Rivet.Sim;
using UnityEngine;

namespace Rivet.Tests
{
    // Deep Storage's climb (Matt, 2026-11-04): the ten levels added between the five originals to make a fifteen-level
    // act. Each is finished by the playtest bot (DeepStorageTests.Bot) with the powers it starts with, and its layout
    // keeps the rules the act is designed to: fields outside Roller patrols, every level watched by a monitor,
    // checkpoints spread along it, and each new power needed where it is introduced.
    public class DeepStorageClimbTests
    {
        const float Dt = RivetSim.STEP;

        static readonly int[] Horizontal = { 1, 3, 4, 5, 7, 8, 10, 12, 13 };
        static readonly int[] Added = { 1, 3, 4, 5, 7, 8, 10, 11, 12, 13 };

        static string Where(RivetSim s) => $"x={s.x:0} y={s.y:0} t={s.runTime:0.0} deaths={s.deaths} hurts={s.hurts} health={s.health}";

        static bool Run(RivetSim s, DeepStorageTests.Bot bot, float seconds)
        {
            for (int k = 0; k < seconds / Dt; k++)
            {
                s.Step(Dt, bot.Next());
                if (s.defeated) return false;
                if (s.exiting > 0) return true;
            }
            return false;
        }

        static void Place(RivetSim sim, float x, float surfaceY)
        {
            sim.x = x; sim.y = surfaceY - RivetSim.R - 1; sim.vx = sim.vy = 0; sim.prevY = sim.y;
        }

        [Test]
        public void TheBot_FinishesEveryAddedHorizontalLevel([ValueSource(nameof(Horizontal))] int i)
        {
            var sim = Levels.NewSim(i);
            var bot = new DeepStorageTests.Bot(sim) { slamHatches = true };
            Assert.IsTrue(Run(sim, bot, 240), $"{Levels.Get(i).name}: {Where(sim)}");
            Assert.AreEqual(0, sim.deaths, $"{Levels.Get(i).name}: {Where(sim)}");
        }

        [Test]
        public void AddedLevels_KeepTheActsRules([ValueSource(nameof(Added))] int i)
        {
            var def = Levels.Get(i);
            Assert.AreEqual("vault", def.backdrop);
            if (i == Levels.HexBayLevel) Assert.AreEqual("hexagon", def.cubby.grants);
            else Assert.IsNull(def.cubby, "the power bays stay in Levels 1, 7 and 10");
            Assert.IsNull(def.requires);
            Assert.IsNull(def.watcher);
            Assert.That(def.cells.Count, Is.InRange(14, 20), "orbs: enough to pay for the bays, at most 20");
            Assert.AreEqual(1, def.checkpoints.Count, "the start only: no checkpoints in Deep Storage (Matt, v0.10.3)");
            Assert.GreaterOrEqual(def.monitors.Count, 2, "the Watcher's eye watches every level");
            foreach (var r in def.rollers)
                foreach (var z in def.zappers)
                {
                    bool sameFloor = Mathf.Abs(z.yBottom - r.y) < 5;
                    bool inPatrol = z.x > r.x0 - RivetSim.ROLLER_HW && z.x < r.x1 + RivetSim.ROLLER_HW;
                    Assert.IsFalse(sameFloor && inPatrol, $"the field at {z.x} sits in the patrol of the Roller at {r.x}");
                }
        }

        [Test]
        public void DeepStorage_HasNoCheckpoints_AndAPitSendsHimBackToTheStart()
        {
            for (int i = 0; i < Levels.WarehouseStart; i++) Assert.AreEqual(1, Levels.Get(i).checkpoints.Count, $"Level {i + 1}");
            var sim = Levels.NewSim(1);   // the Cable Trenches: jump into the first pit
            Place(sim, 860, 460);
            for (int k = 0; k < 4 / Dt && sim.deaths == 0; k++) sim.Step(Dt, new SimInput { move = 1 });
            Assert.AreEqual(1, sim.deaths);
            Assert.Less(sim.x, 200f, "back at the level's start");
            Assert.AreEqual(2f, sim.health, 1e-4f, "a pit still costs a hexagon");
        }

        [Test]
        public void Level1_TheDanglingCable_IsLive_ButRollingUnderItIsSafe()
        {
            var sim = Levels.NewSim(0);
            Place(sim, 250, 460);
            for (int k = 0; k < 1.5f / Dt; k++) sim.Step(Dt, new SimInput { move = 1 });
            Assert.AreEqual(0, sim.hurts, "rolling under it");
            sim = Levels.NewSim(0); sim.canJump = true;
            Place(sim, 370, 460);
            sim.PressJump();
            for (int k = 0; k < 1 / Dt; k++) sim.Step(Dt, new SimInput { jumpHeld = true });
            Assert.AreEqual(1, sim.hurts, "jumping into it (Matt: a reminder the levels are dangerous)");
            Assert.AreEqual(2f, sim.health, 1e-4f);
        }

        [Test]
        public void TheAct_GetsHarder_AsRivetClimbs()
        {
            // threats per stratum: the Cradle Deck, the Sentry Galleries, the Drone Works and the Threshold
            int[][] strata = { new[] { 0, 1, 2 }, new[] { 3, 4, 5, 6 }, new[] { 7, 8, 9, 10 }, new[] { 11, 12, 13 } };
            float last = -1;
            foreach (var st in strata)
            {
                float t = 0;
                foreach (int i in st) { var d = Levels.Get(i); t += d.zappers.Count + 2 * d.rollers.Count + 3 * d.docks.Count + 2 * d.sparkers.Count; }
                t /= st.Length;
                Assert.Greater(t, last, $"stratum starting at Level {st[0] + 1}");
                last = t;
            }
        }

        // ---------------- Level 2, the Cable Trenches: Jump only ----------------
        [Test]
        public void CableTrenches_HasNoEnemies_AndEveryGapAndStep_FitsASingleJump()
        {
            var def = Levels.Get(1);
            Assert.AreEqual(0, def.rollers.Count + def.zappers.Count + def.docks.Count + def.sparkers.Count);
            foreach (var p in def.pits) Assert.LessOrEqual(p.y - p.x, 200, $"the pit at {p.x}");
            var sim = Levels.NewSim(1);
            Assert.IsTrue(sim.canJump); Assert.IsFalse(sim.canDouble);
            foreach (var poly in def.polys)
                for (int k = 1; k < poly.Length; k++)
                {
                    var a = poly[k - 1]; var b = poly[k];
                    if (a.x == b.x && a.y > b.y && a.y < 700 && b.y > 0) Assert.LessOrEqual(a.y - b.y, 100, $"the step at {a.x}");
                }
        }

        // ---------------- Level 8, the Cargo Stacks: Double Jump ----------------
        [Test]
        public void CargoStacks_TheFirstRack_NeedsTheDoubleJump()
        {
            var sim = Levels.NewSim(7);
            Assert.IsTrue(sim.canDouble);
            sim.canDouble = false;
            var bot = new DeepStorageTests.Bot(sim);
            for (int k = 0; k < 12 / Dt && sim.x < 1400; k++) sim.Step(Dt, bot.Next());
            Assert.Less(sim.x, 920f, "a single jump can't get onto the 170 px rack");
        }

        // ---------------- Level 9, the Sparker Nest: a safe first Sparker ----------------
        [Test]
        public void SparkerNest_TheFirstSparker_IsAlone()
        {
            var def = Levels.Get(8);
            Assert.AreEqual(1, def.sparkers.Count);
            float first = def.sparkers[0].x;
            foreach (var z in def.zappers) Assert.IsFalse(Mathf.Abs(z.x - first) < 400, "no field under it");
            foreach (var d in def.docks) Assert.Greater(RivetSim.DockDoor(d).x - d.reach, first, "no dock reaches it");
            foreach (var r in def.rollers) Assert.Greater(r.x0, first + 1000);
        }

        // ---------------- Level 11, the Hatch Floors: Slam ----------------
        [Test]
        public void HatchFloors_WithoutTheSlam_RivetIsStuckOnTheFirstDeck()
        {
            var sim = Levels.NewSim(10);
            Assert.IsTrue(sim.SlamAvailable);
            sim.canSlam = false;
            var bot = new DeepStorageTests.Bot(sim) { slamHatches = true };
            for (int k = 0; k < 40 / Dt; k++) sim.Step(Dt, bot.Next());
            Assert.Less(sim.x, 2460f, "the deck ends in a wall and its room is closed below");
            Assert.IsFalse(sim.hatches[0].broken);
        }

        [Test]
        public void HatchFloors_SlammingThroughTheSecondHatch_WrecksTheRollerUnderIt()
        {
            var sim = Levels.NewSim(10); sim.hurtT = 999;
            var h = sim.hatches[1];
            var r = sim.rollers[2];
            r.x = h.r.center.x + 60;
            Place(sim, h.r.center.x, h.r.y);
            for (int k = 0; k < 0.3f / Dt; k++) sim.Step(Dt, new SimInput());
            sim.PressJump();
            bool slammed = false;
            for (int k = 0; k < 2 / Dt; k++)
            {
                if (!slammed && sim.vy > 0 && !sim.grounded) { sim.PressAction(); slammed = true; }
                sim.Step(Dt, new SimInput { jumpHeld = true });
            }
            Assert.IsTrue(h.broken);
            Assert.AreEqual(RivetSim.RollerState.Destroyed, r.state);
        }

        // ---------------- Level 12, the Ventilation Spine ----------------
        [Test]
        public void VentilationSpine_TheFreeBay_GivesAFourthHexagon_AndHeals()
        {
            var sim = Levels.NewSim(Levels.HexBayLevel); sim.hurtT = 999;
            Assert.AreEqual(3, sim.HexMax);
            Assert.IsFalse(sim.ExitLocked, "taking it is optional");
            sim.health = 1;
            var c = sim.level.cubby;
            Place(sim, c.x0 - 80, c.floor);
            bool got = false;
            for (int k = 0; k < 8 / Dt && !got; k++) { sim.Step(Dt, new SimInput { move = 1 }); got = sim.HexMax >= 4; }
            Assert.IsTrue(got, "rolling in fills it: no orbs needed");
            Assert.AreEqual(4f, sim.health, "and he's healed to four");
            Assert.AreEqual(4, Levels.NewSim(Levels.HexBayLevel + 1).HexMax);
        }

        [Test]
        public void VentilationSpine_IsTallerThanTheDroneShaft_AndEveryStepNeedsTheDoubleJump()
        {
            var def = Levels.Get(11);
            Assert.IsTrue(def.vertical);
            Assert.Less(def.exit.y, Levels.Get(Levels.ShaftLevel).exit.y - 600);
            var ys = new List<float> { 460, -560, -1240, -2260 };   // the floor, the two landings and the top floor
            foreach (var c in def.catwalks) ys.Add(c.y);
            ys.Sort((a, b) => b.CompareTo(a));
            for (int i = 1; i < ys.Count; i++)
            {
                float rise = ys[i - 1] - ys[i];
                Assert.Greater(rise, 140f, $"step {i} to {ys[i]}: out of single-jump reach");
                Assert.Less(rise, 205f, $"step {i} to {ys[i]}: within double-jump reach");
            }
        }

        [Test]
        public void VentilationSpine_TheTopHatch_DropsRivetIntoTheExitRoom()
        {
            var sim = Levels.NewSim(11); sim.hurtT = 999;
            var h = sim.hatches[0];
            Place(sim, h.r.center.x, h.r.y);
            for (int k = 0; k < 0.3f / Dt; k++) sim.Step(Dt, new SimInput());
            sim.PressJump();
            bool slammed = false;
            for (int k = 0; k < 4 / Dt && sim.exiting <= 0; k++)
            {
                if (!slammed && sim.vy > 0 && !sim.grounded) { sim.PressAction(); slammed = true; }
                sim.Step(Dt, new SimInput { move = sim.x < sim.level.exit.x + 30 ? 1 : 0 });
            }
            Assert.IsTrue(h.broken);
            Assert.Greater(sim.exiting, 0f, Where(sim));
        }
    }
}
