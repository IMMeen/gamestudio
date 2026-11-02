using NUnit.Framework;
using Rivet.Game;
using Rivet.Sim;

namespace Rivet.Tests
{
    // Level 6 after the teleporter cutscene (Matt, v0.9.5; built v0.9.7): the hand-off's scripted roll, which the player can't steer
    // or jump out of, must leave Rivet resting on the Loading Floor's first floor, short of its first ramp. A 2.9 s
    // roll ran him up that ramp and into the trench behind it before control passed over.
    public class ArrivalTests
    {
        const float Dt = RivetSim.STEP;

        [Test]
        public void TeleporterHandOff_RollStopsBeforeTheFirstRamp_WithoutFalling()
        {
            var sim = Levels.NewSim(Levels.WarehouseStart);
            float firstRamp = float.MaxValue;
            foreach (var r in sim.level.ramps) firstRamp = UnityEngine.Mathf.Min(firstRamp, r.x0);
            float spawnY = sim.y;

            // as RivetGame.Update plays it: the anticipation (no input), the roll right, then the player has control
            float t = 0, rollEnd = RivetGame.RollAnticipation + RivetGame.TeleRollLength;
            for (; t < rollEnd + 3f; t += Dt)
            {
                int move = t < RivetGame.RollAnticipation ? 0 : t < rollEnd ? 1 : 0;
                sim.Step(Dt, new SimInput { move = move });
                Assert.AreEqual(0, sim.deaths, $"he fell at x {sim.x:0} (t {t:0.00} s)");
                Assert.Less(sim.x + RivetSim.R, firstRamp, $"he reached the first ramp (x {firstRamp}) at t {t:0.00} s");
            }
            Assert.IsTrue(sim.grounded, "resting on the floor");
            Assert.That(sim.y, Is.EqualTo(spawnY).Within(2f), "on the start floor, not in a trench");
            Assert.That(sim.vx, Is.EqualTo(0).Within(1f), "stopped");
            Assert.Greater(sim.x, 400f, "he still rolls off the pad toward the dock");
        }

        // Matt's saved editor edit of Level 6 (v0.9.7): the start floor dragged 11 px right and 28 px up, its checkpoint
        // left at y 460. He spawned inside the floor and dropped through it at every start and respawn.
        [Test]
        public void StartFloorRaisedAboveItsCheckpoint_HeStandsOnIt_AndDoesNotFall()
        {
            var def = Levels.Get(Levels.WarehouseStart);
            var floor = def.polys[0];
            for (int k = 0; k < floor.Length; k++) floor[k] += new UnityEngine.Vector2(11, -28);
            var sim = Levels.NewSim(Levels.WarehouseStart, 0, def);
            Assert.IsFalse(sim.InSolid(sim.x, sim.y + RivetSim.R - 1), "spawned clear of the floor");
            for (float t = 0; t < 4; t += Dt) sim.Step(Dt, new SimInput());
            Assert.AreEqual(0, sim.deaths, "he stays on the raised floor");
            Assert.IsTrue(sim.grounded);
            Assert.That(sim.y + RivetSim.R, Is.EqualTo(432).Within(2f), "resting on its top");
            sim.Restart();
            Assert.IsFalse(sim.InSolid(sim.x, sim.y + RivetSim.R - 1), "a respawn lifts him too");
        }

        [Test]
        public void InSolid_KnowsTheFloorFromTheAirAbove()
        {
            var sim = Levels.NewSim(Levels.WarehouseStart);
            Assert.IsTrue(sim.InSolid(60, 470), "under the start floor");
            Assert.IsFalse(sim.InSolid(60, 450), "above it");
            Assert.IsFalse(sim.InSolid(1250, 470), "over the first pit");
        }
    }
}
