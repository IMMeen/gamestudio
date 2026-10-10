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
