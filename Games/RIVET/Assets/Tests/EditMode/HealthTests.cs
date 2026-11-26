using System.Collections.Generic;
using NUnit.Framework;
using Rivet.Sim;
using UnityEngine;

namespace Rivet.Tests
{
    // Rivet's health hexagons, bosses' red hexagons, the game-over checkpoint resume and the Ground Slam (2026-10-17).
    public class HealthTests
    {
        const float Dt = RivetSim.STEP;

        static void Place(RivetSim sim, float x, float floorY)
        {
            sim.x = x; sim.y = floorY - RivetSim.R - 1; sim.vx = sim.vy = 0; sim.prevY = sim.y;
        }

        // flat street with a bottomless pit at x 1000-1200, a second checkpoint at 1500 and an optional Scamper pack
        static RivetSim Yard(int scampers = 0, bool loader = false)
        {
            var def = new LevelDef
            {
                name = "Yard", xMax = 3000,
                polys = new List<Vector2[]>
                {
                    new[] { new Vector2(-300, 1100), new Vector2(-300, -300), new Vector2(-60, -300), new Vector2(-60, 460), new Vector2(1000, 460), new Vector2(1000, 1100) },
                    new[] { new Vector2(1200, 1100), new Vector2(1200, 460), new Vector2(2900, 460), new Vector2(2900, 1100) },
                },
                checkpoints = new List<Vector2> { new(60, 460), new(1500, 460) }, exit = new Vector2(2700, 460),
            };
            for (int k = 0; k < scampers; k++) def.scampers.Add(new ScamperDef(400 + k * 60, 460, 100, 900));
            if (loader) def.loaders.Add(new LoaderDef(2000, 460, 1800, 2400, -1));
            return new RivetSim(def, 0, true, true);
        }

        static void RollIntoThePit(RivetSim sim)
        {
            Place(sim, 900, 460);
            int before = sim.deaths;
            for (int k = 0; k < 6 / Dt && sim.deaths == before && !sim.defeated; k++) sim.Step(Dt, new SimInput { move = 1 });
        }

        [Test]
        public void Rivet_StartsWithThreeHexagons_OneMorePerAct()
        {
            Assert.AreEqual(3, Yard().health);
            Assert.AreEqual(3, Levels.HexagonsFor(0));
            Assert.AreEqual(3, Levels.HexagonsFor(Levels.HexBayLevel));
            Assert.AreEqual(4, Levels.HexagonsFor(Levels.HexBayLevel + 1), "the Threshold's free bay");
            Assert.AreEqual(4, Levels.HexagonsFor(Levels.WarehouseStart - 1));
            Assert.AreEqual(4, Levels.HexagonsFor(Levels.WarehouseStart));
            Assert.AreEqual(5, Levels.HexagonsFor(Levels.CityStart));
            Assert.AreEqual(5, Levels.NewSim(Levels.CityStart).health);
        }

        [Test]
        public void Pit_CostsOneHexagon_AndRespawnsAtTheCheckpoint()
        {
            var sim = Yard();
            RollIntoThePit(sim);
            Assert.AreEqual(1, sim.deaths);
            Assert.AreEqual(2, sim.health, 1e-4f);
            Assert.AreEqual(60, sim.x, 1);
            Assert.IsFalse(sim.defeated);
        }

        [Test]
        public void LastHexagon_EndsTheRun_AndResumeRestoresCheckpointHealth()
        {
            var sim = Yard();
            Place(sim, 1500, 460); sim.Step(Dt, new SimInput());   // reach the second checkpoint at full health
            Assert.AreSame(sim.checkpoints[1], sim.cp);
            Assert.AreEqual(3, sim.cpHealth);
            sim.health = 1;
            sim.events.Clear();
            Place(sim, 1150, 300);   // over the pit
            for (int k = 0; k < 3 / Dt && !sim.defeated; k++) sim.Step(Dt, new SimInput());
            Assert.IsTrue(sim.defeated, "out of hexagons");
            Assert.Contains(SimEvent.GameOver, sim.events);
            float x = sim.x;
            sim.Step(Dt, new SimInput { move = 1 });
            Assert.AreEqual(x, sim.x, "the run stops");

            sim.ResumeFromCheckpoint();
            Assert.IsFalse(sim.defeated);
            Assert.AreEqual(3, sim.health, 1e-4f, "back with the hexagons he had at the checkpoint");
            Assert.AreEqual(1500, sim.x, 1);
        }

        [Test]
        public void Scampers_DrainFivePercentASecondEach()
        {
            var sim = Yard(2); sim.spawnGrace = 0;
            Place(sim, 250, 460);
            for (int k = 0; k < 10 / Dt && sim.Clinging < 2; k++) sim.Step(Dt, new SimInput());
            Assert.AreEqual(2, sim.Clinging);
            float h0 = sim.health;
            for (int k = 0; k < 1 / Dt; k++) sim.Step(Dt, new SimInput());
            Assert.AreEqual(2 * RivetSim.SCAMPER_DRAIN, h0 - sim.health, 0.005f, "two on him: 10% of a hexagon a second");
            Assert.AreEqual(0, sim.hurts, "a drain, not hits");
        }

        [Test]
        public void HeavyLoader_HasThreeRedHexagons_EachBurstTakesOne()
        {
            var sim = Yard(loader: true); sim.canBurst = true;
            var l = sim.loaders[0];
            Assert.AreEqual(RivetSim.BOSS_HEX, l.hp);
            for (int hit = 1; hit <= 3; hit++)
            {
                Place(sim, l.x - 100, 460);
                sim.burstCool = 0; sim.PressBurst(); sim.Step(Dt, new SimInput());
                Assert.AreEqual(3 - hit, l.hp, $"burst {hit}");
                for (int k = 0; k < RivetSim.BURST_TIME / Dt + 2; k++) sim.Step(Dt, new SimInput());
            }
            Assert.IsTrue(l.destroyed, "out of red hexagons");
            float x = l.x;
            for (int k = 0; k < 8 / Dt; k++) sim.Step(Dt, new SimInput());
            Assert.AreEqual(x, l.x, "a wreck doesn't move");
            Assert.IsFalse(l.Alert);
        }

