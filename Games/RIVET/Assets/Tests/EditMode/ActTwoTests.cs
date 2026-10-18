using System.Collections.Generic;
using NUnit.Framework;
using Rivet.Sim;
using UnityEngine;

namespace Rivet.Tests
{
    // Act Two, The Devastation (Levels 11-13): the street layouts, the Scampers, tremor debris and the Glide chamber.
    public class ActTwoTests
    {
        const float Dt = RivetSim.STEP;

        static RivetSim Level(int i, int wallet = 0)
        {
            var (magnet, dbl) = Levels.PowersBefore(i);
            return new RivetSim(Levels.Get(i), wallet, magnet, dbl, Levels.GlideBefore(i)) { canBurst = Levels.BurstFrom(i) };
        }

        static void Place(RivetSim sim, float x, float floorY)
        {
            sim.x = x; sim.y = floorY - RivetSim.R - 1; sim.vx = sim.vy = 0; sim.prevY = sim.y;
        }

        // A reactive runner: holds right, jumps at walls, steps and gaps ahead, double jumps at the top of the arc and,
        // once Glide is owned, glides whenever it's falling. Debris and Scampers have their own tests.
        sealed class Runner
        {
            bool doubled;
            public SimInput Step(RivetSim s)
            {
                bool nearExit = s.x > s.level.exit.x - 600 && s.x < s.level.exit.x + 60 && Mathf.Abs(s.y - s.level.exit.y) < 300;
                if (nearExit) return new SimInput { move = 1 };
                var bay = s.level.cubby;
                if (bay != null && s.x > bay.x0 - 120 && Mathf.Abs(s.y + RivetSim.R - bay.floor) < 10) return new SimInput { move = 1 };   // roll into the chamber
                if (s.grounded)
                {
                    doubled = false;
                    float floor = s.y + RivetSim.R;
                    bool gap = s.FloorBelow(s.x + 70, floor - 5) > floor + 40;
                    bool wall = s.FloorBelow(s.x + 60, floor - 300) < floor - 12;
                    if (gap || wall) s.PressJump();
                }
                else if (!doubled && s.canDouble && s.vy > -60) { s.PressJump(); doubled = true; }
                return new SimInput { move = 1, jumpHeld = true, glideHeld = s.canGlide && s.vy > 0 };
            }
        }

        public static string DeathLog = "";
        static RivetSim RunLevel(int i, out int deaths, float seconds = 90, bool glide = true)
        {
            DeathLog = "";
            var sim = Level(i, Levels.Get(i).cubby?.cost ?? 0);
            sim.canGlide &= glide;
            sim.debrisOff = true; sim.scampers.Clear();
            var runner = new Runner();
            for (int k = 0; k < seconds / Dt && !sim.gone && sim.exiting <= 0; k++)
            {
                sim.events.Clear();
                float px = sim.x, py = sim.y;
                sim.Step(Dt, runner.Step(sim));
                if (sim.events.Contains(SimEvent.Die) || sim.events.Contains(SimEvent.AcidDeath)) DeathLog += $" ({px:0},{py:0})";
            }
            deaths = sim.deaths;
            return sim;
        }

        [Test]
        public void Level12_RunsThroughToTheExit()
        {
            var sim = RunLevel(11, out int deaths, glide: false);   // laid out to be done without Glide
            Assert.IsTrue(sim.exiting > 0 || sim.gone, $"reached x={sim.x:0} y={sim.y:0}");
            Assert.AreEqual(0, deaths, "no falls on the way" + DeathLog);
        }

        [Test]
        public void Level13_RunsThroughToTheExit_WithGlide()
        {
            var sim = RunLevel(12, out int deaths);
            Assert.IsTrue(sim.canGlide, "Glide carries over from Level 11");
            Assert.IsTrue(sim.exiting > 0 || sim.gone, $"reached x={sim.x:0} y={sim.y:0}");
            Assert.AreEqual(0, deaths, "no falls on the way" + DeathLog);
        }

