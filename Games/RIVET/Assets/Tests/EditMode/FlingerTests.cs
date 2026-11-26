using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Rivet.Sim;
using UnityEngine;

namespace Rivet.Tests
{
    // The Flinger (Corrupted Robot, concept v0.1): it sees, winds up, lobs a chunk of rubble that costs half a hexagon,
    // the shadow gives the warning, walls are cover, the dead zone is safe, a Burst or Slam wrecks it, and a bot can
    // finish a level past it. Test street: flat at y 460, Flinger on x 1300-1700 starting at 1500 facing left.
    public class FlingerTests
    {
        const float Dt = RivetSim.STEP;

        static RivetSim Street(bool wall = false, bool ceiling = false)
        {
            var def = new LevelDef
            {
                name = "FlingerStreet", xMax = 3000,
                polys = new List<Vector2[]>
                {
                    new[] { new Vector2(-300, 1100), new Vector2(-300, -300), new Vector2(-60, -300), new Vector2(-60, 460), new Vector2(2900, 460), new Vector2(2900, 1100) },
                },
                checkpoints = new List<Vector2> { new(60, 460) }, exit = new Vector2(2700, 460),
            };
            if (wall) def.polys.Add(new[] { new Vector2(1000, 460), new Vector2(1000, 200), new Vector2(1060, 200), new Vector2(1060, 460) });
            if (ceiling) def.polys.Add(new[] { new Vector2(700, 300), new Vector2(700, 270), new Vector2(1300, 270), new Vector2(1300, 300) });
            def.flingers.Add(new FlingerDef(1500, 460, 1300, 1700, -1));
            var sim = new RivetSim(def, 0, true, true) { canBurst = true, canShield = true };
            return sim;
        }

        static void Place(RivetSim sim, float x)
        {
            sim.x = x; sim.y = 460 - RivetSim.R - 1; sim.vx = sim.vy = 0; sim.prevY = sim.y; sim.grounded = true;
        }

        // Step with a policy until `until` or the time is up; returns elapsed seconds.
        static float Run(RivetSim sim, float seconds, System.Func<RivetSim, SimInput> policy, System.Func<RivetSim> unusedNone = null, System.Func<RivetSim, bool> until = null)
        {
            int n = Mathf.RoundToInt(seconds / Dt);
            for (int i = 0; i < n; i++)
            {
                sim.events.Clear();
                sim.Step(Dt, policy(sim));
                if (until != null && until(sim)) return i * Dt;
            }
            return seconds;
        }

        static SimInput Still(RivetSim s) => default;

        [Test]
        public void SeesRivetInRange_WindsUp_AndThrowsOnSchedule()
        {
            var sim = Street(); Place(sim, 1100);
            float tSense = -1, tWind = -1, tThrow = -1; float t = 0;
            Run(sim, 6, Still, until: s =>
            {
                t += Dt;
                if (s.events.Contains(SimEvent.FlingerSense) && tSense < 0) tSense = t;
                if (s.events.Contains(SimEvent.FlingerWindup) && tWind < 0) tWind = t;
                if (s.events.Contains(SimEvent.FlingerThrow)) { tThrow = t; return true; }
                return false;
            });
            Assert.Greater(tSense, 0, "it sensed him");
            Assert.AreEqual(RivetSim.FLINGER_ALERT, tWind - tSense, 0.05f, "alert, then the wind-up starts");
            Assert.AreEqual(RivetSim.FLINGER_WINDUP + RivetSim.FLINGER_RELEASE, tThrow - tWind, 0.05f, "wind-up, then the release inside the Throw clip");
        }

        [Test]
        public void StandingStill_TheRubbleLandsOnHim_ForHalfAHexagon()
        {
            var sim = Street(); Place(sim, 1100);
            float h0 = sim.health;
            Run(sim, 8, Still, until: s => s.health < h0);
            Assert.AreEqual(h0 - RivetSim.FLINGER_DAMAGE, sim.health, 1e-4f);
            Assert.AreEqual(0, sim.deaths);
        }

