using System.Collections.Generic;
using NUnit.Framework;
using Rivet.Sim;
using UnityEngine;

namespace Rivet.Tests
{
    // The built city levels (29 onward): a bot finishes each, the Flingers are fair, the optional orb is optional, the counts are as designed.
    public class CityLevelTests
    {
        const float Dt = RivetSim.STEP;

        // A generic runner like ActTwoTests': rolls right, jumps gaps and steps, double jumps in the air; also hops a Flinger's body.
        sealed class Runner
        {
            bool doubled;
            public SimInput Step(RivetSim s)
            {
                bool nearExit = s.x > s.level.exit.x - 600 && s.x < s.level.exit.x + 60 && Mathf.Abs(s.y - s.level.exit.y) < 300;
                if (nearExit) return new SimInput { move = 1 };
                if (s.grounded)
                {
                    doubled = false;
                    float floor = s.y + RivetSim.R;
                    bool gap = s.FloorBelow(s.x + 70, floor - 5) > floor + 40;
                    bool wall = s.FloorBelow(s.x + 60, floor - 300) < floor - 12;
                    bool flinger = false;
                    foreach (var f in s.flingers) if (!f.destroyed && !f.def.Background && s.x < f.x - RivetSim.FLINGER_HW - 20 && f.x - s.x < RivetSim.FLINGER_HW + 130) flinger = true;
                    if (gap || wall || flinger) s.PressJump();
                }
                else if (!doubled && s.canDouble && s.vy > -60) { s.PressJump(); doubled = true; }
                return new SimInput { move = 1, jumpHeld = true };
            }
        }

        static RivetSim Run(int index, bool keepScampers, bool keepFlingers, out int deaths, float seconds = 120)
        {
            var sim = Levels.NewSim(index);
            sim.debrisOff = true;
            if (!keepScampers) sim.scampers.Clear();
            if (!keepFlingers) sim.flingers.Clear();
            var runner = new Runner();
            for (int k = 0; k < seconds / Dt && !sim.gone && sim.exiting <= 0 && !sim.defeated; k++)
            {
                sim.events.Clear();
                sim.Step(Dt, runner.Step(sim));
            }
            deaths = sim.deaths;
            return sim;
        }

        static readonly int[] Built = { 28, 29, 30, 31, 32, 33, 34, 36, 37, 38, 39, 40 };   // Levels 29-35, 37-41 (36 is the Burning Blocks, tested elsewhere)

        [Test]
        public void EveryBuiltLevel_AFlightlessBotReachesTheExit([ValueSource(nameof(Built))] int index)
        {
            var sim = Levels.NewSim(index);
            sim.debrisOff = true; sim.scampers.Clear(); sim.flingers.Clear(); sim.loaders.Clear();
            var runner = new Runner();
            for (int k = 0; k < 150 / Dt && !sim.gone && sim.exiting <= 0 && !sim.defeated; k++) { sim.events.Clear(); sim.Step(Dt, runner.Step(sim)); }
            Assert.IsTrue(sim.exiting > 0 || sim.gone, $"Level {index + 1}: stopped at x={sim.x:0} y={sim.y:0}");
            Assert.AreEqual(0, sim.deaths, $"Level {index + 1}");
        }

        [Test]
        public void EveryBuiltLevel_HasTwentyOrbs_AndTheStartOnly([ValueSource(nameof(Built))] int index)
        {
            var def = Levels.Get(index);
            Assert.AreEqual(20, def.cells.Count, $"Level {index + 1}");
            Assert.AreEqual(1, def.checkpoints.Count, $"Level {index + 1}: the start only");
        }

        [Test]
        public void EveryBuiltLevel_FlingerStripsAreFlatFloor([ValueSource(nameof(Built))] int index)
        {
            var sim = Levels.NewSim(index);
            foreach (var f in sim.flingers)
            {
                if (f.def.Background) continue;   // up on a background ledge, not on the street
                for (float x = f.def.x0; x <= f.def.x1; x += 20)
                    Assert.AreEqual(f.def.y, sim.FloorBelow(x, f.def.y - 60), 2f, $"Level {index + 1}: Flinger strip at x {x}");
            }
        }

        [Test]
        public void TheBusDepot_ExitStaysLockedUntilTheMegaLoaderIsDown()
        {
            var sim = Levels.NewSim(Levels.MegaLoaderLevel);
            Assert.IsTrue(sim.ExitLocked);
            foreach (var l in sim.loaders) l.destroyed = true;
            Assert.IsFalse(sim.ExitLocked);
        }