        [Test]
        public void Level13_FirstCrevasseNeedsGlide()
        {
            var sim = Level(12); sim.canGlide = false; sim.debrisOff = true; sim.scampers.Clear();
            var runner = new Runner();
            for (int k = 0; k < 8 / Dt && sim.deaths == 0 && sim.x < 1720; k++) sim.Step(Dt, runner.Step(sim));
            Assert.AreEqual(1, sim.deaths, "a 700 px crevasse is beyond a double jump");
        }

        [Test]
        public void Level11_RunsToTheUpgradeChamber_AndGlideUnlocks()
        {
            var sim = RunLevel(10, out int deaths, 60);
            Assert.AreEqual(0, deaths, DeathLog);
            Assert.IsTrue(sim.canGlide, $"bought Glide (stopped at x={sim.x:0} y={sim.y:0})");
            Assert.IsTrue(sim.ExitLocked == false);
        }

        // From the roof, jump left off the top of the slope and glide back over the street to the overpass deck.
        [TestCase(true, TestName = "Level 11: Glide reaches the overpass deck from the roof")]
        [TestCase(false, TestName = "Level 11: without Glide the deck is out of reach")]
        public void Level11_GlideBackToTheDeck(bool glide)
        {
            bool reached = false;
            // every take-off point from the roof down the slope, so no line without Glide gets there
            for (float x0 = 5900; x0 >= 5150 && !reached; x0 -= 50)
            {
                var sim = Level(10, 40); sim.canGlide = glide; sim.debrisOff = true; sim.scampers.Clear();
                Place(sim, x0, sim.FloorBelow(x0, 0));
                bool jumped = false, doubled = false;
                for (int k = 0; k < 8 / Dt; k++)
                {
                    if (!jumped && sim.grounded && k > 30) { sim.PressJump(); jumped = true; }
                    else if (jumped && !doubled && !sim.grounded && sim.vy > -60) { sim.PressJump(); doubled = true; }
                    sim.Step(Dt, new SimInput { move = k > 0 ? -1 : 0, jumpHeld = true, glideHeld = doubled });
                    if (jumped && sim.grounded && sim.y < 200 && sim.x > 3900 && sim.x < 4600) { reached = true; break; }
                    if (jumped && sim.grounded && k > 60 && sim.y > 300) break;
                }
            }
            Assert.AreEqual(glide, reached);
        }

        [Test]
        public void Level11_DeckCantBeReachedFromTheStreet()
        {
            for (float x0 = 3600; x0 <= 4180; x0 += 40)
            {
                var sim = Level(10); sim.debrisOff = true; sim.scampers.Clear();
                Place(sim, x0, 460);
                bool jumped = false, doubled = false;
                for (int k = 0; k < 3 / Dt; k++)
                {
                    if (!jumped && sim.grounded) { sim.PressJump(); jumped = true; }
                    else if (!doubled && !sim.grounded && sim.vy > -60) { sim.PressJump(); doubled = true; }
                    sim.Step(Dt, new SimInput { jumpHeld = true });
                    Assert.Greater(sim.y, 160f, $"from x {x0}");
                }
            }
        }

        [Test]
        public void Level11_ExitNeedsGlide_AndTheChamberSellsIt()
        {
            var def = Levels.Get(10);
            Assert.AreEqual("glide", def.requires);
            Assert.AreEqual("glide", def.cubby.grants);
            Assert.IsTrue(Level(10).ExitLocked);
            Assert.IsFalse(Levels.GlideBefore(10));
            Assert.IsTrue(Levels.GlideBefore(11));
        }

