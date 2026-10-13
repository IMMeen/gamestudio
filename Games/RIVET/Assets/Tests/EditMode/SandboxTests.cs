using NUnit.Framework;
using Rivet.Sim;
using UnityEngine;

namespace Rivet.Tests
{
    // The sandbox level and its test powers: Wall Jump, Glide, Shield and Static Burst (spec "Sandbox and test powers").
    public class SandboxTests
    {
        const float Dt = RivetSim.STEP;

        static RivetSim At(float x, float y)
        {
            var def = Sandbox.Level();
            var sim = new RivetSim(def, 0, def.powerMagnet, def.powerDouble) { canJump = def.powerJump };
            sim.x = x; sim.y = y - RivetSim.R - 1; sim.vx = sim.vy = 0; sim.prevY = sim.y;
            return sim;
        }

        static void Run(RivetSim sim, float seconds, System.Func<RivetSim, SimInput> policy, System.Func<RivetSim, bool> until, string what)
        {
            for (int i = 0; i < seconds / Dt; i++)
            {
                sim.events.Clear();
                sim.Step(Dt, policy(sim));
                if (until(sim)) return;
            }
            Assert.Fail($"{what}: timed out at x={sim.x:0} y={sim.y:0} deaths={sim.deaths}");
        }

        // Run right from (x, y), jump at the edge, double jump at the top of the arc (and glide if asked); the jump
        // counts if Rivet lands beyond `landX` alive.
        [TestCase(3320, 350, 3490, 3740, false, false, TestName = "Jump: the long gap off the raised block")]
        [TestCase(6700, 460, 6870, 7100, true, false, TestName = "Double Jump: the 200 px step")]
        [TestCase(7110, 260, 7290, 7700, true, false, TestName = "Double Jump: the 400 px gap")]
        [TestCase(7710, 300, 7890, 8150, true, false, TestName = "Double Jump: the high ledge")]
        [TestCase(11260, 260, 11440, 11900, true, true, TestName = "Glide: the short gap")]
        public void SectionJumpsAreMakeable(float x, float y, float edge, float landX, bool dbl, bool glide)
        {
            var sim = At(x, y);
            bool jumped = false, doubled = false;
            Run(sim, 8, s =>
            {
                if (!jumped && s.grounded && s.x > edge) { s.PressJump(); jumped = true; }
                else if (dbl && jumped && !doubled && !s.grounded && s.vy > 0) { s.PressJump(); doubled = true; }
                return new SimInput { move = 1, jumpHeld = true, glideHeld = glide && doubled };
            }, s => s.deaths > 0 || (jumped && s.grounded && s.x > landX), "jumping");
            Assert.AreEqual(0, sim.deaths);
        }

        [Test]
        public void SandboxStartsWithEveryPower()
        {
            var sim = At(60, 460);
            Assert.IsTrue(sim.canJump && sim.canMagnet && sim.canDouble && sim.canWallJump && sim.canGlide && sim.canShield && sim.canBurst);
            Assert.IsFalse(sim.ExitLocked);
        }

        [Test]
        public void StoryLevelsDontGrantTheTestPowers()
        {
            for (int i = 0; i < Levels.Count; i++)
            {
                var sim = new RivetSim(Levels.Get(i), 0, true, true);
                Assert.IsFalse(sim.canWallJump || sim.canGlide || sim.canShield || sim.canBurst, $"Level {i + 1}");
            }
        }

        // Bounce up a shaft: roll at the right wall and jump; whenever Rivet touches a wall in the air, jump off it,
        // then steer towards the far wall (which also slides him down a wall he's pressing into).
        sealed class Climber
        {
            int dir = 1;
            public SimInput Step(RivetSim s)
            {
                if (s.grounded) { dir = 1; if (Mathf.Abs(s.vx) < 5) s.PressJump(); }
                else if (s.wallT > 0 && s.wallLock <= 0) { s.PressJump(); dir = s.wallSide; }
                return new SimInput { move = s.wallLock > 0 ? 0 : dir, jumpHeld = true };
            }
        }
        [Test]
        public void WallJump_ClimbsTheNarrowShaft()
        {
            var sim = At(10215, 460);   // shaft B: 110 px wide, its walls rise to y -240
            bool topped = false; var climber = new Climber();
            Run(sim, 12, s =>
            {
                if (s.y < -240 - RivetSim.R) topped = true;
                return topped ? new SimInput { move = 1, jumpHeld = true } : climber.Step(s);
            }, s => s.grounded && s.x > 10290 && s.y < -240, "climbing shaft B");
            Assert.AreEqual(0, sim.deaths);
        }

        [Test]
        public void WithoutWallJump_TheNarrowShaftCantBeClimbed()
        {
            var sim = At(10215, 460); sim.canWallJump = false;
            float best = sim.y; var climber = new Climber();
            for (int i = 0; i < 8 / Dt; i++) { sim.Step(Dt, climber.Step(sim)); best = Mathf.Min(best, sim.y); }
            Assert.Greater(best, -240f, "Jump and double jump alone shouldn't reach the top of shaft B");
        }