        [Test]
        public void DestroyedRobots_StayDestroyedThroughAFall_ButComeBackOnResume()
        {
            var sim = Yard(1, loader: true); sim.canBurst = true;
            var s = sim.scampers[0]; var l = sim.loaders[0];
            Place(sim, s.x - 40, 460); sim.PressBurst(); sim.Step(Dt, new SimInput());
            Assert.AreEqual(RivetSim.ScamperState.Destroyed, s.state, "one hit destroys a minor enemy");
            l.hp = 1; l.destroyed = false;
            Place(sim, l.x - 100, 460); sim.burstCool = 0; sim.PressBurst(); sim.Step(Dt, new SimInput());
            Assert.IsTrue(l.destroyed);
            RollIntoThePit(sim);
            Assert.AreEqual(RivetSim.ScamperState.Destroyed, s.state);
            Assert.IsTrue(l.destroyed);
            sim.health = 0.01f; sim.Hurt(1, sim.x + 10);
            Assert.IsTrue(sim.defeated);
            sim.ResumeFromCheckpoint();
            Assert.AreEqual(RivetSim.ScamperState.Wander, s.state);
            Assert.IsFalse(l.destroyed);
            Assert.AreEqual(RivetSim.BOSS_HEX, l.hp);
        }

        [Test]
        public void Hurt_GivesAMomentOfGrace()
        {
            var sim = Yard();
            Place(sim, 300, 460);
            sim.Hurt(RivetSim.FLINGER_DAMAGE, 330);
            Assert.AreEqual(2.5f, sim.health, 1e-4f, "a Flinger's rubble takes half a hexagon");
            Assert.Less(sim.vx, 0, "knocked away from the hit");
            sim.Hurt(1, 330);
            Assert.AreEqual(2.5f, sim.health, 1e-4f, "no second hit during the grace");
            for (int k = 0; k < RivetSim.HURT_GRACE / Dt + 2; k++) sim.Step(Dt, new SimInput());
            sim.Hurt(1, 330);
            Assert.AreEqual(1.5f, sim.health, 1e-4f);
        }

        [Test]
        public void ChallengeMode_IsNotMortal()
        {
            var sim = Challenges.NewSim(Challenges.Get(0));
            Assert.IsFalse(sim.mortal);
            for (int k = 0; k < 5; k++) sim.Hurt(1, sim.x + 10);
            Assert.IsFalse(sim.defeated);
        }

        [Test]
        public void GroundSlam_DestroysScampers_AndKnocksAHexagonOffALoader()
        {
            var sim = Yard(1, loader: true); sim.canBurst = true; sim.spawnGrace = 99;   // unnoticed, so it stays put
            var s = sim.scampers[0]; var l = sim.loaders[0];
            Assert.IsTrue(sim.SlamAvailable, "wherever he has his Static Burst");
            Place(sim, s.x + 80, 300); sim.Step(Dt, new SimInput());
            sim.PressSlam();
            for (int k = 0; k < 2 / Dt && !sim.grounded; k++) sim.Step(Dt, new SimInput());
            Assert.AreEqual(RivetSim.ScamperState.Destroyed, s.state, "the shockwave reaches it");

            Place(sim, l.x - RivetSim.LOADER_HW - 90, 200);
            for (int k = 0; k < 15; k++) sim.Step(Dt, new SimInput());   // clear of the ground (coyote time) before the press
            l.downT = 0; l.state = RivetSim.LoaderState.Wander;
            sim.PressSlam();
            for (int k = 0; k < 2 / Dt && !sim.grounded; k++) sim.Step(Dt, new SimInput());
            Assert.AreEqual(RivetSim.BOSS_HEX - 1, l.hp);
        }

        [Test]
        public void YButton_SlamsInMidAir_AndBurstsOnTheGround()
        {
            // jump, then Y: a Slam; Y on the ground: a Static Burst
            var sim = Yard(); sim.canBurst = true; sim.canJump = true;
            Place(sim, 300, 460);
            for (int k = 0; k < 30 && !sim.grounded; k++) sim.Step(Dt, new SimInput());
            Assert.IsTrue(sim.grounded, "settled on the floor");
            sim.PressAction(); sim.Step(Dt, new SimInput());
            Assert.IsFalse(sim.slamming, "no Slam from the ground");
            Assert.Greater(sim.burstCool, 0, "a Static Burst instead");

            sim.burstCool = 0;
            sim.PressJump(JumpSource.Key);
            for (int k = 0; k < 15; k++) sim.Step(Dt, new SimInput { jumpHeld = true });   // well clear of the ground
            Assert.IsFalse(sim.grounded);
            sim.PressAction(); sim.Step(Dt, new SimInput());
            Assert.IsTrue(sim.slamming, "Y in mid-air slams");
            Assert.AreEqual(0, sim.burstCool, "and doesn't burst");

            // Slam owned, no Burst (Act One after the Level 4 bay): Y on the ground does nothing
            var one = Yard(); one.canSlam = true;
            Place(one, 300, 460);
            for (int k = 0; k < 30 && !one.grounded; k++) one.Step(Dt, new SimInput());
            one.PressAction(); one.Step(Dt, new SimInput());
            Assert.IsFalse(one.slamming);
            Assert.AreEqual(0, one.burstCool);
        }
    }
}