        [Test]
        public void ShadowSpot_IsKnownFromTheMomentOfTheThrow_AndMatchesWhereItLands()
        {
            var sim = Street(); Place(sim, 1050);
            RivetSim.Rubble r = null; Vector2 predicted = default; float born = 0, t = 0; Vector2 burst = default; float burstAt = -1;
            Run(sim, 8, Still, until: s =>
            {
                t += Dt;
                if (r == null && s.rubble.Count > 0) { r = s.rubble[0]; predicted = r.land; born = t; s.x = 200; s.vx = 0; }   // he steps out of it, so nothing but the street stops it
                if (r != null && s.rubbleLandings.Count > 0) { burst = s.rubbleLandings[0]; burstAt = t; return true; }
                return false;
            });
            Assert.NotNull(r, "a chunk was thrown");
            Assert.Less(Vector2.Distance(predicted, burst), 3f, "the shadow is where it lands");
            Assert.GreaterOrEqual(burstAt - born, RivetSim.FLINGER_FLIGHT_MIN - 0.06f, "at least about a second between the throw and the landing");
            Assert.AreEqual(460, predicted.y, 6f, "it lands on the street");
        }

        [Test]
        public void RollingClear_AfterTheThrow_NeverGetsHit()
        {
            var sim = Street(); Place(sim, 1050);
            int hits = 0; bool thrown = false;
            float h0 = sim.health;
            // run left, away, as soon as the chunk leaves the arm: five chunks' worth of time
            for (int i = 0; i < 20 / Dt; i++)
            {
                sim.events.Clear();
                if (sim.events.Contains(SimEvent.FlingerThrow)) thrown = true;
                sim.Step(Dt, new SimInput { move = sim.rubble.Count > 0 ? (sim.x > 200 ? -1 : 1) : 0 });
                if (sim.health < h0) { hits++; h0 = sim.health; }
                if (sim.rubble.Count > 0) thrown = true;
            }
            Assert.IsTrue(thrown, "it kept throwing");
            Assert.AreEqual(0, hits, "rolling out of the shadow always dodges it");
        }

        [Test]
        public void ARunningBot_GetsPastWithoutALoss()
        {
            var sim = Street(); Place(sim, 400);
            float h0 = sim.health;
            Run(sim, 40, s =>
            {
                var f = s.flingers[0];
                if (s.grounded && s.x < f.x && f.x - s.x < 110) s.PressJump();
                return new SimInput { move = 1, jumpHeld = true };
            }, until: s => s.x > 2400);
            Assert.Greater(sim.x, 2400, "ran straight through its sight");
            Assert.AreEqual(h0, sim.health, 1e-4f, "a moving target is never hit: the throw is aimed where he was");
        }

        [Test]
        public void ACrateOrWall_IsCover_ItNeverThrowsAtAHiddenRivet()
        {
            var sim = Street(wall: true); Place(sim, 900);   // wall at x 1000-1060 between them, 200 px tall: head height 100 px
            int throws = 0;
            Run(sim, 10, Still, until: s => { if (s.events.Contains(SimEvent.FlingerThrow)) throws++; return false; });
            Assert.AreEqual(0, throws, "no sight, no throw");
            Assert.AreEqual(0, sim.rubble.Count);
        }

        [Test]
        public void ACeiling_StopsTheChunk_Cover()
        {
            // under a low slab: the Flinger sees him (the slab is above both) but the arc would clip it
            var sim = Street(ceiling: true); Place(sim, 1100);
            float h0 = sim.health;
            Run(sim, 12, Still);
            Assert.AreEqual(h0, sim.health, 1e-4f, "the chunk bursts on the slab above, not on him");
        }

        [Test]
        public void InsideTheDeadZone_ItNeverThrows_AndABurstWrecksIt()
        {
            var sim = Street(); Place(sim, 1500 - 60 - RivetSim.R);   // up against its body, well inside the minimum range
            int throws = 0;
            Run(sim, 5, Still, until: s => { if (s.events.Contains(SimEvent.FlingerThrow)) throws++; return false; });
            Assert.AreEqual(0, throws);
            sim.PressBurst();
            bool wrecked = false;
            Run(sim, 1, Still, until: s => wrecked |= s.events.Contains(SimEvent.FlingerDestroyed));
            Assert.IsTrue(wrecked);
            Assert.IsTrue(sim.flingers[0].destroyed);
        }

        [Test]
        public void ABotCanWreckIt_ByRunningUpToIt_TakingAtMostOneHit()
        {
            var sim = Street(); Place(sim, 700);
            float h0 = sim.health; bool burst = false;
            Run(sim, 20, s =>
            {
                if (!burst && Mathf.Abs(s.x - sim.flingers[0].x) < 105) { s.PressBurst(); burst = true; }
                return new SimInput { move = s.x < sim.flingers[0].x ? 1 : 0 };
            }, until: s => s.flingers[0].destroyed);
            Assert.IsTrue(sim.flingers[0].destroyed, "it can be reached and wrecked");
            Assert.GreaterOrEqual(sim.health, h0 - RivetSim.FLINGER_DAMAGE, "at most one half-hexagon hit on the way");
        }

