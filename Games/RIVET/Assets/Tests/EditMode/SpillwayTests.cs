using System.Collections.Generic;
using NUnit.Framework;
using Rivet.Sim;
using UnityEngine;

namespace Rivet.Tests
{
    // Level 2, The Spillway (Matt, 2026-10-24): ramps launch Rivet onto posts standing in wide acid pits, and he jumps
    // from each post to the far side. A skilled player takes the whole level in one unbroken roll.
    public class SpillwayTests
    {
        const float Dt = RivetSim.STEP;
        const int Index = 1;

        static RivetSim Load()
        {
            var (magnet, dbl) = Levels.PowersBefore(Index);
            return new RivetSim(Levels.Get(Index), 0, magnet, dbl);
        }

        // The posts: the terrain blocks standing inside an acid pit, as (x0, x1), left to right.
        static List<Vector2> Posts(LevelDef def)
        {
            var posts = new List<Vector2>();
            foreach (var p in def.polys)
            {
                float lo = float.MaxValue, hi = float.MinValue;
                foreach (var v in p) { lo = Mathf.Min(lo, v.x); hi = Mathf.Max(hi, v.x); }
                foreach (var t in def.toxic) if (lo > t.x && hi < t.y) posts.Add(new Vector2(lo, hi));
            }
            posts.Sort((a, b) => a.x.CompareTo(b.x));
            return posts;
        }

        // Holds right the whole way and jumps on each post `lead` px before its end (per post, if given).
        // Returns the slowest roll after first reaching speed, or -1 if Rivet died or never got out.
        static float NonStop(RivetSim sim, float lead = 30, int only = -1, float onlyLead = 30, bool jumpAtLips = false)
        {
            var posts = Posts(sim.level);
            var fired = new HashSet<int>();
            float minV = float.MaxValue; bool fast = false;
            for (int t = 0; t < 40 / Dt; t++)
            {
                if (sim.grounded)
                {
                    for (int k = 0; k < posts.Count; k++)
                    {
                        float ld = k == only ? onlyLead : lead;
                        if (sim.x > posts[k].x && sim.x >= posts[k].y - ld && sim.x < posts[k].y && fired.Add(k)) sim.PressJump();
                    }
                    if (jumpAtLips)
                        for (int k = 0; k < sim.level.toxic.Count; k++)
                            if (sim.x >= sim.level.toxic[k].x - 8 && sim.x < sim.level.toxic[k].x + 4 && fired.Add(100 + k)) sim.PressJump();
                }
                sim.Step(Dt, new SimInput { move = 1, jumpHeld = true });
                if (sim.vx > 340) fast = true;
                if (fast && sim.exiting <= 0) minV = Mathf.Min(minV, sim.vx);
                if (sim.deaths > 0) return -1;
                if (sim.exiting > 0) return minV;
            }
            return -1;
        }

        [Test]
        public void ItIsLevel2_AWarehouseLevel_WithTheJump()
        {
            var def = Levels.Get(Index);
            Assert.AreEqual("The Spillway", def.name);
            Assert.AreEqual("The Loading Floor", Levels.Get(0).name);
            Assert.AreEqual("The Abandoned Warehouse", Levels.Get(2).name, "the old Level 2 is now Level 3");
            Assert.IsNull(def.backdrop, "the warehouse backdrop");
            Assert.Less(Index, Levels.ActTwoStart);
            var sim = Load();
            Assert.IsTrue(sim.canJump, "bought at the end of Level 1");
            Assert.IsFalse(sim.ExitLocked);
            Assert.AreEqual(4, def.ramps.Count);
            Assert.AreEqual(4, def.toxic.Count);
            Assert.AreEqual(5, Posts(def).Count);
        }

        [Test]
        public void ASkilledPlayer_TakesTheWholeLevelInOneUnbrokenRoll()
        {
            var sim = Load();
            float minV = NonStop(sim);
            Assert.Greater(minV, 300f, "never slows down: the floors between the pits leave room to land and roll on");
            Assert.AreEqual(0, sim.deaths);
            Assert.AreEqual(sim.level.cells.Count, sim.wallet, "every orb lies on the line of the run");
            Assert.Less(sim.runTime, 13f);
        }

        [Test]
        public void RampsAlone_DropRivetInTheAcid()
        {
            var sim = Load();
            Assert.AreEqual(-1, NonStop(sim, lead: -999), "never jumping");
            Assert.AreEqual(1, sim.deaths);
            Assert.Less(sim.x, 800f, "back at the start after the first pit");
        }

        // The jump has to come from the post: jumping at the top of a ramp, even at full speed, falls short.
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void JumpingAtTheTopOfARamp_FallsShort(int pit)
        {
            var sim = Load();
            var posts = Posts(sim.level);
            var lips = new HashSet<int>();
            float edge = sim.level.toxic[pit].x;
            var fired = new HashSet<int>();
            for (int t = 0; t < 40 / Dt && sim.deaths == 0 && sim.exiting <= 0; t++)
            {
                if (sim.grounded)
                {
                    if (sim.x >= edge - 8 && sim.x < edge + 4 && lips.Add(0)) sim.PressJump();
                    for (int k = 0; k < posts.Count; k++)
                        if (!(posts[k].x > edge && posts[k].y < sim.level.toxic[pit].y) && sim.x > posts[k].x && sim.x >= posts[k].y - 30 && sim.x < posts[k].y && fired.Add(k)) sim.PressJump();
                }
                sim.Step(Dt, new SimInput { move = 1, jumpHeld = true });
            }
            Assert.AreEqual(1, sim.deaths, $"pit {pit + 1}");
        }

        // How forgiving the jump off each post is in a non-stop roll: jumping anywhere in the last stretch of the post works.
        [Test]
        public void EachPostJump_HasAFairWindow()
        {
            int n = Posts(Levels.Get(Index)).Count;
            for (int k = 0; k < n; k++)
            {
                int ok = 0;
                for (float lead = 5; lead <= 80; lead += 5) if (NonStop(Load(), only: k, onlyLead: lead) > 300) ok++;
                Assert.AreEqual(16, ok, $"post {k + 1}: a jump 5-80 px before its end clears it");
            }
        }

        // A player who stops can still make it: from a standstill at each checkpoint.
        [Test]
        public void FromAStandstillAtEachCheckpoint_ItCanStillBeDone()
        {
            for (int c = 0; c < Levels.Get(Index).checkpoints.Count; c++)
            {
                var sim = Load();
                sim.cp = sim.checkpoints[c]; sim.Restart();
                Assert.Greater(NonStop(sim), -1f, $"from checkpoint {c + 1}");
            }
        }
    }
}
