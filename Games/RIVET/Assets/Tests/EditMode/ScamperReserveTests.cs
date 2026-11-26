using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Rivet.Sim;
using UnityEngine;

namespace Rivet.Tests
{
    // Reinforcements (Matt, 2026-11-25): a pack's reserves drop in one after another while Rivet lingers in its strip, warned by a shadow, never in his
    // face; a Static Burst frees him and nothing can grab him for 0.6 s; a heap drains for at most five; and a bursting bot still finishes every city level
    // with the full packs and Flingers on.
    public class ScamperReserveTests
    {
        const float Dt = RivetSim.STEP;

        static RivetSim Street(int standing = 2, int reserves = 3)
        {
            var def = new LevelDef
            {
                name = "ReserveStreet", xMax = 3000,
                polys = new List<Vector2[]> { new[] { new Vector2(-300, 1100), new Vector2(-300, -300), new Vector2(-60, -300), new Vector2(-60, 460), new Vector2(2900, 460), new Vector2(2900, 1100) } },
                checkpoints = new List<Vector2> { new(60, 460) }, exit = new Vector2(2700, 460),
            };
            for (int i = 0; i < standing; i++) def.scampers.Add(new ScamperDef(1000 + i * 60, 460, 900, 1400, i * 0.37f));
            for (int i = 0; i < reserves; i++) def.scampers.Add(new ScamperDef(1000 + i * 60, 460, 900, 1400, i, 0, true));
            return new RivetSim(def, 0, true, true) { canBurst = true, canShield = true };
        }

        static void Place(RivetSim sim, float x) { sim.x = x; sim.y = 460 - RivetSim.R - 1; sim.vx = sim.vy = 0; sim.prevY = sim.y; sim.grounded = true; }

        [Test]
        public void Reserves_StayHidden_UntilRivetLingersInTheStrip()
        {
            var sim = Street(0, 3);
            Place(sim, 200);
            for (int i = 0; i < 6 / Dt; i++) { sim.events.Clear(); sim.Step(Dt, default); Place(sim, 200); }
            Assert.IsTrue(sim.scampers.All(s => s.state == RivetSim.ScamperState.Lurk && !s.warn), "nobody comes while he is far from the strip");
            Place(sim, 1150); float t = 0, tWarn = -1, tDrop = -1; var landed = new List<float>();
            for (int i = 0; i < 12 / Dt; i++, t += Dt)
            {
                sim.events.Clear(); sim.Step(Dt, default); Place(sim, 1150);
                if (tWarn < 0 && sim.events.Contains(SimEvent.ScamperWarn)) tWarn = t;
                if (tDrop < 0 && sim.events.Contains(SimEvent.ScamperDrop)) tDrop = t;
                foreach (var s in sim.scampers) if (s.state == RivetSim.ScamperState.Drop && !landed.Contains(s.x)) landed.Add(s.x);
            }
            Assert.That(tWarn, Is.InRange(RivetSim.RESERVE_FIRST - 0.1f, RivetSim.RESERVE_FIRST + 0.2f), "the first warning after the first stretch of lingering");
            Assert.That(tDrop - tWarn, Is.EqualTo(RivetSim.RESERVE_WARN).Within(0.05f), "the shadow shows before it drops");
            Assert.IsTrue(sim.scampers.All(s => s.state != RivetSim.ScamperState.Lurk), "all three came while he stayed");
            Assert.IsTrue(landed.All(x => Mathf.Abs(x - 1150) >= RivetSim.RESERVE_MIN_DIST - 30), "never in his face");
        }

        [Test]
        public void ReservesDoNotDrop_IfHeLeavesTheStrip_AndLookoutAlarmsDoNotWakeThem()
        {
            var sim = Street(0, 2);
            Place(sim, 1150);
            for (int i = 0; i < 1.5f / Dt; i++) { sim.Step(Dt, default); Place(sim, 1150); }
            Place(sim, 100);
            for (int i = 0; i < 8 / Dt; i++) { sim.Step(Dt, default); Place(sim, 100); }
            Assert.IsTrue(sim.scampers.All(s => s.state == RivetSim.ScamperState.Lurk), "the lingering count decays once he leaves");
        }

