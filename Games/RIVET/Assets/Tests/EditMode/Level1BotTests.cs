using NUnit.Framework;
using Rivet.Sim;
using UnityEngine;

namespace Rivet.Tests
{
    // Playtest bots in the spirit of the prototype's headless bots (design spec section 15):
    // they drive the real RivetSim with scripted input and check the level is beatable as designed.
    public class Level1BotTests
    {
        const float Dt = RivetSim.STEP;

        static void Run(RivetSim sim, float seconds, System.Func<RivetSim, SimInput> policy, System.Func<RivetSim, bool> until)
        {
            for (int i = 0; i < seconds / Dt; i++)
            {
                sim.Step(Dt, policy(sim));
                if (until(sim)) return;
            }
            Assert.Fail($"Timed out: x={sim.x:0} y={sim.y:0} wallet={sim.wallet} deaths={sim.deaths}");
        }

        [Test]
        public void HoldingRight_ClearsAllThreePits_AndAffordsTheJumpBay()
        {
            var sim = new RivetSim(Levels.Get(0), 0);
            Assert.IsFalse(sim.canJump, "Level 1 starts without the jump");

            Run(sim, 40, _ => new SimInput { move = 1 }, s => s.infuse > 0 || s.deaths > 0 || s.bayMsg > 0);

            Assert.AreEqual(0, sim.deaths, "Ramps should launch Rivet over every pit");
            Assert.Greater(sim.infuse, 0f, $"Should reach the bay with at least 6 orbs (wallet {sim.wallet})");
        }

        [Test]
        public void FullRun_BuysJump_ThenReachesTheExitLedge()
        {
            var sim = new RivetSim(Levels.Get(0), 0);
            Run(sim, 40, _ => new SimInput { move = 1 }, s => s.infuse > 0 || s.deaths > 0);
            Assert.AreEqual(0, sim.deaths);
            Assert.IsTrue(sim.ExitLocked, "Exit stays locked until the jump is bought");

            Run(sim, 5, _ => new SimInput(), s => s.canJump);
            Assert.IsFalse(sim.ExitLocked, "Buying the jump unlocks the exit");

            // The exit ledge (x 5660-5800, top y = 350) overhangs the cubby mouth, so roll left past it,
            // then jump back right onto it.
            bool turned = false, jumped = false;
            Run(sim, 10, s =>
            {
                if (!turned && s.x < 5590) turned = true;
                if (turned && !jumped && s.grounded && s.vx > 60) { s.PressJump(); jumped = true; }
                int move = !turned ? -1 : s.x < 5735 ? 1 : 0;
                return new SimInput { move = move, jumpHeld = true };
            }, s => s.exiting > 0 || s.deaths > 0);

            Assert.AreEqual(0, sim.deaths);
            Run(sim, 3, _ => new SimInput(), s => s.gone);
            Assert.IsTrue(sim.events.Contains(SimEvent.LevelDone));
        }

        static RivetSim AtTheBay(int wallet)
        {
            var sim = new RivetSim(Levels.Get(0), wallet);
            sim.x = 5700; sim.y = 460 - RivetSim.R - 1; sim.vx = sim.vy = 0;
            return sim;
        }

        [Test]
        public void Bay_DrainsTheCostIntoTheMeter_WhileRivetIsInside_ThenCharges()
        {
            var sim = AtTheBay(10);
            var bay = sim.level.cubby;
            Assert.IsFalse(sim.bayOpen, "The bay starts dormant");
            int drains = 0; bool insideBeforeFull = false;
            Run(sim, 8, s => { s.events.Clear(); return new SimInput { move = 1 }; }, s =>
            {
                insideBeforeFull |= !s.bayOpen && s.x > bay.x0;
                drains += s.events.FindAll(e => e == SimEvent.BayDrain).Count;
                return s.infuse > 0;
            });
            Assert.IsTrue(insideBeforeFull, "No energy wall: Rivet rolls straight in");
            Assert.AreEqual(bay.cost, drains, "One drain per orb of the cost");
            Assert.AreEqual(10 - bay.cost, sim.wallet, "Exactly the cost is taken");
            Assert.AreEqual(1f, sim.BayFill, 1e-4, "The meter is full");
        }

        [Test]
        public void Bay_WithTooFewOrbs_KeepsWhatItGot_UntilRivetBringsTheRest()
        {
            var sim = AtTheBay(5);
            bool told = false;
            for (int i = 0; i < 3 / Dt; i++)
            {
                sim.Step(Dt, new SimInput { move = 1 });
                told |= sim.events.Contains(SimEvent.NotEnoughOrbs);
            }
            Assert.IsFalse(sim.bayOpen, "Not full: it stays powering up");
            Assert.AreEqual(0, sim.wallet, "Every orb he had went into the meter");
            Assert.AreEqual(5, sim.bayDrained);
            Assert.IsTrue(told, "The game notes he needs more orbs");
            // he leaves, comes back with more, and it finishes filling and charges him
            for (int i = 0; i < 1.5f / Dt; i++) sim.Step(Dt, new SimInput { move = -1 });
            Assert.AreEqual(5, sim.bayDrained, "The meter keeps its charge while he's away");
            sim.wallet = 3;
            bool charged = false;
            for (int i = 0; i < 4 / Dt && !charged; i++) { sim.Step(Dt, new SimInput { move = 1 }); charged = sim.infuse > 0; }
            Assert.IsTrue(sim.bayOpen);
            Assert.IsTrue(charged);
            Assert.AreEqual(2, sim.wallet, "Only the missing orb is taken");
        }

        [Test]
        public void NoInput_RivetStaysAtTheSpawnCheckpoint()
        {
            var sim = new RivetSim(Levels.Get(0), 0);
            float x0 = sim.x;
            for (int i = 0; i < 5 / Dt; i++) sim.Step(Dt, new SimInput());
            Assert.That(sim.x, Is.EqualTo(x0).Within(0.5f));
            Assert.IsTrue(sim.grounded);
        }

        [Test]
        public void JumpRise_MatchesSpec_About126px()
        {
            var sim = new RivetSim(Levels.Get(0), 0) { canJump = true };
            Run(sim, 2, _ => new SimInput(), s => s.grounded);
            float startY = sim.y, minY = sim.y;
            sim.PressJump();
            Run(sim, 2, s => new SimInput { jumpHeld = true }, s => { minY = Mathf.Min(minY, s.y); return s.grounded && minY < startY - 50; });
            Assert.That(startY - minY, Is.EqualTo(126).Within(4), "Design spec section 4: single jump rises about 126 px");
        }
    }
}