        [Test]
        public void AGroundSlam_OnItsFloor_WrecksIt()
        {
            var sim = Street(); sim.canSlam = true;
            Place(sim, 1500 - 80);
            sim.x = 1500 - 120; sim.y = 300; sim.vy = 0; sim.grounded = false;
            sim.PressSlam();
            Run(sim, 2, Still, until: s => s.flingers[0].destroyed);
            Assert.IsTrue(sim.flingers[0].destroyed);
        }

        [Test]
        public void AShield_BlocksTheChunk()
        {
            var sim = Street(); Place(sim, 1100);
            float h0 = sim.health; bool blocked = false;
            Run(sim, 9, s => new SimInput { shieldHeld = s.rubble.Count > 0 || s.flingers[0].state == RivetSim.FlingerState.Throw }, until: s => { blocked |= s.events.Contains(SimEvent.ShieldBlock); return blocked; });
            Assert.IsTrue(blocked || sim.health == h0);
            Assert.AreEqual(h0, sim.health, 1e-4f);
        }

        [Test]
        public void ItsBody_IsSolidButHarmless()
        {
            var sim = Street(); Place(sim, 1500 - 200);
            float h0 = sim.health;
            Run(sim, 4, s => new SimInput { move = 1 });
            Assert.Greater(sim.flingers[0].x - sim.x, 0, "pushed back, never inside");
            Assert.GreaterOrEqual(sim.health, h0 - RivetSim.FLINGER_DAMAGE, "only its rubble hurts");
        }

        [Test]
        public void RespawnResetsIt_AndALostRubbleIsGone()
        {
            var sim = Street(); Place(sim, 1100);
            Run(sim, 4, Still, until: s => s.rubble.Count > 0);
            Assert.Greater(sim.rubble.Count, 0);
            sim.Die();
            Assert.AreEqual(0, sim.rubble.Count);
            Assert.AreEqual(RivetSim.FlingerState.Patrol, sim.flingers[0].state);
        }


        // Level 28's test placement: past the bus, before the exit. Rolling off the bus's end and jumping its body gets to the exit.
        [Test]
        public void Level28_TheFlingerCanBeJumped_ToTheExit()
        {
            var sim = Levels.NewSim(Levels.CityStart + 1);
            sim.debrisOff = true; sim.scampers.Clear();
            Assert.AreEqual(1, sim.flingers.Count);
            var f = sim.flingers[0];
            Assert.AreEqual(sim.level.polys.Count > 0, true);
            sim.x = 6520; sim.y = 440; sim.vx = sim.vy = 0; sim.prevY = sim.y;
            float h0 = sim.health;
            for (int k = 0; k < 15 / Dt && sim.x < sim.level.exit.x - 5 && sim.deaths == 0; k++)
            {
                if (sim.grounded && sim.x < f.x - RivetSim.FLINGER_HW - 20 && f.x - sim.x < RivetSim.FLINGER_HW + 130) sim.PressJump();
                sim.Step(Dt, new SimInput { move = 1, jumpHeld = true });
            }
            Assert.GreaterOrEqual(sim.x, sim.level.exit.x - 5, "made it past the Flinger to the exit");
            Assert.AreEqual(0, sim.deaths);
            Assert.GreaterOrEqual(sim.health, h0 - RivetSim.FLINGER_DAMAGE, "at most one half-hexagon hit");
        }

        [Test]
        public void LevelDoc_RoundTripsFlingers()
        {
            var def = Street().level;
            var back = LevelDoc.FromJson(LevelDoc.FromLevel(def).ToJson()).ToLevel();
            Assert.AreEqual(1, back.flingers.Count);
            Assert.AreEqual(1500, back.flingers[0].x);
            Assert.AreEqual(-1, back.flingers[0].dir);
        }

        // ---- background Flingers (v0.13.2 pilot: Level 29) ----
        static RivetSim BgStreet(bool wallBetween = false)
        {
            var sim = Street(wall: wallBetween);
            sim.flingers.Clear();
            sim.flingers.Add(new RivetSim.Flinger { def = new FlingerDef(1500, 190, 1400, 1600, -1, 0, 7) { } });
            sim.ResetFlingersForTest();
            return sim;
        }

