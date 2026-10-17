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
            Run(sim, 4, s => new SimInput { move = 1, shieldHeld = true }, s => s.x > 15000 || s.hurts > 0, "shielded");
            Assert.AreEqual(0, sim.hurts);

            var bare = At(14700, 460);
            Run(bare, 4, s => new SimInput { move = 1 }, s => s.x > 15000 || s.hurts > 0, "unshielded");
            Assert.AreEqual(1, bare.hurts, "The always-on zapper zaps Rivet without the shield");
            Assert.AreEqual(bare.HexMax - RivetSim.TRAP_DAMAGE, bare.health, 1e-4f, "a zap costs one hexagon");
            Assert.AreEqual(0, bare.deaths, "and knocks him back rather than respawning him");
        }

        [Test]
        public void Shield_BlocksTurretBolts()
        {
            var sim = At(15250, 460);
            for (int i = 0; i < 1.9f / Dt; i++) sim.Step(Dt, new SimInput { shieldHeld = true });
            Assert.AreEqual(0, sim.hurts, "Bolts fired at a shielded Rivet are absorbed");
            var bare = At(15250, 460);
            for (int i = 0; i < 4f / Dt && bare.hurts == 0; i++) bare.Step(Dt, new SimInput());
            Assert.AreEqual(1, bare.hurts, "A bolt zaps an unshielded Rivet for a hexagon");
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
            Run(sim, 10, _ => new SimInput { move = 1 }, s => s.hurts > 0 || s.x > 16500, "rolling into the crawler");
            Assert.AreEqual(1, sim.hurts);
        }

        // ---- 9 Corrupted Robots: the Heavy Loaders (section x 18450-22000; loaders[1] starts at x 19000; loaders[0] is the quick-test one by the start) ----

        [Test]
        public void Loader_SensesRivet_ConvergesAndTheSmashKills()
        {
            var sim = At(18720, 460);
            var l = sim.loaders[1];
            bool sensed = false; var lastState = l.state; float lastT = 0;
            Run(sim, 12, s =>
            {
                if (l.state == RivetSim.LoaderState.Sense) sensed = true;
                lastState = l.state; lastT = l.t;   // (respawning resets the robots, so remember the step before)
                return new SimInput();
            }, s => s.hurts > 0, "waiting for the smash");
            Assert.IsTrue(sensed, "It senses Rivet as an energy source first");
            Assert.AreEqual(RivetSim.LoaderState.Attack, lastState);
            Assert.GreaterOrEqual(lastT + Dt, RivetSim.LOADER_IMPACT_T - 1e-4f, "Rivet is hit on the impact frame, not at the start of the wind-up");
            Assert.AreEqual(sim.HexMax - RivetSim.LOADER_DAMAGE, sim.health, 1e-4f, "a Heavy Loader's smash takes one whole hexagon");
        }

        [Test]
        public void Loader_WindUpGivesRivetTimeToEscape()
        {
            var sim = At(18720, 460);
            var l = sim.loaders[1];
            bool fled = false; float rolled = 0;
            Run(sim, 14, s =>
            {
                if (l.state == RivetSim.LoaderState.Attack) fled = true;   // the moment the swing starts, roll away for half a second
                if (fled) rolled += Dt;
                return new SimInput { move = fled && rolled < 0.5f ? -1 : 0 };
            }, s => s.hurts > 0 || (fled && l.state == RivetSim.LoaderState.Attack && l.t > RivetSim.LOADER_ATTACK_T - 0.05f), "escaping the swing");
            Assert.AreEqual(0, sim.hurts);
        }

        [Test]
        public void Loader_SmashesAnOrbItSenses()
        {
            var sim = At(18530, 460);          // Rivet sits at the checkpoint, out of its range
            sim.loaders[1].x = 19250;          // close enough to sense the orb at x 19500
            int orb = sim.orbs.FindIndex(o => Mathf.Approximately(o.pos.x, 19500));
            Run(sim, 20, _ => new SimInput(), s => s.orbs[orb].smashed, "smashing the orb");
            Assert.AreEqual(0, sim.deaths);
            Assert.IsFalse(sim.orbs[orb].got, "A smashed orb isn't Rivet's");
            sim.Restart();
            Assert.IsFalse(sim.orbs[orb].smashed, "Respawning puts smashed orbs back so the section can be retried");
        }

        [Test]
        public void Shield_BlocksTheSmash()
        {
            var sim = At(18720, 460);
            var l = sim.loaders[1];
            Run(sim, 14, s => new SimInput { shieldHeld = l.state == RivetSim.LoaderState.Attack && l.t > 0.6f },
                s => s.deaths > 0 || l.struck, "shielding the smash");
            Assert.AreEqual(0, sim.deaths);
        }

        [Test]
        public void StaticBurst_DisablesALoaderInReach()
        {
            var sim = At(18900, 460);
            sim.PressBurst(); sim.Step(Dt, new SimInput());
            Assert.IsTrue(sim.loaders[1].Down);
            Assert.IsFalse(sim.loaders[1].Alert);
        }

        // Matt (2026-10-16): the burst looked like it struck enemies without harming them. It stays live as long as its
        // arcs show, so anything that comes into reach during it is hit, and a disabled enemy it strikes is disabled afresh.
        [Test]
        public void StaticBurst_HitsAnEnemyThatComesIntoReachWhileItShows()
        {
            var sim = At(15900, 460);
            var bot = sim.bots[0];   // the lone crawler; it patrols, so Rivet is placed against where it is
            float reach = RivetSim.BURST_REACH + RivetSim.R + RivetSim.BOT_R;
            sim.Step(Dt, new SimInput());
            sim.x = bot.pos.x - reach - 20;
            sim.PressBurst(); sim.Step(Dt, new SimInput());
            Assert.IsFalse(bot.Down, "Out of reach at the press");
            sim.x = bot.pos.x - reach + 20;   // a moment later they're in reach
            sim.Step(Dt, new SimInput());
            Assert.IsTrue(bot.Down, "Hit while the burst still shows");
            Assert.AreEqual(1, bot.hits);
            for (int i = 0; i < 0.4f / Dt; i++) sim.Step(Dt, new SimInput());
            Assert.AreEqual(1, bot.hits, "One burst hits it once");
        }

        [Test]
        public void StaticBurst_AfterItFadesDoesNothing()
        {
            var sim = At(15900, 460);
            var bot = sim.bots[0];
            float reach = RivetSim.BURST_REACH + RivetSim.R + RivetSim.BOT_R;
            sim.Step(Dt, new SimInput());
            sim.x = bot.pos.x - reach - 40;
            sim.PressBurst();
            for (int i = 0; i < (RivetSim.BURST_TIME + 0.05f) / Dt; i++) { sim.x = bot.pos.x - reach - 40; sim.Step(Dt, new SimInput()); }
            Assert.IsFalse(bot.Down);
            sim.x = bot.pos.x - 60;
            sim.Step(Dt, new SimInput());
            Assert.IsFalse(bot.Down, "Once the arcs are gone, so is the burst");
        }

        [Test]
        public void StaticBurst_StrikingADisabledLoader_DisablesItAfresh()
        {
            var sim = At(18900, 460);
            var l = sim.loaders[1];
            sim.PressBurst(); sim.Step(Dt, new SimInput());
            for (int i = 0; i < 2f / Dt; i++) sim.Step(Dt, new SimInput());
            Assert.Less(l.downT, RivetSim.BOT_DOWN_TIME - 1.5f);
            sim.x = l.x - 100; sim.PressBurst(); sim.Step(Dt, new SimInput());
            Assert.AreEqual(2, l.hits);
            Assert.Greater(l.downT, RivetSim.BOT_DOWN_TIME - 0.1f, "The second strike restarts its 5 s");
        }

        // Matt: the Loader is the big one, so it takes a double jump to get over (the smaller robots will take one).
        [TestCase(false, TestName = "Loader: a single jump can't clear it")]
        [TestCase(true, TestName = "Loader: a double jump clears it")]
        public void Loader_NeedsADoubleJumpToGetOver(bool dbl)
        {
            var sim = At(18600, 460);
            var l = sim.loaders[1]; l.downT = 100;   // parked (disabled), so it just stands there as an obstacle
            bool jumped = false, doubled = false;
            for (int i = 0; i < 4 / Dt; i++)
            {
                if (!jumped && sim.grounded && sim.x > l.x - 120) { sim.PressJump(); jumped = true; }
                else if (dbl && jumped && !doubled && !sim.grounded && sim.vy > -150) { sim.PressJump(); doubled = true; }
                sim.Step(Dt, new SimInput { move = 1, jumpHeld = true });
            }
            Assert.AreEqual(0, sim.deaths);
            if (dbl) Assert.Greater(sim.x, l.x + RivetSim.LOADER_HW, "over it");
            else Assert.Less(sim.x, l.x, "shoved back");
        }

        [Test]
        public void Loader_HeightIsAboveASingleJump()
        {
            // apex rise of a full single jump: v^2 / 2g on Rivet's centre
            float rise = RivetSim.JUMP * RivetSim.JUMP / (2 * RivetSim.G);
            Assert.Greater(RivetSim.LOADER_H, rise, "a single jump lifts Rivet's underside less than the Loader's height");
        }

        [Test]
        public void QuickTestLoader_StandsOnTheFlatNearTheStart()
        {
            var sim = At(60, 460);
            var l = sim.loaders[0];
            Assert.Less(l.x, 2500, "near the start of the level");
            Assert.AreEqual(460, l.def.y);
        }

        // The editor can open the Sandbox: its document must carry the test powers and every threat through a save.
        [Test]
        public void SandboxSurvivesTheEditorRoundTrip()
        {
            var orig = Sandbox.Level();
            var back = LevelDoc.FromJson(LevelDoc.FromLevel(orig).ToJson()).ToLevel();
            Assert.AreEqual(orig.loaders.Count, back.loaders.Count);
            Assert.AreEqual(orig.bots.Count, back.bots.Count);
            Assert.AreEqual(orig.turrets.Count, back.turrets.Count);
            Assert.AreEqual(orig.zappers.Count, back.zappers.Count);
            Assert.AreEqual(orig.roof, back.roof);
            Assert.AreEqual(orig.id, back.id);
            Assert.IsTrue(back.fixedPowers && back.powerWallJump && back.powerGlide && back.powerShield && back.powerBurst);
            Assert.AreEqual(orig.loaders[1].x1, back.loaders[1].x1);
            Assert.AreEqual(orig.zappers[1].phase, back.zappers[1].phase, 1e-4f);
        }
    }
}
