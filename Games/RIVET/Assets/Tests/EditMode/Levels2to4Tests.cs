using NUnit.Framework;
using Rivet.Sim;
using UnityEngine;

namespace Rivet.Tests
{
    // Targeted checks for Levels 2-4, matching how the prototype verified them (design spec section 15:
    // "checked by loading and targeted tests (bay, locked exit, lifts)").
    public class Levels2to4Tests
    {
        const float Dt = RivetSim.STEP;

        static RivetSim Load(int i, int wallet = 0)
        => Levels.NewSim(i, wallet);

        static void StepFor(RivetSim sim, float seconds, SimInput inp = default)
        {
            for (int i = 0; i < seconds / Dt; i++) sim.Step(Dt, inp);
        }

        static void PlaceOn(RivetSim sim, float x, float surfaceY)
        {
            sim.x = x; sim.y = surfaceY - RivetSim.R - 1; sim.vx = sim.vy = 0; sim.prevY = sim.y;
        }

        [TestCase(5), TestCase(6), TestCase(7), TestCase(8), TestCase(9), TestCase(10), TestCase(11), TestCase(12)]
        public void EveryWarehouseLevel_SpawnsSafely_WithTheJump(int i)
        {
            var sim = Load(i);
            StepFor(sim, 5);
            Assert.AreEqual(0, sim.deaths, "Standing still at the first checkpoint must be safe");
            Assert.IsTrue(sim.grounded);
            Assert.IsTrue(sim.canJump, "Rivet arrives from Deep Storage with the jump");
            Assert.LessOrEqual(sim.orbs.Count, 20, "Spec: at most 20 orbs per level");
        }

        [Test]
        public void RottingCatwalk_CollapsesAfterLanding_AndReturns()
        {
            var sim = Load(Levels.WarehouseStart + 2);
            var cw = sim.catwalks[0]; // x 960, y 230, rotting
            Assert.IsTrue(cw.rotting);
            PlaceOn(sim, cw.x + cw.w / 2, cw.y);
            StepFor(sim, 0.2f);
            Assert.AreEqual(RivetSim.CatwalkState.Shaking, cw.state, "Landing on a rotting catwalk starts it shaking");
            StepFor(sim, 0.5f);
            Assert.AreEqual(RivetSim.CatwalkState.Falling, cw.state, "It falls 0.55 s after Rivet lands");
            StepFor(sim, 7f);
            Assert.AreEqual(RivetSim.CatwalkState.Ok, cw.state, "It comes back 5 s after it has gone");
        }

        [Test]
        public void SolidCatwalk_HoldsRivet()
        {
            var sim = Load(Levels.WarehouseStart + 2);
            var cw = sim.catwalks[1]; // x 2750, solid
            Assert.IsFalse(cw.rotting);
            PlaceOn(sim, cw.x + cw.w / 2, cw.y);
            StepFor(sim, 3f);
            Assert.AreEqual(RivetSim.CatwalkState.Ok, cw.state);
            Assert.That(sim.y, Is.EqualTo(cw.y - RivetSim.R).Within(1.5f));
        }

        [Test]
        public void JumpingUpThroughACatwalk_LandsOnTop()
        {
            var sim = Load(Levels.WarehouseStart + 2);
            var cw = sim.catwalks[1]; // x 2750..2910, y 330 over a pit; floor ends at 2650
            PlaceOn(sim, 2600, 360); // on the slope top of the second floor (y 360)
            sim.PressJump();
            for (int i = 0; i < 2 / Dt; i++)
            {
                sim.Step(Dt, new SimInput { move = sim.x < cw.x + cw.w / 2 ? 1 : 0, jumpHeld = true });
                if (sim.grounded && sim.y < cw.y) break;
            }
            Assert.AreEqual(0, sim.deaths);
            Assert.That(sim.y, Is.EqualTo(cw.y - RivetSim.R).Within(2f), "Rivet should be standing on the catwalk");
        }

        [Test]
        public void FreightLift_CarriesRivetUp()
        {
            var sim = Load(Levels.WarehouseStart + 3);
            var lift = sim.lifts[0]; // x 1170 w 110, 480 -> 230 over half of a 5 s cycle
            PlaceOn(sim, lift.x + lift.w / 2, lift.y);
            StepFor(sim, 2.5f);
            Assert.AreEqual(0, sim.deaths);
            Assert.IsTrue(sim.grounded);
            Assert.AreSame(lift, sim.onElev);
            Assert.That(sim.y, Is.EqualTo(230 - RivetSim.R).Within(3f), "Rivet rides the deck to its top stop");
        }