        [Test]
        public void ABackgroundFlinger_SeesAcrossTheStreet_EvenBehindAWall_AndLobsAtTheFloorUnderRivet()
        {
            var sim = BgStreet(true); Place(sim, 900);
            float t = 0; RivetSim.Rubble first = null; Vector2 aimedAt = default;
            Run(sim, 8, Still, until: s => { t += Dt; if (s.rubble.Count > 0 && first == null) { first = s.rubble[0]; aimedAt = first.land; return true; } return false; });
            Assert.IsNotNull(first, "it threw");
            Assert.IsTrue(first.bg);
            Assert.AreEqual(900, aimedAt.x, 3f, "aimed at the spot he stood on");
            Assert.AreEqual(460, aimedAt.y, 6f, "on the floor, where the shadow is drawn");
        }

        [Test]
        public void ABackgroundFlinger_CannotBeHurtByBurstOrSlam()
        {
            var sim = BgStreet(); Place(sim, 1500);
            sim.PressBurst(); Run(sim, 0.3f, Still);
            Assert.IsFalse(sim.flingers[0].destroyed);
            sim.x = 1500; sim.y = 300; sim.vy = 0; sim.prevY = sim.y; sim.grounded = false; sim.PressSlam();
            Run(sim, 2, Still, until: s => s.events.Contains(SimEvent.SlamLand));
            Assert.IsFalse(sim.flingers[0].destroyed);
        }

        [Test]
        public void ABackgroundFlinger_IsNotSolid()
        {
            var sim = BgStreet(); sim.x = 1500; sim.y = 190 - 40; sim.vx = sim.vy = 0; sim.prevY = sim.y;
            float x0 = sim.x; sim.Step(Dt, default);
            Assert.AreEqual(x0, sim.x, 1f, "nothing shoves him out of a robot that is not in the lane");
        }

        [Test]
        public void ABackgroundRubble_BurstsAtItsShadowOnTime_AndRollingOutDodgesIt()
        {
            var sim = BgStreet(); Place(sim, 1100);
            var rng = new System.Random(2); int hurts = 0, throws = 0;
            float h0 = sim.health;
            // roll away from the shadow as soon as a chunk is in flight
            Run(sim, 14, s =>
            {
                var inp = default(SimInput);
                if (s.rubble.Count > 0) inp.move = s.x < s.rubble[0].land.x ? -1 : 1;   // out from under the shadow
                return inp;
            }, until: s => { if (s.events.Contains(SimEvent.FlingerThrow)) throws++; if (s.events.Contains(SimEvent.Hurt)) hurts++; return false; });
            Assert.Greater(throws, 1);
            Assert.AreEqual(0, hurts, "rolling clear of the shadow dodges every chunk");
        }

        [Test]
        public void ABackgroundRubble_StandingStill_CostsHalfAHexagon()
        {
            var sim = BgStreet(); Place(sim, 1100); float h0 = sim.health;
            Run(sim, 8, Still, until: s => s.health < h0);
            Assert.AreEqual(h0 - RivetSim.FLINGER_DAMAGE, sim.health, 1e-3f);
        }

        // ---- the windmill throw (v0.13.3): the stone leaves the hand, then the arm comes round again; one stone per cycle ----
        [Test]
        public void TheStone_LeavesTheHand_AtTheTopOfTheArc_StraightAboveTheBody()
        {
            var sim = Street(); Place(sim, 1100);
            Run(sim, 6, s => { Place(s, 1100); return default; }, until: s => s.rubble.Count > 0);
            Assert.AreEqual(1, sim.rubble.Count);
            var f = sim.flingers[0]; var r = sim.rubble[0];
            Assert.AreEqual(f.x + f.dir * RivetSim.FLINGER_SCOOP_OUT, r.start.x, 0.01f);
            Assert.AreEqual(f.def.y - RivetSim.FLINGER_SCOOP_UP, r.start.y, 0.01f, "the hand at the top of the arc");
            Assert.Greater(RivetSim.FLINGER_SCOOP_UP, RivetSim.FLINGER_HEAD, "above the head: it is thrown overarm, not out of the chest");
            Assert.AreEqual(RivetSim.FLINGER_RELEASE, f.t, 0.05f, "released on the clip's release frame");
        }