        [Test]
        public void AfterAStaticBurst_NothingCanGrabHimFor_ASecondHalf()
        {
            var sim = Street(3, 0);
            foreach (var s in sim.scampers) { s.state = RivetSim.ScamperState.Chase; s.x = 1150; s.y = 460; }
            Place(sim, 1150);
            sim.PressBurst(); sim.Step(Dt, default);
            Assert.AreEqual(0, sim.Clinging, "the burst clears whatever was on him");
            foreach (var s in sim.scampers) { s.state = RivetSim.ScamperState.Chase; s.x = 1150; s.y = 460; }
            void Hold() { Place(sim, 1150); foreach (var s in sim.scampers) if (s.state != RivetSim.ScamperState.Cling) { s.state = RivetSim.ScamperState.Chase; s.x = 1150; s.y = 460; } }
            for (int i = 0; i < 0.4f / Dt; i++) { sim.Step(Dt, default); Hold(); }
            Assert.AreEqual(0, sim.Clinging, "still free inside the grace");
            for (int i = 0; i < 1f / Dt; i++) { sim.Step(Dt, default); Hold(); }
            Assert.Greater(sim.Clinging, 0, "after the grace they grab on again");
        }

        [Test]
        public void ABigHeap_DrainsNoFasterThanFive()
        {
            Assert.AreEqual(5, RivetSim.SCAMPER_DRAIN_MAX);
            var sim = Street(0, 0);
            sim.health = 5f; Place(sim, 1150);
            for (int i = 0; i < 8; i++) { var s = new RivetSim.Scamper { def = new ScamperDef(1150, 460, 900, 1400), state = RivetSim.ScamperState.Cling }; sim.scampers.Add(s); sim.clingers.Add(s); }
            float h0 = sim.health;
            for (int i = 0; i < 2 / Dt; i++) { sim.Step(Dt, default); }
            float lost = h0 - sim.health;
            Assert.That(lost, Is.EqualTo(RivetSim.SCAMPER_DRAIN * 5 * 2).Within(0.1f), "eight on him drain like five");
        }

        // ---- the bursting bot: holds right, jumps gaps and walls, bursts when pinned or grabbed, rolls on; every city level with the full packs ----
        static (bool finished, float health, float time) BurstBot(int index)
        {
            var sim = Levels.NewSim(index);
            sim.debrisOff = true;
            if (index == Levels.MegaLoaderLevel) sim.loaders.Clear();   // the Mega Loader fight has its own tests (MegaLoaderTests)
            float burstWait = 0;
            for (int k = 0; k < 240 / Dt && !sim.gone && sim.exiting <= 0 && !sim.defeated; k++)
            {
                sim.events.Clear();
                burstWait = Mathf.Max(0, burstWait - Dt);
                var inp = new SimInput { move = sim.Stuck ? 0 : 1, jumpHeld = true };
                if (sim.Clinging >= 1 && sim.burstCool <= 0 && burstWait <= 0) { sim.PressBurst(); burstWait = 0.3f; }
                else if (sim.grounded && sim.CanJumpFree)
                {
                    float floor = sim.y + RivetSim.R;
                    bool gap = sim.FloorBelow(sim.x + 70, floor - 5) > floor + 40;
                    bool wall = sim.FloorBelow(sim.x + 60, floor - 300) < floor - 12;
                    bool flinger = false;
                    foreach (var f in sim.flingers) if (!f.destroyed && !f.def.Background && sim.x < f.x - RivetSim.FLINGER_HW - 20 && f.x - sim.x < RivetSim.FLINGER_HW + 130) flinger = true;
                    // a pack ahead on the strip: burst as the first reach it (they are in front, within 100 px)
                    foreach (var s in sim.scampers) if (s.Active && s.def.kind != ScamperDef.Lookout && Mathf.Abs(s.x - sim.x) < 95 && sim.burstCool <= 0 && burstWait <= 0) { sim.PressBurst(); burstWait = 0.3f; break; }
                    bool nearExit = sim.x > sim.level.exit.x - 250 && sim.x < sim.level.exit.x + 100;   // no hopping over the exit pad
                    if (!nearExit && (gap || wall || flinger)) sim.PressJump();
                }
                sim.Step(Dt, inp);
            }
            return (sim.exiting > 0 || sim.gone, sim.health, sim.runTime);
        }

        [TestCaseSource(nameof(Levels28to41))]
        public void ABurstingBot_FinishesTheLevel_WithTheFullPacksAndFlingers(int index)
        {
            if (index == Levels.BurningBlocksLevel) Assert.Ignore("the Burning Blocks needs Glide over its long gaps");
            var r = BurstBot(index);
            Assert.IsTrue(r.finished, $"Level {index + 1}: the bot did not finish (health {r.health:0.0})");
            Assert.Greater(r.health, 0, $"Level {index + 1}");
        }

        static readonly int[] Levels28to41 = { 27, 28, 29, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 40 };
    }
}