        [Test]
        public void Level11_JumpingAboutInTheChamberStaysInside()
        {
            var sim = Level(10, 40); sim.debrisOff = true; sim.scampers.Clear(); sim.bayOpen = true; sim.canGlide = true;
            Place(sim, 6260, 160);
            for (int k = 0; k < 6 / Dt; k++)
            {
                if (k % 25 == 0) sim.PressJump();
                sim.Step(Dt, new SimInput { move = (k / 90) % 2 == 0 ? 1 : -1, jumpHeld = true, glideHeld = true });
                if (sim.x > 6300) break;
            }
            Assert.AreEqual(0, sim.deaths);
            Assert.Less(sim.x, 6300f);
        }

        // Matt found an orb inside a wrecked van in Level 11: no orb may sit inside terrain or a vehicle.
        [Test]
        public void ActTwo_NoOrbIsInsideTerrainOrAVehicle()
        {
            for (int i = Levels.ActTwoStart; i < Levels.Count; i++)
            {
                var def = Levels.Get(i);
                var solids = new List<Vector2[]>(def.polys);
                foreach (var v in def.vehicles) solids.Add(v.Points);
                foreach (var o in def.cells)
                    foreach (var poly in solids)
                    {
                        Assert.IsFalse(Inside(poly, o), $"Level {i + 1}: orb {o} is inside a solid");
                        for (int k = 0; k < poly.Length; k++)
                            Assert.Greater(DistToSeg(o, poly[k], poly[(k + 1) % poly.Length]), 12f, $"Level {i + 1}: orb {o} is buried in an edge");
                    }
            }
        }

        // Matt: every level has one or two orbs to spare, so a missed one never blocks a purchase. The Glide chamber
        // is Act Two's first level, so it must be paid for from that level's own orbs.
        [Test]
        public void ActTwo_TheGlideChamberLeavesOrbsToSpare()
        {
            var l11 = Levels.Get(10);
            int before = 0;
            foreach (var o in l11.cells) if (!(o.y < 200 && o.x > 3850 && o.x < 4650)) before++;   // the deck's orbs come after Glide
            int spare = before - l11.cubby.cost;
            Assert.That(spare, Is.InRange(1, 2), "one or two to spare");
        }

        static bool Inside(Vector2[] p, Vector2 q)
        {
            bool c = false;
            for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
                if ((p[i].y > q.y) != (p[j].y > q.y) && q.x < (p[j].x - p[i].x) * (q.y - p[i].y) / (p[j].y - p[i].y) + p[i].x) c = !c;
            return c;
        }

        static float DistToSeg(Vector2 q, Vector2 a, Vector2 b)
        {
            var d = b - a; float t = Mathf.Clamp01(Vector2.Dot(q - a, d) / Mathf.Max(1e-4f, d.sqrMagnitude));
            return Vector2.Distance(q, a + d * t);
        }

        [Test]
        public void ActTwo_EveryOrbCanBeCollected()
        {
            for (int i = Levels.ActTwoStart; i < Levels.Count; i++)
            {
                var def = Levels.Get(i);
                Assert.LessOrEqual(def.cells.Count, 20, $"Level {i + 1}: at most 20 orbs");
                var run = RunLevel(i, out _);   // orbs on the way (some hang over the toxic lake, for gliding through)
                for (int o = 0; o < def.cells.Count; o++)
                    Assert.IsTrue(run.orbs[o].got || OrbReachable(i, o), $"Level {i + 1} orb {o} at {def.cells[o]}" + DeathLog);
            }
        }

