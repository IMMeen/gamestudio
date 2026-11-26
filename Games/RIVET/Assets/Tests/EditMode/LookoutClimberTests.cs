using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Rivet.Sim;
using UnityEngine;

namespace Rivet.Tests
{
    // The Lookout (laser sight, calls the pack) and the Climber (grapples up to ledges), approved 2026-11-09.
    // Test street: flat at y 460, a Lookout at 1500, a pack of two Scampers on the strip 400-900.
    public class LookoutClimberTests
    {
        const float Dt = RivetSim.STEP;

        static RivetSim Street(params ScamperDef[] extra) => StreetWith(null, extra);

        static RivetSim StreetWith(List<Vector2[]> walls, params ScamperDef[] extra)
        {
            var def = new LevelDef
            {
                name = "LookoutStreet", xMax = 3000,
                polys = new List<Vector2[]> { new[] { new Vector2(-300, 1100), new Vector2(-300, -300), new Vector2(-60, -300), new Vector2(-60, 460), new Vector2(2900, 460), new Vector2(2900, 1100) } },
                checkpoints = new List<Vector2> { new(60, 460) }, exit = new Vector2(2700, 460),
            };
            if (walls != null) def.polys.AddRange(walls);
            def.scampers.AddRange(extra);
            return new RivetSim(def, 0, true, true) { canBurst = true, canShield = true };
        }

        static void Place(RivetSim sim, float x) { sim.x = x; sim.y = 460 - RivetSim.R - 1; sim.vx = sim.vy = 0; sim.prevY = sim.y; sim.grounded = true; }

        static void Run(RivetSim sim, float seconds, System.Func<RivetSim, bool> until = null)
        {
            for (int i = 0; i < Mathf.RoundToInt(seconds / Dt); i++)
            {
                sim.events.Clear(); sim.Step(Dt, default);
                if (until != null && until(sim)) return;
            }
        }

        static ScamperDef Lookout(float x) => new(x, 460, x, x, 0, ScamperDef.Lookout);

        [Test]
        public void TheLookout_StandsStill_LightsItsLaser_AndSoundsTheAlarmAfterTheLock()
        {
            var sim = Street(Lookout(1500)); Place(sim, 1100);
            var lk = sim.scampers[0];
            bool lockEv = false, alarmEv = false; float tLock = -1, tAlarm = -1, t = 0;
            for (int i = 0; i < 6 * 120; i++, t += Dt)
            {
                sim.events.Clear(); sim.Step(Dt, default);
                if (sim.events.Contains(SimEvent.LookoutLock) && !lockEv) { lockEv = true; tLock = t; }
                if (sim.events.Contains(SimEvent.LookoutAlarm) && !alarmEv) { alarmEv = true; tAlarm = t; }
                Assert.AreEqual(1500, lk.x, 0.01f, "the Lookout never moves");
            }
            Assert.IsTrue(lockEv && alarmEv, "laser then alarm");
            Assert.That(tAlarm - tLock, Is.EqualTo(RivetSim.LOOKOUT_LOCK).Within(0.05f));
            Assert.IsTrue(lk.laser);
        }

        [Test]
        public void TheLaser_DoesNotLight_OutOfSight_AndDoesNoDamage()
        {
            var sim = Street(Lookout(1500)); Place(sim, 300);
            Run(sim, 3);
            Assert.IsFalse(sim.scampers[0].laser);
            Place(sim, 1200); float hp = sim.health;
            Run(sim, 5);
            Assert.IsTrue(sim.scampers[0].laser);
            Assert.AreEqual(hp, sim.health, 1e-4f, "a laser sight never hurts");
            Assert.AreEqual(0, sim.Clinging, "and a Lookout never grabs");
        }

        [Test]
        public void TheAlarm_CallsThePack_EvenFarOutsideTheirOwnSenses()
        {
            // the pack's strip is 700 px behind the Lookout, beyond a Scamper's 380 px sense range
            var sim = Street(Lookout(1500), new ScamperDef(500, 460, 400, 900), new ScamperDef(800, 460, 400, 900, 0.37f));
            Place(sim, 1250);
            Run(sim, 0.5f);
            Assert.AreEqual(RivetSim.ScamperState.Wander, sim.scampers[1].state, "not yet called");
            Run(sim, 2.5f, s => s.scampers[1].state == RivetSim.ScamperState.Sense);
            Assert.IsTrue(sim.scampers[1].state is RivetSim.ScamperState.Sense or RivetSim.ScamperState.Chase, "the alarm calls them");
            Assert.IsTrue(sim.scampers[2].state is RivetSim.ScamperState.Sense or RivetSim.ScamperState.Chase);
            Assert.IsTrue(sim.scampers[1].called > 0 || sim.scampers[1].state == RivetSim.ScamperState.Chase);
        }

        // A wall between the Lookout (x 1500) and Rivet (x 1100), at x 1300-1340; with a window opening in it (the Underground's wall openings)
        static List<Vector2[]> Wall(bool opening)
        {
            var w = new List<Vector2[]>();
            if (!opening) { w.Add(new[] { new Vector2(1300, 460), new Vector2(1300, 100), new Vector2(1340, 100), new Vector2(1340, 460) }); return w; }
            w.Add(new[] { new Vector2(1300, 380), new Vector2(1300, -300), new Vector2(1340, -300), new Vector2(1340, 380) });   // above the opening
            w.Add(new[] { new Vector2(1300, 460), new Vector2(1300, 440), new Vector2(1340, 440), new Vector2(1340, 460) });   // the low sill
            return w;
        }