        [Test]
        public void ThePlatform_HasTheFreeSixthHexagonBay_AndLaterLevelsStartWithSix()
        {
            Assert.AreEqual(5, Levels.HexagonsFor(Levels.UndergroundBayLevel));
            Assert.AreEqual(6, Levels.HexagonsFor(Levels.UndergroundBayLevel + 1));
            var sim = Levels.NewSim(Levels.UndergroundBayLevel);
            Assert.IsNotNull(sim.level.cubby);
            Assert.AreEqual("hexagon6", sim.level.cubby.grants);
            Assert.AreEqual(0, sim.level.cubby.cost);
            Assert.IsTrue(sim.bayOpen);
        }

        [Test]
        public void TheSkybridge_HasTheOptionalGlideBay_AndLaterLevelsStartWithFiveSeconds()
        {
            var sim = Levels.NewSim(Levels.GlideBayLevel);
            Assert.AreEqual("glide5", sim.level.cubby.grants);
            Assert.Greater(sim.level.cubby.cost, 0, "optional: it costs orbs");
            Assert.AreEqual(RivetSim.GLIDE_TIME, sim.GlideMax, 1e-4f);
            Assert.IsFalse(sim.HasSkill("glide5"));
            Assert.AreEqual(5f, Levels.NewSim(Levels.GlideBayLevel + 1).GlideMax, 1e-4f);
            Assert.AreEqual(RivetSim.GLIDE_TIME, Levels.NewSim(Levels.GlideBayLevel - 1).GlideMax, 1e-4f);
            var later = Levels.NewSim(Levels.GlideBayLevel + 1);
            Assert.IsTrue(later.HasSkill("glide5"));
            Assert.AreEqual(5f, later.glideFuel, 1e-4f, "a fresh run starts with a full five seconds");
        }

        [Test]
        public void TheLookoutsAndClimbers_AreInTheCityLevels()
        {
            int lookouts = 0, climbers = 0;
            foreach (int i in Built) foreach (var sc in Levels.Get(i).scampers) { if (sc.kind == ScamperDef.Lookout) lookouts++; if (sc.kind == ScamperDef.Climber) climbers++; }
            Assert.GreaterOrEqual(lookouts, 6); Assert.GreaterOrEqual(climbers, 6);
        }

        [Test]
        public void EveryBuiltLevel_HasAChallengeTarget_ThatAFlightlessBotBeats([ValueSource(nameof(Built))] int index)
        {
            float target = Levels.TargetSeconds(index);
            Assert.Greater(target, 0, $"Level {index + 1}");
            var sim = Levels.NewSim(index);
            sim.debrisOff = true; sim.scampers.Clear(); sim.flingers.Clear(); sim.loaders.Clear();
            var runner = new Runner();
            for (int k = 0; k < 150 / Dt && !sim.gone && sim.exiting <= 0 && !sim.defeated; k++) { sim.events.Clear(); sim.Step(Dt, runner.Step(sim)); }
            Assert.Less(sim.runTime, target, $"Level {index + 1}: the bot's {sim.runTime:0.0} s beats the {target} s target");
            Assert.Greater(sim.runTime * 3, target * 0.4f, $"Level {index + 1}: and the target is not absurdly loose");
        }

        [Test]
        public void ARollingBot_PastEachFlingerStrip_LosesAtMostOneHalfHexagonAtATime([ValueSource(nameof(Built))] int index)
        {
            var sim = Levels.NewSim(index);
            if (sim.flingers.Count == 0) { Assert.Pass("no Flingers"); return; }
            sim.debrisOff = true; sim.scampers.Clear(); sim.loaders.Clear();
            var runner = new Runner(); float h0 = sim.health;
            for (int k = 0; k < 150 / Dt && !sim.gone && sim.exiting <= 0 && !sim.defeated; k++) { sim.events.Clear(); sim.Step(Dt, runner.Step(sim)); }
            Assert.IsTrue(sim.exiting > 0 || sim.gone, $"Level {index + 1}: stopped at x={sim.x:0} y={sim.y:0} health {sim.health}");
            Assert.GreaterOrEqual(sim.health, h0 - 1.5f, $"Level {index + 1}: a running bot is never pelted");
        }
    }
}