        // Stand on any surface within 320 px to either side and jump (single or double, standing or running at it,
        // gliding if owned). Collected if any try picks it up alive.
        static bool OrbReachable(int i, int orb)
        {
            var target = Levels.Get(i).cells[orb];
            for (float dx = -320; dx <= 320; dx += 40)
                foreach (int dir in new[] { 1, -1, 0 })
                    foreach (bool dbl in new[] { false, true })
                    {
                        var sim = Level(i); sim.canGlide = sim.canGlide || i == 10 && target.y < 200 && target.x < 4700;
                        sim.debrisOff = true; sim.scampers.Clear();
                        float x0 = target.x + dx, floor = sim.FloorBelow(x0, target.y - 40);
                        if (floor > 700) continue;
                        Place(sim, x0 - dir * 120, sim.FloorBelow(x0 - dir * 120, target.y - 40));
                        if (sim.y > 700) continue;
                        bool jumped = false, doubled = false;
                        for (int k = 0; k < 3 / Dt; k++)
                        {
                            if (!jumped && sim.grounded && (dir == 0 || (sim.x - x0) * dir >= 0)) { sim.PressJump(); jumped = true; }
                            else if (dbl && jumped && !doubled && !sim.grounded && sim.vy > -60) { sim.PressJump(); doubled = true; }
                            sim.Step(Dt, new SimInput { move = jumped && Mathf.Abs(sim.x - target.x) < 8 ? 0 : (int)Mathf.Sign(target.x - sim.x), jumpHeld = true, glideHeld = sim.canGlide && sim.vy > 0 });
                            if (sim.orbs[orb].got) return sim.deaths == 0;
                            if (sim.deaths > 0) break;
                        }
                    }
            return false;
        }

        // ---------------- Scampers ----------------

        static RivetSim ScamperYard(int n, float stripX0 = 100, float stripX1 = 900)
        {
            var def = new LevelDef
            {
                name = "Yard", xMax = 3000,
                polys = new List<Vector2[]> { new[] { new Vector2(-300, 1100), new Vector2(-300, -300), new Vector2(-60, -300), new Vector2(-60, 460), new Vector2(2900, 460), new Vector2(2900, 1100) } },
                checkpoints = new List<Vector2> { new(60, 460) }, exit = new Vector2(2700, 460),
            };
            for (int k = 0; k < n; k++) def.scampers.Add(new ScamperDef(stripX0 + 300 + k * 60, 460, stripX0, stripX1));
            return new RivetSim(def, 0, true, true);
        }

        [Test]
        public void Scamper_SensesRivet_RunsAtHim_AndGrabsOn()
        {
            var sim = ScamperYard(1);
            Place(sim, 250, 460);
            bool sensed = false;
            for (int k = 0; k < 6 / Dt && sim.Clinging == 0; k++)
            {
                sim.Step(Dt, new SimInput());
                sensed |= sim.scampers[0].state == RivetSim.ScamperState.Chase;
            }
            Assert.IsTrue(sensed);
            Assert.AreEqual(1, sim.Clinging);
            Assert.AreEqual(0, sim.deaths);
            Assert.IsFalse(sim.CanJumpFree, "one on him: no jumping");
            Assert.AreEqual(1f, sim.ScamperSpeedMul, "but he still rolls at full speed");
        }

        [Test]
        public void Scamper_JumpingDoesntShakeThemOff_TheStaticBurstFlingsThePile()
        {
            var sim = ScamperYard(2); sim.canBurst = true;
            Place(sim, 250, 460);
            for (int k = 0; k < 8 / Dt && sim.Clinging < 2 && sim.deaths == 0; k++) sim.Step(Dt, new SimInput());
            Assert.AreEqual(2, sim.Clinging);
            sim.PressJump(); sim.Step(Dt, new SimInput { jumpHeld = true });
            for (int k = 0; k < 0.3f / Dt; k++) sim.Step(Dt, new SimInput { jumpHeld = true });
            sim.PressJump(); sim.Step(Dt, new SimInput { jumpHeld = true });
            Assert.AreEqual(2, sim.Clinging, "jumps don't shift them (Matt: only the Static Burst frees him)");
            var pile = new List<RivetSim.Scamper>(sim.clingers);
            sim.PressBurst(); sim.Step(Dt, new SimInput());
            Assert.AreEqual(0, sim.Clinging, "the burst flings the whole pile");
            foreach (var s in pile) Assert.AreEqual(RivetSim.ScamperState.Thrown, s.state);
            Assert.Less(pile[0].vx * pile[1].vx, 0f, "flung both ways");
            for (int k = 0; k < 3 / Dt && pile.Exists(s => s.state == RivetSim.ScamperState.Thrown); k++) sim.Step(Dt, new SimInput());
            foreach (var s in pile) Assert.AreEqual(RivetSim.ScamperState.Destroyed, s.state, "minor enemies die to one hit: they break up where they land");
            Assert.AreEqual(0, sim.deaths);
        }