        [Test]
        public void ASolidWall_BlocksTheLaser_AndTheAlarm()
        {
            var sim = StreetWith(Wall(false), Lookout(1500), new ScamperDef(500, 460, 400, 900));
            Place(sim, 1100);
            Run(sim, 5);
            Assert.IsFalse(sim.scampers[0].laser, "no laser through a wall");
            Assert.AreEqual(RivetSim.ScamperState.Wander, sim.scampers[1].state, "and no alarm: the pack is not called");
        }

        [Test]
        public void AnOpeningInTheWall_LetsTheLaserThrough()
        {
            var sim = StreetWith(Wall(true), Lookout(1500));
            Place(sim, 1100);
            Run(sim, 3);
            Assert.IsTrue(sim.scampers[0].laser, "the laser passes through the window opening");
        }

        [Test]
        public void TremorDebris_HitsTheTopOfALookout()
        {
            var sim = Street(Lookout(1500)); var lk = sim.scampers[0];
            Assert.AreEqual(RivetSim.LOOKOUT_H, lk.H, 1e-4f);
            // a chunk coming down on its head (78 px up) must count as touching it
            float chunkY = lk.y - RivetSim.LOOKOUT_H + 2;
            Assert.IsTrue(chunkY + RivetSim.DEBRIS_R > lk.y - lk.H && chunkY < lk.y);
            Assert.IsFalse(chunkY + RivetSim.DEBRIS_R > lk.y - RivetSim.SCAMPER_H, "the old 50 px height would have missed it");
        }

        [Test]
        public void ABurst_DestroysTheLookout()
        {
            var sim = Street(Lookout(1500)); Place(sim, 1450);
            sim.PressBurst(); sim.Step(Dt, default);
            Run(sim, 0.5f);
            Assert.AreEqual(RivetSim.ScamperState.Destroyed, sim.scampers[0].state);
        }

        [Test]
        public void ASlamFromAbove_DestroysTheLookout_AndItIsTallerThanAScamper()
        {
            Assert.Greater(RivetSim.LOOKOUT_H, RivetSim.SCAMPER_H * 1.4f);
            var sim = Street(Lookout(1500)); Place(sim, 1500);
            sim.y = 460 - RivetSim.LOOKOUT_H - 120; sim.vy = 300; sim.grounded = false; sim.prevY = sim.y;
            sim.canSlam = true;
            sim.PressSlam();
            for (int i = 0; i < 240 && sim.scampers[0].state != RivetSim.ScamperState.Destroyed; i++) { sim.events.Clear(); sim.Step(Dt, default); }
            Assert.AreEqual(RivetSim.ScamperState.Destroyed, sim.scampers[0].state);
        }

        [Test]
        public void TheClimber_LeapsToALedge_ThatAScamperCannotReach()
        {
            // a ledge 190 px above the street, Rivet on it, the creature on the strip below
            var def = new LevelDef
            {
                name = "ClimbStreet", xMax = 3000,
                polys = new List<Vector2[]> { new[] { new Vector2(-300, 1100), new Vector2(-300, -300), new Vector2(-60, -300), new Vector2(-60, 460), new Vector2(2900, 460), new Vector2(2900, 1100) },
                                              new[] { new Vector2(1000, 270), new Vector2(1300, 270), new Vector2(1300, 300), new Vector2(1000, 300) } },
                checkpoints = new List<Vector2> { new(60, 460) }, exit = new Vector2(2700, 460),
            };
            RivetSim Mk(int kind)
            {
                var d = new LevelDef { name = def.name, xMax = def.xMax, polys = def.polys, checkpoints = def.checkpoints, exit = def.exit };
                d.scampers.Add(new ScamperDef(1100, 460, 900, 1400, 0, kind));
                var s = new RivetSim(d, 0, true, true);
                s.x = 1100; s.y = 270 - RivetSim.R - 1; s.vx = s.vy = 0; s.prevY = s.y; s.grounded = true;
                return s;
            }
            bool Leapt(RivetSim s) { for (int i = 0; i < 5 * 120; i++) { s.events.Clear(); s.Step(Dt, default); if (s.scampers[0].state == RivetSim.ScamperState.Leap || s.Clinging > 0) return true; } return false; }
            Assert.IsFalse(Leapt(Mk(0)), "a plain Scamper cannot leap that high");
            var c = Mk(ScamperDef.Climber);
            Assert.IsTrue(Leapt(c), "a Climber grapples up");
        }

        [Test]
        public void TheDocRoundTrip_KeepsTheKind()
        {
            var def = new LevelDef { name = "k", xMax = 1000 };
            def.scampers.Add(new ScamperDef(100, 460, 100, 100, 0, ScamperDef.Lookout)); def.scampers.Add(new ScamperDef(300, 460, 200, 400, 0, ScamperDef.Climber));
            var back = LevelDoc.FromJson(LevelDoc.FromLevel(def).ToJson()).ToLevel();
            Assert.AreEqual(ScamperDef.Lookout, back.scampers[0].kind); Assert.AreEqual(ScamperDef.Climber, back.scampers[1].kind);
        }
    }
}
