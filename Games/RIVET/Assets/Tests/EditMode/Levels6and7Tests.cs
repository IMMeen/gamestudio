using NUnit.Framework;
using Rivet.Sim;
using UnityEngine;

namespace Rivet.Tests
{
    public class Levels6and7Tests
    {
        const float Dt = RivetSim.STEP;

        static RivetSim Load(int i, int wallet = 0)
        {
            var (magnet, dbl) = Levels.PowersBefore(i);
            return new RivetSim(Levels.Get(i), wallet, magnet, dbl);
        }

        static void PlaceOn(RivetSim sim, float x, float surfaceY)
        {
            sim.x = x; sim.y = surfaceY - RivetSim.R - 1; sim.vx = sim.vy = 0; sim.prevY = sim.y;
        }

        [Test]
        public void Level6_RidingASinkingLiftDown_IsADeath()
        {
            var sim = Load(5);
            var lift = sim.lifts[0]; // 440 -> 610, below the acid surface at 545
            Assert.IsTrue(lift.Dips);
            PlaceOn(sim, lift.x + lift.w / 2, lift.y);
            bool acid = false;
            for (int i = 0; i < 5 / Dt && !acid; i++) { sim.Step(Dt, new SimInput()); acid = sim.events.Contains(SimEvent.AcidDeath); sim.events.Clear(); }
            Assert.IsTrue(acid, "Spec: riding a sinking lift down is a death");
        }

        [Test]
        public void Level6_LiftPhaseOffsets_StaggerTheWave()
        {
            var sim = Load(5);
            sim.Step(Dt, new SimInput());
            // y = y0 + (y1 - y0) * (1 - cos(2*pi*(t/T + ph))) / 2, sampled just after t = 0
            Assert.That(sim.lifts[1].y, Is.EqualTo(330 + (600 - 330) * 0.5f).Within(2f), "ph 0.25 starts halfway");
            Assert.That(sim.lifts[0].y, Is.EqualTo(440).Within(0.5f), "no phase starts at y0");
        }

        [Test]
        public void Level7_StartsWithJumpAndMagnetism_NotDoubleJump()
        {
            var sim = Load(6);
            Assert.IsTrue(sim.canJump && sim.canMagnet);
            Assert.IsFalse(sim.canDouble);
            Assert.IsTrue(sim.ExitLocked, "Level 7's exit needs Double Jump");
        }

        // The exit ledge (x 5940-6120, top y 260) is 200 px above the floor: out of single-jump reach (126 px).
        static bool TryReachExitLedge(RivetSim sim)
        {
            // back off to the left for a run-up, then run right, jump at x 5700 and double-jump at the top
            bool backedOff = false, jumped = false, doubled = false;
            for (int i = 0; i < 8 / Dt; i++)
            {
                var inp = new SimInput { jumpHeld = true };
                if (!backedOff) { inp.move = -1; if (sim.x < 5600) backedOff = true; }
                else if (!jumped) { inp.move = 1; if (sim.x > 5700 && sim.grounded) { sim.PressJump(); jumped = true; } }
                else
                {
                    inp.move = sim.x < 6046 ? 1 : 0;
                    if (!doubled && sim.vy > -60 && !sim.grounded) { sim.PressJump(); doubled = true; }
                }
                sim.Step(Dt, inp);
                if (sim.grounded && sim.y < 260) return true;
                if (sim.exiting > 0) return true;
            }
            return false;
        }

        [Test]
        public void Level7_ExitLedge_NeedsDoubleJump()
        {
            var without = Load(6);
            foreach (var o in without.orbs) o.got = true;
            PlaceOn(without, 5900, 460);
            Assert.IsFalse(TryReachExitLedge(without), "A single jump must not reach the exit ledge");

            var with = Load(6, wallet: 50);
            foreach (var o in with.orbs) o.got = true;
            PlaceOn(with, 6000, 460);
            for (int i = 0; i < 6 / Dt && with.infuse <= 0; i++) with.Step(Dt, new SimInput { move = 1 });
            Assert.Greater(with.infuse, 0f, "Rivet buys Double Jump at the bay");
            Assert.AreEqual(0, with.wallet, "Double Jump costs 50 orbs");
            for (int i = 0; i < 3 / Dt; i++) with.Step(Dt, new SimInput());
            Assert.IsTrue(with.canDouble);
            Assert.IsFalse(with.ExitLocked);
            Assert.IsTrue(TryReachExitLedge(with), "With Double Jump the exit ledge is reachable");
        }

        [Test]
        public void Level7_HasTooFewOrbsForTheBayOnItsOwn()
        {
            // Spec: the bay costs 50 but the level holds 17, so players must carry orbs in.
            var def = Levels.Get(6);
            Assert.AreEqual(17, def.cells.Count);
            Assert.AreEqual(50, def.cubby.cost);
        }

        [Test]
        public void DoubleJump_ReachesAbout217px()
        {
            var sim = Load(6);
            sim.canDouble = true;
            PlaceOn(sim, 200, 460);
            for (int i = 0; i < 0.5f / Dt; i++) sim.Step(Dt, new SimInput());
            float start = sim.y, min = sim.y; bool doubled = false;
            sim.PressJump();
            for (int i = 0; i < 2 / Dt; i++)
            {
                if (!doubled && sim.vy > -5 && !sim.grounded) { sim.PressJump(); doubled = true; }
                sim.Step(Dt, new SimInput { jumpHeld = true });
                min = Mathf.Min(min, sim.y);
            }
            Assert.That(start - min, Is.EqualTo(217).Within(8), "Spec section 4: double jump total reach about 217 px");
        }
    }
}