        [Test]
        public void ActTwo_RivetHasStaticBurst()
        {
            for (int i = Levels.ActTwoStart; i < Levels.Count; i++) Assert.IsTrue(Level(i).canBurst, $"Level {i + 1}");
            Assert.IsFalse(Levels.BurstFrom(Levels.ActTwoStart - 1), "not in Act 1");
        }

        [Test]
        public void Scamper_ThreeOnThePileLeaveRivetStuck()
        {
            var sim = ScamperYard(3);
            Place(sim, 250, 460);
            for (int k = 0; k < 10 / Dt && sim.Clinging < 3; k++) sim.Step(Dt, new SimInput());
            Assert.AreEqual(3, sim.Clinging);
            Assert.IsTrue(sim.Stuck);
            float x0 = sim.x;
            for (int k = 0; k < 2 / Dt; k++) { if (k % 30 == 0) sim.PressJump(); sim.Step(Dt, new SimInput { move = 1, jumpHeld = true }); }
            Assert.AreEqual(x0, sim.x, 0.5f, "he can't roll");
            Assert.IsTrue(sim.grounded, "or jump");
            Assert.AreEqual(0, sim.deaths, "stuck, not killed");
        }

        // Matt's rules: one on him, no jump but full speed; two, no jump and half speed.
        [TestCase(1, 1f)]
        [TestCase(2, 0.5f)]
        public void Scamper_PileSlowsRolling(int n, float speed)
        {
            var sim = ScamperYard(n);
            Place(sim, 250, 460);
            for (int k = 0; k < 10 / Dt && sim.Clinging < n; k++) sim.Step(Dt, new SimInput());
            Assert.AreEqual(n, sim.Clinging);
            float top = 0;
            for (int k = 0; k < 2.5f / Dt; k++)
            {
                if (k % 30 == 0) sim.PressJump();
                sim.Step(Dt, new SimInput { move = 1, jumpHeld = true });
                top = Mathf.Max(top, Mathf.Abs(sim.vx));
                Assert.IsTrue(sim.grounded || sim.vy >= 0, "no jump gets him up");
            }
            Assert.That(top, Is.InRange(RivetSim.MAXV * speed * 0.9f, RivetSim.MAXV_HELD * speed + 5), "rolling speed");
        }

        // Review fix 1: after a respawn the Scampers don't notice him for a moment, and his burst is ready.
        [Test]
        public void Scamper_RespawnGrace_AndBurstReady()
        {
            var sim = Level(11);
            sim.debrisOff = true;
            sim.cp = sim.checkpoints[3]; sim.burstCool = 1.5f;
            sim.Restart();
            Assert.AreEqual(0, sim.burstCool);
            for (int k = 0; k < (RivetSim.SCAMPER_GRACE - 0.1f) / Dt; k++)
            {
                sim.Step(Dt, new SimInput());
                foreach (var s in sim.scampers) Assert.IsFalse(s.Alert, "nobody comes for him during the grace");
            }
            foreach (var s in sim.scampers)
                if (s.def.x0 > 4500 && s.def.x0 < 5000) Assert.Greater(s.def.x0 - sim.cp.pos.x, 150f, "the pack of three stands back from the checkpoint");
        }

