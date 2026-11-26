using NUnit.Framework;
using Rivet.Sim;
using UnityEngine;

namespace Rivet.Tests
{
    public class Level5ChainTests
    {
        const float Dt = RivetSim.STEP;

        static RivetSim Load(int i)
        => Levels.NewSim(i, 0);

        [Test]
        public void AcidHall_StartsWithMagnetism_FromTheChemicalVatsBay()
        {
            var sim = Load(Levels.WarehouseStart + 5);
            Assert.IsTrue(sim.canMagnet);
            Assert.IsTrue(sim.canDouble, "Double Jump comes from Deep Storage now");
            Assert.AreEqual(12, sim.chains.Count);
        }

        [Test]
        public void MagnetizeNearAHook_Latches_AndClimbingRespectsLimits()
        {
            var sim = Load(Levels.WarehouseStart + 5);
            var ch = sim.chains[0];
            var end = ch.End;
            sim.x = end.x - 20; sim.y = end.y - 10; sim.vx = 100; sim.vy = 0; sim.grounded = false;
            sim.PressMagnet();
            for (int i = 0; i < 30 && sim.chain == null; i++) sim.Step(Dt, new SimInput { magKeyHeld = true });
            Assert.AreSame(ch, sim.chain, "A chain within 36 px latches Rivet on");

            for (int i = 0; i < 3 / Dt; i++) sim.Step(Dt, new SimInput { climb = -1 });
            Assert.That(ch.d, Is.EqualTo(45).Within(0.01f), "Climbing stops 45 px from the anchor");
            for (int i = 0; i < 3 / Dt; i++) sim.Step(Dt, new SimInput { climb = 1 });
            Assert.That(ch.d, Is.EqualTo(ch.len).Within(0.01f), "Climbing down stops at the hook");
        }

        [Test]
        public void Pumping_BuildsSwing_CappedNearSixtyDegrees()
        {
            var sim = Load(Levels.WarehouseStart + 5);
            var ch = sim.chains[0];
            var end = ch.End;
            sim.x = end.x; sim.y = end.y; sim.vx = sim.vy = 0; sim.grounded = false;
            sim.PressMagnet();
            for (int i = 0; i < 30 && sim.chain == null; i++) sim.Step(Dt, new SimInput { magKeyHeld = true });
            Assert.AreSame(ch, sim.chain);

            float maxTheta = 0;
            for (int i = 0; i < 12 / Dt; i++)
            {
                int dir = Mathf.Abs(ch.omega) < 0.35f ? 1 : (int)Mathf.Sign(ch.omega);
                sim.Step(Dt, new SimInput { move = dir });
                if (i > 6 / Dt) maxTheta = Mathf.Max(maxTheta, Mathf.Abs(ch.theta));
                Assert.AreSame(ch, sim.chain, "Rivet must stay latched while pumping");
            }
            Assert.Greater(maxTheta * Mathf.Rad2Deg, 45f, "Pumping with the swing builds a big arc");
            // The prototype's cap is soft (heavy damping past 60 degrees), so nonstop pumping overshoots to about 80.
            Assert.Less(maxTheta * Mathf.Rad2Deg, 85f, "Swing is held near 60 degrees by the soft cap");
        }

        [Test]
        public void LettingGo_PreventsRegrabbingTheSameChainBriefly()
        {
            var sim = Load(Levels.WarehouseStart + 5);
            var ch = sim.chains[0];
            sim.x = ch.End.x; sim.y = ch.End.y; sim.grounded = false;
            sim.PressMagnet();
            for (int i = 0; i < 30 && sim.chain == null; i++) sim.Step(Dt, new SimInput { magKeyHeld = true });
            sim.PressJump();
            sim.Step(Dt, new SimInput());
            Assert.IsNull(sim.chain);
            sim.PressMagnet();
            for (int i = 0; i < 0.3f / Dt; i++) { sim.Step(Dt, new SimInput { magKeyHeld = true }); Assert.IsNull(sim.chain, "No re-grab for 0.35 s"); }
        }

        // Full crossing, in the spirit of the prototype's chain bot: roll, jump, latch, pump, release forward.
        [Test]
        public void Bot_CrossesTheAcidHall()
        {
            var sim = Load(Levels.WarehouseStart + 5);
            float[] ledges = { 420, 2560 }; // edges to jump from: start floor, rest pillar
            float exitMid = sim.level.exit.x + RivetSim.EXIT_W / 2;
            float lastChainX = -1000;
            int maxSteps = (int)(90 / Dt);
            for (int i = 0; i < maxSteps && sim.exiting <= 0; i++)
            {
                var inp = new SimInput();
                if (sim.chain != null)
                {
                    var ch = sim.chain; lastChainX = ch.x;
                    inp.climb = 1; // hang from the hook for the widest arc
                    inp.move = Mathf.Abs(ch.omega) < 0.35f ? 1 : (int)Mathf.Sign(ch.omega);
                    // let go on the forward upswing once the swing is fast enough
                    if (ch.omega > 0 && ch.theta > 0.5f && ch.theta < 0.8f && ch.d * Mathf.Abs(ch.omega) > 520) sim.PressJump();
                }
                else if (sim.grounded)
                {
                    inp.move = sim.x > 4600 ? (int)Mathf.Sign(exitMid - sim.x) : 1;
                    foreach (var edge in ledges)
                        if (sim.x > edge - 60 && sim.x < edge) { sim.PressJump(); inp.jumpHeld = true; }
                }
                else
                {
                    inp.move = sim.x > 4600 ? (int)Mathf.Sign(exitMid - sim.x) : 1;
                    inp.jumpHeld = sim.vy < 0 && lastChainX < 0; // full-height opening jump
                    // only magnetise once past the chain just released, so it doesn't swing back onto it
                    bool ahead = sim.x > lastChainX + 120;
                    inp.magKeyHeld = ahead;
                    if (ahead && !sim.MagnetOn) sim.PressMagnet();
                }
                sim.Step(Dt, inp);
                Assert.Less(sim.deaths, 3, $"Bot keeps falling in (x={sim.x:0})");
            }
            Assert.Greater(sim.exiting, 0f, $"Bot should reach the exit (stopped at x={sim.x:0}, deaths={sim.deaths})");
            TestContext.WriteLine($"Acid Hall bot: {sim.runTime:0.0} s, {sim.deaths} falls, {sim.wallet} orbs");
        }
    }
}