        [Test]
        public void TheThrowCycle_IsWindup_Throw_Reload_OneStoneEach_At3Point65Seconds()
        {
            var sim = Street(); Place(sim, 1100);
            var times = new List<float>(); float t = 0;
            Run(sim, 16, s => { Place(s, 1100); s.health = 5; return default; }, until: s => { t += Dt; if (s.events.Contains(SimEvent.FlingerThrow)) times.Add(t); return false; });
            Assert.GreaterOrEqual(times.Count, 3);
            float cycle = RivetSim.FLINGER_THROW - RivetSim.FLINGER_RELEASE + RivetSim.FLINGER_RELOAD + RivetSim.FLINGER_WINDUP + RivetSim.FLINGER_RELEASE;
            for (int i = 1; i < times.Count; i++) Assert.AreEqual(cycle, times[i] - times[i - 1], 0.06f, "a new stone is loaded, wound up and thrown each cycle");
        }

        [Test]
        public void ABackgroundFlingers_Hand_IsScaledWithItsBody()
        {
            var sim = BgStreet(); var f = sim.flingers[0];
            Assert.AreEqual(f.def.y - RivetSim.FLINGER_SCOOP_UP * RivetSim.FLINGER_BG_SCALE, f.Scoop.y, 0.01f);
        }

        // ---- every Flinger in the background (v0.13.4: Matt approved the Level 29 pilot) ----
        static IEnumerable<int> FlingerLevels() { for (int i = 27; i <= 40; i++) if (Levels.Get(i).flingers.Count > 0) yield return i; }

        [TestCaseSource(nameof(FlingerLevels))]
        public void EveryFlinger_InTheCity_StandsOnAPerchInTheBackground_FarAboveTheLane(int index)
        {
            var sim = Levels.NewSim(index);
            Assert.Greater(sim.flingers.Count, 0);
            foreach (var f in sim.flingers)
            {
                Assert.IsTrue(f.def.Background, $"Level {index + 1}: the Flinger at {f.def.x} is on the street");
                float floor = sim.FloorBelow(f.def.x, 0);
                Assert.GreaterOrEqual(floor - f.def.y, f.def.perch == 2 ? 100 : 240, $"Level {index + 1}: its ledge ({f.def.y}) sits well above the lane ({floor})");
                Assert.GreaterOrEqual(f.def.depth, 3, $"Level {index + 1}: far enough back that nothing in the lane touches it");
                Assert.That(f.def.perch, Is.InRange(0, 2));
            }
        }

        [Test]
        public void ABackgroundFlinger_HoldsItsThrow_WhileHeIsGrabbed()
        {
            var sim = BgStreet(); Place(sim, 1100);
            var s = new RivetSim.Scamper { def = new ScamperDef(1100, 460, 900, 1400), state = RivetSim.ScamperState.Cling };
            sim.scampers.Add(s); sim.clingers.Add(s);
            float t = 0; bool threw = false;
            Run(sim, 6, x => { Place(x, 1100); return default; }, until: x => { if (x.events.Contains(SimEvent.FlingerWindup) || x.events.Contains(SimEvent.FlingerThrow)) threw = true; return false; });
            Assert.IsFalse(threw, "it waits while he is pinned and cannot dodge");
        }

        [Test]
        public void ABackgroundFlinger_HoldsItsThrow_WhileHeIsOverAGap()
        {
            var def = new LevelDef
            {
                name = "BgGap", xMax = 3000,
                polys = new List<Vector2[]>
                {
                    new[] { new Vector2(-300, 1100), new Vector2(-300, -300), new Vector2(-60, -300), new Vector2(-60, 460), new Vector2(1000, 460), new Vector2(1000, 1100) },
                    new[] { new Vector2(1200, 1100), new Vector2(1200, 460), new Vector2(2900, 460), new Vector2(2900, 1100) },
                },
                checkpoints = new List<Vector2> { new(60, 460) }, exit = new Vector2(2700, 460),
            };
            def.flingers.Add(new FlingerDef(1500, 190, 1400, 1600, -1, 0, 7, 0, 800));
            var sim = new RivetSim(def, 0, true, true);
            sim.x = 1100; sim.y = 300; sim.vx = sim.vy = 0; sim.prevY = sim.y;
            Assert.Greater(sim.FloorBelow(1100, 299), 3000, "over the gap");
            bool seen = false;
            for (int i = 0; i < 0.5f / Dt; i++) { sim.Step(Dt, default); if (sim.x > 990 && sim.x < 1210 && sim.flingers[0].sees) seen = true; sim.vy = 0; sim.x = 1100; sim.y = 300; }
            Assert.IsFalse(seen, "nothing to aim at over a pit");
        }
    }
}