        [Test]
        public void Tremor_FirstOneStartsWhereTheLevelSays()
        {
            var sim = Level(11); sim.scampers.Clear();
            for (int k = 0; k < 10 / Dt; k++) { sim.Step(Dt, new SimInput()); Assert.IsFalse(sim.Tremor, "none before the van roof"); sim.x = 600; }
            sim.x = sim.level.tremorFromX + 10; sim.y = 190;
            sim.Step(Dt, new SimInput());
            Assert.IsTrue(sim.Tremor, "one starts as he gets there");
        }

        [Test]
        public void Scamper_LandingOnOneKnocksItFlat_AndBouncesRivet()
        {
            var sim = ScamperYard(1, 100, 1200);
            var s = sim.scampers[0];
            sim.Step(Dt, new SimInput());
            sim.x = s.x; sim.y = s.y - RivetSim.SCAMPER_H - RivetSim.R - 30; sim.prevY = sim.y - 5; sim.vy = 300;
            for (int k = 0; k < 0.3f / Dt && s.state != RivetSim.ScamperState.Down; k++) { sim.x = s.x; sim.Step(Dt, new SimInput()); }
            Assert.AreEqual(RivetSim.ScamperState.Down, s.state);
            Assert.Less(sim.vy, 0f, "bounced up");
            Assert.AreEqual(0, sim.Clinging);
        }

        [Test]
        public void Scamper_ASingleJumpClearsOne()
        {
            float rise = RivetSim.JUMP * RivetSim.JUMP / (2 * RivetSim.G);
            Assert.Greater(rise, RivetSim.SCAMPER_H + 10, "Matt's rule: the smaller robots take a single jump");
        }

        [Test]
        public void Scamper_ShieldStopsTheGrab_AndBurstClearsThePile()
        {
            var sim = ScamperYard(1); sim.canShield = true; sim.canBurst = true; sim.spawnGrace = 0;
            Place(sim, 250, 460);
            bool blocked = false;
            for (int k = 0; k < 6 / Dt && !blocked && sim.Clinging == 0; k++)
            {
                sim.events.Clear();
                sim.Step(Dt, new SimInput { shieldHeld = true });
                blocked = sim.events.Contains(SimEvent.ShieldBlock);
                if (!sim.ShieldOn && !blocked) { sim.Step(Dt, new SimInput()); }   // re-arm after the 2 s
            }
            Assert.IsTrue(blocked, "shielded: it bounces off");
            Assert.AreEqual(0, sim.Clinging);
            for (int k = 0; k < 8 / Dt && sim.Clinging == 0; k++) sim.Step(Dt, new SimInput());
            Assert.AreEqual(1, sim.Clinging);
            sim.PressBurst(); sim.Step(Dt, new SimInput());
            Assert.AreEqual(0, sim.Clinging, "the burst blows it off");
        }

        [Test]
        public void Scamper_FlungIntoACrack_IsGone()
        {
            var sim = Level(11);
            var s = sim.scampers[0];
            s.state = RivetSim.ScamperState.Thrown; s.x = 1380; s.y = 440; s.vx = 0; s.vy = 0;
            for (int k = 0; k < 2 / Dt; k++) sim.Step(Dt, new SimInput());
            Assert.AreEqual(RivetSim.ScamperState.Gone, s.state);
        }

        [Test]
        public void ActTwo_ScampersStartOnFlatStreet()
        {
            for (int i = Levels.ActTwoStart; i < Levels.Count; i++)
            {
                var sim = Level(i);
                foreach (var s in sim.scampers)
                    foreach (float x in new[] { s.def.x0, s.def.x1, s.def.x })
                        Assert.AreEqual(s.def.y, sim.FloorBelow(x, s.def.y - 60), 0.5f, $"Level {i + 1}: scamper strip {s.def.x0}-{s.def.x1} at x {x}");
            }
        }

        // ---------------- tremors and debris ----------------