        [Test]
        public void Glide_CarriesRivetAcrossTheLongGap()
        {
            var sim = At(11920, 260);   // the first glide platform; the far one starts 900 px away at x 13000
            bool jumped = false, doubled = false;
            Run(sim, 8, s =>
            {
                if (!jumped && s.grounded && s.x > 12070) { s.PressJump(); jumped = true; }
                else if (jumped && !doubled && !s.grounded && s.vy > 0) { s.PressJump(); doubled = true; }
                return new SimInput { move = 1, jumpHeld = true, glideHeld = doubled };
            }, s => (s.grounded && s.x > 13000) || s.deaths > 0, "gliding across");
            Assert.AreEqual(0, sim.deaths, "Glide should reach the far platform");
        }

        [Test]
        public void WithoutGlide_TheLongGapIsFatal()
        {
            var sim = At(11920, 260); sim.canGlide = false;
            bool jumped = false, doubled = false;
            Run(sim, 8, s =>
            {
                if (!jumped && s.grounded && s.x > 12070) { s.PressJump(); jumped = true; }
                else if (jumped && !doubled && !s.grounded && s.vy > 0) { s.PressJump(); doubled = true; }
                return new SimInput { move = 1, jumpHeld = true };
            }, s => s.deaths > 0 || (s.grounded && s.x > 13000), "falling");
            Assert.AreEqual(1, sim.deaths);
        }

        [Test]
        public void Shield_LastsTwoSeconds_ThenCoolsDownForOne()
        {
            var sim = At(60, 460);
            sim.Step(Dt, new SimInput { shieldHeld = true });
            Assert.IsTrue(sim.ShieldOn);
            for (int i = 0; i < 2.05f / Dt; i++) sim.Step(Dt, new SimInput { shieldHeld = true });
            Assert.IsFalse(sim.ShieldOn, "Holding longer than two seconds doesn't extend it");
            sim.Step(Dt, new SimInput());
            sim.Step(Dt, new SimInput { shieldHeld = true });
            Assert.IsFalse(sim.ShieldOn, "One second cooldown");
            for (int i = 0; i < 1.0f / Dt; i++) sim.Step(Dt, new SimInput());
            sim.Step(Dt, new SimInput { shieldHeld = true });
            Assert.IsTrue(sim.ShieldOn, "Back after the cooldown");
        }

        [Test]
        public void Shield_CarriesRivetThroughTheAlwaysOnZappers()
        {
            var sim = At(14700, 460);
            Run(sim, 4, s => new SimInput { move = 1, shieldHeld = true }, s => s.x > 15000 || s.deaths > 0, "shielded");
            Assert.AreEqual(0, sim.deaths);

            var bare = At(14700, 460);
            Run(bare, 4, s => new SimInput { move = 1 }, s => s.x > 15000 || s.deaths > 0, "unshielded");
            Assert.AreEqual(1, bare.deaths, "The always-on zapper kills without the shield");
        }

        [Test]
        public void Shield_BlocksTurretBolts()
        {
            var sim = At(15250, 460);
            for (int i = 0; i < 1.9f / Dt; i++) sim.Step(Dt, new SimInput { shieldHeld = true });
            Assert.AreEqual(0, sim.deaths, "Bolts fired at a shielded Rivet are absorbed");
            var bare = At(15250, 460);
            for (int i = 0; i < 4f / Dt && bare.deaths == 0; i++) bare.Step(Dt, new SimInput());
            Assert.AreEqual(1, bare.deaths, "A bolt kills an unshielded Rivet");
        }

        [Test]
        public void StaticBurst_DisablesABotInReach_AndRivetRollsPast()
        {
            var sim = At(15950, 460);
            var bot = sim.bots[0];   // the lone crawler, 16100-16400
            bool burst = false;
            Run(sim, 10, s =>
            {
                if (!burst && Vector2.Distance(bot.pos, new Vector2(s.x, s.y)) < RivetSim.BURST_REACH + RivetSim.R) { s.PressBurst(); burst = true; }
                return new SimInput { move = 1 };
            }, s => s.x > 16500 || s.deaths > 0, "bursting past the crawler");
            Assert.IsTrue(burst);
            Assert.AreEqual(0, sim.deaths);
            Assert.IsTrue(bot.Down || bot.downT == 0);
        }

        [Test]
        public void StaticBurst_OutOfReachDoesNothing()
        {
            var sim = At(15900, 460);
            sim.bots[0].pos = new Vector2(16300, 446);
            sim.PressBurst(); sim.Step(Dt, new SimInput());
            Assert.IsFalse(sim.bots[0].Down, "Beyond 3 ft the burst doesn't reach");
        }

        [Test]
        public void TouchingAnActiveBot_IsFatal()
        {
            var sim = At(15950, 460);
            Run(sim, 10, _ => new SimInput { move = 1 }, s => s.deaths > 0 || s.x > 16500, "rolling into the crawler");
            Assert.AreEqual(1, sim.deaths);
        }
    }
}