        [Test]
        public void JumpOffARisingLift_GetsExtraHeight()
        {
            var still = Load(Levels.WarehouseStart + 3); PlaceOn(still, 300, 460);
            StepFor(still, 0.5f);
            float baseRise = JumpRise(still);

            var sim = Load(Levels.WarehouseStart + 3);
            var lift = sim.lifts[0];
            PlaceOn(sim, lift.x + lift.w / 2, lift.y);
            StepFor(sim, 1.25f); // mid-climb, fastest upward speed
            Assert.AreSame(lift, sim.onElev);
            Assert.Greater(JumpRise(sim), baseRise + 10, "The prototype adds 60% of the lift's upward speed to a jump");
        }

        static float JumpRise(RivetSim sim)
        {
            float start = sim.y, min = sim.y;
            sim.PressJump();
            for (int i = 0; i < 1.2f / Dt; i++) { sim.Step(Dt, new SimInput { jumpHeld = true }); min = Mathf.Min(min, sim.y); }
            return start - min;
        }

        [Test]
        public void Acid_KillsAndRespawnsAtCheckpoint()
        {
            var sim = Load(Levels.WarehouseStart + 3);
            sim.x = 1340; sim.y = 500; // over the acid between x 1100 and 1400, clear of the lift at 1170-1280
            bool acid = false;
            for (int i = 0; i < 2 / Dt && !acid; i++) { sim.Step(Dt, new SimInput()); acid = sim.events.Contains(SimEvent.AcidDeath); sim.events.Clear(); }
            Assert.IsTrue(acid, "Touching acid is a death");
            Assert.AreEqual(1, sim.deaths);
            Assert.That(sim.x, Is.EqualTo(sim.cp.pos.x).Within(1f));
        }

        [Test]
        public void Level4_ExitStaysLockedUntilMagnetismIsBought()
        {
            var sim = Load(Levels.WarehouseStart + 4, wallet: 20);
            Assert.IsFalse(sim.canMagnet);
            Assert.IsTrue(sim.ExitLocked);

            // Roll in from the last floor: through the red exit field and on into the bay.
            foreach (var o in sim.orbs) o.got = true; // keep the wallet exact
            PlaceOn(sim, 6300, 340);
            for (int i = 0; i < 6 / Dt && sim.infuse <= 0; i++) sim.Step(Dt, new SimInput { move = 1 });
            Assert.Greater(sim.infuse, 0f, "Rivet passes through the locked exit and reaches the bay");
            Assert.AreEqual(0, sim.wallet, "Magnetism costs 20 orbs");
            Assert.AreEqual(0f, sim.exiting, "A red exit must not let Rivet leave");

            StepFor(sim, 3f);
            Assert.IsTrue(sim.canMagnet);
            Assert.IsFalse(sim.ExitLocked);

            for (int i = 0; i < 6 / Dt && sim.exiting <= 0; i++) sim.Step(Dt, new SimInput { move = sim.x > 6596 ? -1 : 0 });
            Assert.Greater(sim.exiting, 0f, "Once charged, rolling back into the exit leaves the level");
        }

        [Test]
        public void Level4_NotEnoughOrbs_LeavesTheBayPartCharged()
        {
            var sim = Load(Levels.WarehouseStart + 4, wallet: 19);
            foreach (var o in sim.orbs) o.got = true; // the orb at x 6400 would top the wallet up to 20
            PlaceOn(sim, 6300, 340);
            bool refused = false;
            for (int i = 0; i < 6 / Dt && !refused; i++) { sim.Step(Dt, new SimInput { move = 1 }); refused = sim.events.Contains(SimEvent.NotEnoughOrbs); sim.events.Clear(); }
            Assert.IsTrue(refused);
            Assert.AreEqual(0, sim.wallet, "His 19 orbs went into the meter");
            Assert.AreEqual(19, sim.bayDrained, "and it stays one short until he brings another");
            Assert.IsFalse(sim.bayOpen);
            Assert.IsFalse(sim.canMagnet);
        }
    }
}