        [Test]
        public void Tremor_DebrisFallsAroundRivet_AndKillsIfHeStandsUnderIt()
        {
            var sim = Level(11); sim.scampers.Clear();
            Place(sim, 3700, 460);
            int loose = 0;
            for (int k = 0; k < 14 / Dt && sim.hurts == 0; k++)
            {
                sim.events.Clear(); sim.Step(Dt, new SimInput());
                loose += sim.events.FindAll(e => e == SimEvent.DebrisLoose).Count;
                sim.x = 3700; sim.vx = 0;   // he just stands there
            }
            Assert.Greater(loose, 0, "a tremor shakes chunks loose");
            Assert.AreEqual(1, sim.hurts, "standing still under the ruins through a tremor gets him hit");
        }

        [Test]
        public void Tremor_EachChunkHangsAsAWarningBeforeItFalls()
        {
            var sim = Level(11); sim.scampers.Clear();
            Place(sim, 3700, 460);
            for (int k = 0; k < 14 / Dt && sim.chunks.Count == 0; k++) { sim.Step(Dt, new SimInput()); sim.x = 3700; }
            var c = sim.chunks[0];
            float y0 = c.y;
            for (int k = 0; k < (RivetSim.DEBRIS_WARN - 0.05f) / Dt; k++) { sim.Step(Dt, new SimInput()); sim.x = 3700; }
            Assert.AreEqual(y0, c.y, "still hanging");
            Assert.Less(c.y + RivetSim.DEBRIS_R * 2, sim.ViewTop, "it comes loose out of sight, above the top of the view (Matt: never hanging in mid-air)");
            Assert.AreEqual(460f, c.floor, 1f, "and its shadow is on the street where it will land");
        }

        [Test]
        public void Tremor_UnderTheOverpassDeck_DebrisBreaksOffItsUnderside()
        {
            var sim = Level(10); sim.scampers.Clear();
            Place(sim, 4250, 460);
            int under = 0;
            for (int k = 0; k < 14 / Dt; k++)
            {
                sim.Step(Dt, new SimInput()); sim.x = 4250; sim.vx = 0; sim.vy = 0; sim.y = 460 - RivetSim.R - 1; sim.health = 3;   // he stays put under the deck
                foreach (var c in sim.chunks)
                    if (c.x > 3920 && c.x < 4580 && c.warn > RivetSim.DEBRIS_WARN - Dt * 1.5f)
                    {
                        under++;
                        Assert.Greater(c.y, 195f, "below the deck, not on top of it");
                        Assert.AreEqual(460f, c.floor, 1f, "falls to the street under the deck");
                    }
            }
            Assert.Greater(under, 0, "chunks fall under the deck");
        }

        [Test]
        public void Tremor_IsDeterministic()
        {
            float Run()
            {
                var sim = Level(11); sim.scampers.Clear(); Place(sim, 3500, 460);
                float sum = 0;
                for (int k = 0; k < 14 / Dt; k++) { sim.Step(Dt, new SimInput { move = k % 400 < 200 ? 1 : -1 }); foreach (var c in sim.chunks) sum += c.x; }
                return sum;
            }
            Assert.AreEqual(Run(), Run());
        }

        [Test]
        public void ActTwo_LevelsSurviveTheEditorRoundTrip()
        {
            for (int i = Levels.ActTwoStart; i < Levels.Count; i++)
            {
                var a = Levels.Get(i);
                var b = LevelDoc.FromJson(LevelDoc.FromLevel(a).ToJson()).ToLevel();
                Assert.AreEqual(a.scampers.Count, b.scampers.Count);
                Assert.AreEqual(a.vehicles.Count, b.vehicles.Count);
                Assert.AreEqual(a.debris.Count, b.debris.Count);
                Assert.AreEqual(a.fires.Count, b.fires.Count);
                Assert.AreEqual(a.tremorPeriod, b.tremorPeriod);
                Assert.AreEqual(a.backdrop, b.backdrop);
                Assert.AreEqual(a.vehicles[1].flip, b.vehicles[1].flip);
            }
        }
    }
}
