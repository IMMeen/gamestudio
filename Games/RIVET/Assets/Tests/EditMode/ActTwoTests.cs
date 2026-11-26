using System.Collections.Generic;
using NUnit.Framework;
using Rivet.Sim;
using UnityEngine;

namespace Rivet.Tests
{
    // Act Two, The Devastation (Levels 12-14): the street layouts, the Scampers, tremor debris and the Glide chamber.
    public class ActTwoTests
    {
        const float Dt = RivetSim.STEP;

        static RivetSim Level(int i, int wallet = 0)
        => Levels.NewSim(i, wallet);

        static void Place(RivetSim sim, float x, float floorY)
        {
            sim.x = x; sim.y = floorY - RivetSim.R - 1; sim.vx = sim.vy = 0; sim.prevY = sim.y;
        }

        // A reactive runner: holds right, jumps at walls, steps and gaps ahead, double jumps at the top of the arc and,
        // once Glide is owned, glides whenever it's falling. Debris and Scampers have their own tests.
        sealed class Runner
        {
            bool doubled;
            readonly float gapDepth;
            public Runner(float gapDepth = 40) { this.gapDepth = gapDepth; }   // a step down this far counts as a gap to jump (200: only pits and cracks, not a hop off a wreck)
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
                    bool gap = s.FloorBelow(s.x + 70, floor - 5) > floor + gapDepth;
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
            sim.debrisOff = true; sim.scampers.Clear(); sim.flingers.Clear();   // the Flinger has its own tests (FlingerTests)
            var runner = new Runner(i == Levels.CityStart ? 200 : 40);   // the Fallen Overpass has 150 px wrecks (v0.13.3): the bot must not hop off every roof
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
        public void Level13_RunsThroughToTheExit()
        {
            var sim = RunLevel(Levels.CityStart + 1, out int deaths, glide: false);   // laid out to be done without Glide
            Assert.IsTrue(sim.exiting > 0 || sim.gone, $"reached x={sim.x:0} y={sim.y:0}");
            Assert.AreEqual(0, deaths, "no falls on the way" + DeathLog);
        }

        [Test]
        public void Level14_RunsThroughToTheExit_WithGlide()
        {
            var sim = RunLevel(Levels.BurningBlocksLevel, out int deaths);
            Assert.IsTrue(sim.canGlide, "Glide carries over from Level 12");
            Assert.IsTrue(sim.exiting > 0 || sim.gone, $"reached x={sim.x:0} y={sim.y:0}");
            Assert.AreEqual(0, deaths, "no falls on the way" + DeathLog);
        }

        // The Burning Blocks (Level 36) is not in the city bot list (CityLevelTests.Built); this glide bot beats it, and well inside its target time.
        [Test]
        public void Level36_BurningBlocks_IsBeatenByTheBot_InsideItsChallengeTarget()
        {
            var sim = RunLevel(Levels.BurningBlocksLevel, out int deaths);
            Assert.IsTrue(sim.exiting > 0 || sim.gone, $"reached x={sim.x:0} y={sim.y:0}");
            float target = Levels.TargetSeconds(Levels.BurningBlocksLevel);
            Assert.Greater(target, 0);
            Assert.Less(sim.runTime, target, $"the bot's {sim.runTime:0.0} s against the {target} s target");
            Assert.Greater(sim.runTime * 3, target * 0.4f, "and the target is not absurdly loose");
        }

        [Test]
        public void Level14_FirstCrevasseNeedsGlide()
        {
            var sim = Level(Levels.BurningBlocksLevel); sim.canGlide = false; sim.debrisOff = true; sim.scampers.Clear();
            var runner = new Runner();
            for (int k = 0; k < 8 / Dt && sim.deaths == 0 && sim.x < 1720; k++) sim.Step(Dt, runner.Step(sim));
            Assert.AreEqual(1, sim.deaths, "a 700 px crevasse is beyond a double jump");
        }

        [Test]
        public void Level12_RunsToTheUpgradeChamber_AndGlideUnlocks()
        {
            var sim = RunLevel(Levels.CityStart, out int deaths, 60);
            Assert.AreEqual(0, deaths, DeathLog);
            Assert.IsTrue(sim.canGlide, $"bought Glide (stopped at x={sim.x:0} y={sim.y:0})");
            Assert.IsTrue(sim.ExitLocked == false);
        }

        // From the roof, jump left off the top of the slope and glide back over the street to the overpass deck.
        [TestCase(true, TestName = "Level 12: Glide reaches the overpass deck from the roof")]
        [TestCase(false, TestName = "Level 12: without Glide the deck is out of reach")]
        public void Level12_GlideBackToTheDeck(bool glide)
        {
            bool reached = false;
            // every take-off point from the roof down the slope, so no line without Glide gets there
            for (float x0 = 5900; x0 >= 5150 && !reached; x0 -= 50)
            {
                var sim = Level(Levels.CityStart, 40); sim.canGlide = glide; sim.debrisOff = true; sim.scampers.Clear();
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
        public void Level12_DeckCantBeReachedFromTheStreet()
        {
            for (float x0 = 3600; x0 <= 4180; x0 += 40)
            {
                var sim = Level(Levels.CityStart); sim.debrisOff = true; sim.scampers.Clear();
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
        public void Level12_ExitNeedsGlide_AndTheChamberSellsIt()
        {
            var def = Levels.Get(Levels.CityStart);
            Assert.AreEqual("glide", def.requires);
            Assert.AreEqual("glide", def.cubby.grants);
            Assert.IsTrue(Level(Levels.CityStart).ExitLocked);
            Assert.IsFalse(Levels.GlideBefore(Levels.CityStart));
            Assert.IsTrue(Levels.GlideBefore(Levels.CityStart + 1));
        }

        [Test]
        public void Level12_JumpingAboutInTheChamberStaysInside()
        {
            var sim = Level(Levels.CityStart, 40); sim.debrisOff = true; sim.scampers.Clear(); sim.bayOpen = true; sim.canGlide = true;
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

        // Matt found an orb inside a wrecked van in Level 12: no orb may sit inside terrain or a vehicle.
        [Test]
        public void ActTwo_NoOrbIsInsideTerrainOrAVehicle()
        {
            for (int i = Levels.CityStart; i < Levels.Count; i++)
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
            var l11 = Levels.Get(Levels.CityStart);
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
            for (int i = Levels.CityStart; i < Levels.Count; i++)
            {
                var def = Levels.Get(i);
                Assert.LessOrEqual(def.cells.Count, 20, $"Level {i + 1}: at most 20 orbs");
                var run = RunLevel(i, out _);   // orbs on the way (some hang over the toxic lake, for gliding through)
                for (int o = 0; o < def.cells.Count; o++)
                    Assert.IsTrue(run.orbs[o].got || OrbReachable(i, o), $"Level {i + 1} orb {o} at {def.cells[o]}" + DeathLog);
            }
        }

        // Stand on any surface within 320 px to either side and jump (single or double, standing or running at it,
        // gliding if owned; with Glide, take-offs up to 960 px away, for the orbs strung over a crevasse). Collected if
        // any try picks it up alive and then lands safely: carrying on the way it was going, stopping, or turning back
        // (an orb over a pit must not be a trap).
        static bool OrbReachable(int i, int orb)
        {
            var target = Levels.Get(i).cells[orb];
            float reach = Level(i).canGlide || i == 15 && target.y < 200 && target.x < 4700 ? 960 : 320;
            for (float dx = -reach; dx <= reach; dx += 40)
                foreach (int dir in new[] { 1, -1, 0 })
                    foreach (bool dbl in new[] { false, true })
                        foreach (int after in new[] { 1, 0, -1 })   // after the pickup: carry on, stop, turn back
                        {
                            var sim = Level(i); sim.canGlide = sim.canGlide || i == 15 && target.y < 200 && target.x < 4700;
                            sim.debrisOff = true; sim.scampers.Clear();
                            float x0 = target.x + dx, floor = sim.FloorBelow(x0, target.y - 40);
                            if (floor > 700) continue;
                            Place(sim, x0 - dir * 120, sim.FloorBelow(x0 - dir * 120, target.y - 40));
                            if (sim.y > 700) continue;
                            bool jumped = false, doubled = false; int travel = 0; float gotAt = -1;
                            for (int k = 0; k < 6 / Dt; k++)
                            {
                                int move;
                                if (gotAt < 0)
                                {
                                    if (!jumped && sim.grounded && (dir == 0 || (sim.x - x0) * dir >= 0)) { sim.PressJump(); jumped = true; }
                                    else if (dbl && jumped && !doubled && !sim.grounded && sim.vy > -60) { sim.PressJump(); doubled = true; }
                                    move = jumped && Mathf.Abs(sim.x - target.x) < 8 ? 0 : (int)Mathf.Sign(target.x - sim.x);
                                }
                                else move = travel * after;
                                sim.Step(Dt, new SimInput { move = move, jumpHeld = true, glideHeld = sim.canGlide && sim.vy > 0 });
                                if (sim.deaths > 0) break;
                                if (gotAt < 0 && sim.orbs[orb].got) { gotAt = k; travel = Mathf.Abs(sim.vx) > 20 ? (int)Mathf.Sign(sim.vx) : 0; if (sim.grounded) return true; }
                                else if (gotAt >= 0 && sim.grounded) return true;
                                if (gotAt < 0 && k > 3 / Dt) break;
                            }
                        }
            return false;
        }

        // ---------------- orb placement and thrown wrecks (Docs/Reviews/ActTwo_Orbs_Vehicles_Review_v1.md) ----------------

        // The solids a level is built from: terrain polygons and every wreck's collision.
        static List<Vector2[]> Solids(LevelDef def, int skipVehicle = -1)
        {
            var solids = new List<Vector2[]>(def.polys);
            for (int k = 0; k < def.vehicles.Count; k++) if (k != skipVehicle) solids.Add(def.vehicles[k].Points);
            return solids;
        }

        static float DistToPoly(Vector2 q, Vector2[] p)
        {
            float d = float.MaxValue;
            for (int k = 0; k < p.Length; k++) d = Mathf.Min(d, DistToSeg(q, p[k], p[(k + 1) % p.Length]));
            return d;
        }

        // A sign line's plate, roughly as SignPlates fits it (stencil text about 19 px a character, 18 px padding,
        // 45 px above and below the line's centre).
        static Rect SignPlate(Sign s) => Rect.MinMaxRect(s.x - 18, s.y - 45, s.x + 19 * s.text.Length + 18, s.y + 45);

        static float DistToRect(Vector2 q, Rect r)
        {
            float dx = Mathf.Max(r.xMin - q.x, 0, q.x - r.xMax), dy = Mathf.Max(r.yMin - q.y, 0, q.y - r.yMax);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        // Matt: orbs must not overlap the static things in the level. An orb is about 22 px across; each one keeps a
        // margin from wrecks, terrain, sign plates, checkpoint posts, the exit and the Upgrade Chamber.
        [Test]
        public void ActTwo_OrbsKeepClearOfStaticObjects()
        {
            const float Wreck = 22, Ground = 16, Plate = 12, Post = 24, Door = 20;
            for (int i = Levels.CityStart; i < Levels.Count; i++)
            {
                var def = Levels.Get(i);
                foreach (var o in def.cells)
                {
                    string at = $"Level {i + 1}: orb {o}";
                    foreach (var p in def.polys) Assert.Greater(DistToPoly(o, p), Ground, $"{at} is too close to the terrain");
                    foreach (var v in def.vehicles) Assert.Greater(DistToPoly(o, v.Points), Wreck, $"{at} is too close to a {v.kind} wreck at {v.x}");
                    foreach (var s in def.signs) Assert.Greater(DistToRect(o, SignPlate(s)), Plate, $"{at} overlaps the sign \"{s.text}\"");
                    foreach (var c in def.checkpoints) Assert.Greater(DistToRect(o, Rect.MinMaxRect(c.x - 12, c.y - 100, c.x + 12, c.y)), Post, $"{at} overlaps the checkpoint at {c}");
                    var ex = def.exit;
                    Assert.Greater(DistToRect(o, Rect.MinMaxRect(ex.x, ex.y - RivetSim.EXIT_H, ex.x + RivetSim.EXIT_W, ex.y)), Door, $"{at} overlaps the exit");
                    if (def.cubby != null) Assert.Greater(DistToRect(o, Rect.MinMaxRect(def.cubby.x0, def.cubby.top, def.cubby.x1, def.cubby.floor)), Door, $"{at} overlaps the Upgrade Chamber");
                    foreach (var t in def.toxic) Assert.IsFalse(o.x > t.x && o.x < t.y && o.y > t.z - 30, $"{at} sits in the toxic waste");
                }
            }
        }

        // Respawning inside a wreck (Level 12's checkpoint at 2780 was under a car): every checkpoint's spawn is clear.
        [Test]
        public void ActTwo_CheckpointsAreClearOfWrecks()
        {
            for (int i = Levels.CityStart; i < Levels.Count; i++)
            {
                var def = Levels.Get(i);
                foreach (var c in def.checkpoints)
                {
                    var spawn = new Vector2(c.x, c.y - RivetSim.R - 1);
                    foreach (var v in def.vehicles)
                    {
                        Assert.IsFalse(Inside(v.Points, spawn), $"Level {i + 1}: checkpoint {c} is inside a {v.kind}");
                        Assert.Greater(DistToPoly(spawn, v.Points), RivetSim.R + 4, $"Level {i + 1}: checkpoint {c} spawns Rivet against a {v.kind}");
                    }
                }
            }
        }

        // Matt: no wreck floats or sinks oddly. Each rests on the ground or on another wreck: it touches something
        // on both sides of its centre of mass (so it wouldn't tip), and sinks no more than a few px into what holds it.
        [Test]
        public void ActTwo_WrecksRestOnSomething()
        {
            for (int i = Levels.CityStart; i < Levels.Count; i++)
            {
                var def = Levels.Get(i);
                for (int k = 0; k < def.vehicles.Count; k++)
                {
                    var v = def.vehicles[k]; var pts = v.Points;
                    var solids = Solids(def, k);
                    float lo = float.MaxValue, hi = float.MinValue, sunk = 0;
                    for (int e = 0; e < pts.Length; e++)
                    {
                        Vector2 a = pts[e], b = pts[(e + 1) % pts.Length];
                        int n = Mathf.Max(1, (int)(Vector2.Distance(a, b) / 3));
                        for (int s = 0; s <= n; s++)
                        {
                            var q = Vector2.Lerp(a, b, s / (float)n);
                            foreach (var poly in solids)
                            {
                                bool inside = Inside(poly, q); float d = DistToPoly(q, poly);
                                if (inside) sunk = Mathf.Max(sunk, d);
                                if (inside || d < 4) { lo = Mathf.Min(lo, q.x); hi = Mathf.Max(hi, q.x); }
                            }
                        }
                    }
                    foreach (var poly in solids) foreach (var q in poly)   // a terrain corner (a crack's lip) under the wreck
                        if (Inside(pts, q) || DistToPoly(q, pts) < 4) { lo = Mathf.Min(lo, q.x); hi = Mathf.Max(hi, q.x); }
                    string what = $"Level {i + 1}: {v.kind} at {v.x} (rot {v.rot})";
                    Assert.Less(lo, hi, $"{what} touches nothing: it floats");
                    float cx = Centroid(pts).x;
                    Assert.That(cx, Is.InRange(lo - 2, hi + 2), $"{what}: its centre of mass ({cx:0}) isn't over its supports ({lo:0}-{hi:0})");
                    Assert.LessOrEqual(sunk, 9.5f,   // a wreck's tyres dip 9 px into the street (the model does)
                         $"{what} sinks {sunk:0} px into what it rests on");
                }
            }
        }

        static Vector2 Centroid(Vector2[] p)
        {
            float a = 0, cx = 0, cy = 0;
            for (int k = 0; k < p.Length; k++)
            {
                Vector2 u = p[k], w = p[(k + 1) % p.Length];
                float c = u.x * w.y - w.x * u.y; a += c; cx += (u.x + w.x) * c; cy += (u.y + w.y) * c;
            }
            return new Vector2(cx, cy) / (3 * a);
        }

        // The wreck model and its collision turn together: the model's pose maps every profile point of the prop
        // (Tools/Blender/build_city_props.py, metres from the rear of the base) onto the collision polygon.
        [TestCase("car", false, 0f, false)]
        [TestCase("car", true, 0f, false)]
        [TestCase("car", false, 26.565f, false)]
        [TestCase("car", true, -18f, false)]
        [TestCase("car", false, 180f, true)]
        [TestCase("car", true, 150f, true)]
        [TestCase("van", true, 90f, true)]
        [TestCase("van", false, -64f, true)]
        [TestCase("bus", false, 7f, false)]
        [TestCase("bus", true, 200f, true)]
        public void Vehicle_ModelPoseMatchesCollision(string kind, bool flip, float rot, bool thrown)
        {
            var v = new VehicleDef(kind, 1234, 460, flip, rot, thrown);
            var prof = VehicleDef.Profile(kind); var pts = v.Points;
            var (pos, turn, scale) = v.ModelPose();
            for (int k = 0; k < prof.Length; k++)
            {
                if (!v.Turned && k >= v.UnderStart) continue;   // standing on its wheels the underside is filled solid down to the tyres
                var model = Vector3.Scale(scale, new Vector3(prof[k].x, prof[k].y, 0) / RivetSpace.PxPerUnit);
                var world = pos + turn * model;
                var want = RivetSpace.ToWorld(pts[k].x, pts[k].y + (!v.Turned && prof[k].y == 0 ? -4 : 0));
                Assert.That(Vector3.Distance(world, want), Is.LessThan(0.002f), $"profile point {k} ({prof[k]})");
            }
            if (thrown)
            {
                float minX = float.MaxValue, maxY = float.MinValue;
                foreach (var p in pts) { minX = Mathf.Min(minX, p.x); maxY = Mathf.Max(maxY, p.y); }
                Assert.AreEqual(1234, minX, 0.01f, "thrown: its leftmost point is at x");
                Assert.AreEqual(460 + VehicleDef.Sink, maxY, 0.01f, "thrown: its lowest point rests on y (sunk a touch)");
            }
            else if (rot != 0)
            {
                // tipped about the base corner that stays down
                var corner = new Vector2(1234 + v.TiltPivot.x, 460);   // the tyre contact it pivots about
                float d = float.MaxValue; foreach (var p in pts) d = Mathf.Min(d, Vector2.Distance(p, corner + new Vector2(0, VehicleDef.Sink)));
                Assert.Less(d, 0.01f, "the corner that stays on the ground");
            }
        }

        // The model itself (Resources/RivetCity/CityProps) fills the turned collision's box.
        [TestCase("car", false, 180f)]
        [TestCase("car", true, 150f)]
        [TestCase("car", false, -16f)]
        public void Vehicle_TurnedModelFillsItsCollision(string kind, bool flip, float rot)
        {
            var kitModel = Resources.Load<GameObject>("RivetCity/CityProps");
            if (!kitModel) Assert.Ignore("CityProps kit not imported");
            var src = kitModel.transform.Find(kind == "van" ? "Wreck_Van" : kind == "bus" ? "Wreck_Bus" : "Wreck_Car");
            Assert.IsNotNull(src);
            var v = VehicleDef.Thrown(kind, 1000, rot, 460, flip);
            var (pos, turn, scale) = v.ModelPose();
            var go = Object.Instantiate(src.gameObject);
            try
            {
                go.transform.SetPositionAndRotation(pos, turn); go.transform.localScale = scale;
                // the turned mesh's own extent (a renderer's bounds box would grow with the turn)
                var b = new Bounds(); bool any = false;
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                    foreach (var vtx in mf.sharedMesh.vertices)
                    {
                        var w = mf.transform.TransformPoint(vtx);
                        if (!any) { b = new Bounds(w, Vector3.zero); any = true; } else b.Encapsulate(w);
                    }
                float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
                foreach (var p in v.Points) { minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x); minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y); }
                const float tol = 0.2f;   // the collision profile is a hull of the model: a corner can sit up to ~16 px off a bumper
                Assert.AreEqual(minX / 100, b.min.x, tol, "left"); Assert.AreEqual(maxX / 100, b.max.x, tol, "right");
                Assert.AreEqual(-maxY / 100, b.min.y, tol, "bottom"); Assert.AreEqual(-minY / 100, b.max.y, tol, "top");
            }
            finally { Object.DestroyImmediate(go); }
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
            for (int i = Levels.CityStart; i < Levels.Count; i++) Assert.IsTrue(Level(i).canBurst, $"Level {i + 1}");
            Assert.IsFalse(Levels.BurstFrom(Levels.CityStart - 1), "not in Act 1");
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

        // Matt (2026-10-20): the one that spots Rivet flashes its eyes and the Scampers wandering near it flash back and
        // come for him too, even out of their own sensing range. A called Scamper doesn't pass the call on.
        [Test]
        public void Scamper_ThatSpotsRivet_AlertsTheOthersNearIt()
        {
            var def = new LevelDef
            {
                name = "Yard", xMax = 3000,
                polys = new List<Vector2[]> { new[] { new Vector2(-300, 1100), new Vector2(-300, -300), new Vector2(-60, -300), new Vector2(-60, 460), new Vector2(2900, 460), new Vector2(2900, 1100) } },
                checkpoints = new List<Vector2> { new(60, 460) }, exit = new Vector2(2700, 460),
            };
            def.scampers.Add(new ScamperDef(480, 460, 100, 700));     // spots him
            def.scampers.Add(new ScamperDef(780, 460, 700, 1000));    // out of its own range, within call of the first
            def.scampers.Add(new ScamperDef(1080, 460, 1000, 1400));  // within call of the second only
            var sim = new RivetSim(def, 0, true, true);
            Place(sim, 200, 460); sim.spawnGrace = 0;
            var (a, b, c) = (sim.scampers[0], sim.scampers[1], sim.scampers[2]);
            sim.Step(Dt, new SimInput());
            Assert.AreEqual(RivetSim.ScamperState.Sense, a.state);
            Assert.Greater(a.flash, 0f, "its eyes flash");
            Assert.AreEqual(RivetSim.ScamperState.Sense, b.state, "the call reaches the one near it");
            Assert.Greater(b.flash, 0f, "and it flashes back");
            Assert.AreEqual(RivetSim.ScamperState.Wander, c.state, "a called Scamper doesn't pass it on");
            Assert.AreEqual(0f, c.flash);
            float bx = b.x;
            for (int k = 0; k < 0.8f / Dt; k++) sim.Step(Dt, new SimInput());
            Assert.AreEqual(RivetSim.ScamperState.Chase, b.state, "it comes for him though it can't sense him");
            Assert.Less(b.x, bx - 40, "running his way");
            Assert.AreEqual(RivetSim.ScamperState.Wander, c.state);
            Assert.AreEqual(0f, a.flash, "the flash is brief");
        }

        // Review fix 1: after a respawn the Scampers don't notice him for a moment, and his burst is ready.
        [Test]
        public void Scamper_RespawnGrace_AndBurstReady()
        {
            var sim = Level(Levels.CityStart + 1);
            sim.debrisOff = true;
            sim.cp = new RivetSim.Checkpoint { pos = new Vector2(4440, 460), active = true }; sim.burstCool = 1.5f;   // the level has no checkpoints now (Matt, 2026-11-05): test the old spot by hand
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
            var sim = Level(Levels.CityStart + 1); sim.scampers.Clear();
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
            var sim = Level(Levels.CityStart + 1);
            var s = sim.scampers[0];
            s.state = RivetSim.ScamperState.Thrown; s.x = 1380; s.y = 440; s.vx = 0; s.vy = 0;
            for (int k = 0; k < 2 / Dt; k++) sim.Step(Dt, new SimInput());
            Assert.AreEqual(RivetSim.ScamperState.Gone, s.state);
        }

        [Test]
        public void ActTwo_ScampersStartOnFlatStreet()
        {
            for (int i = Levels.CityStart; i < Levels.Count; i++)
            {
                var sim = Level(i);
                foreach (var s in sim.scampers)
                    foreach (float x in new[] { s.def.x0, s.def.x1, s.def.x })
                        Assert.AreEqual(s.def.y, sim.FloorBelow(x, s.def.y - 60), 0.5f, $"Level {i + 1}: scamper strip {s.def.x0}-{s.def.x1} at x {x}");
            }
        }

        // ---------------- Scampers dropping in (Matt, 2026-10-18) ----------------

        [Test]
        public void Scampers_LurkOutOfSight_ThenDropInFromAboveTheViewAsRivetComesNear()
        {
            var sim = Level(Levels.CityStart + 1);   // The Broken Streets: a pack of six on 2380-2680 (three waiting above, three reinforcements; the 2026-11-25 retune)
            Place(sim, 1400, 460);
            var pack = sim.scampers.FindAll(s => s.def.x0 == 2380 && !s.def.reserve);
            Assert.AreEqual(3, pack.Count, "a bigger pack (plus three reinforcements that only come while he lingers)");
            Assert.AreEqual(3, sim.scampers.FindAll(s => s.def.x0 == 2380 && s.def.reserve).Count);
            Assert.IsTrue(pack.TrueForAll(s => s.state == RivetSim.ScamperState.Lurk), "nobody on the street to begin with");
            for (int k = 0; k < 0.5f / Dt; k++) { sim.Step(Dt, new SimInput()); Place(sim, 1400, 460); }
            Assert.IsTrue(pack.TrueForAll(s => s.state == RivetSim.ScamperState.Lurk), "still waiting while Rivet is far off");

            float highest = float.MaxValue; int dropped = 0;
            for (int k = 0; k < 3f / Dt; k++)
            {
                sim.Step(Dt, new SimInput()); Place(sim, 1900, 460);
                foreach (var s in pack)
                    if (s.state == RivetSim.ScamperState.Drop) { highest = Mathf.Min(highest, s.y); }
                dropped = pack.FindAll(s => s.state != RivetSim.ScamperState.Lurk && s.state != RivetSim.ScamperState.Drop).Count;
            }
            Assert.Less(highest, sim.ViewTop - RivetSim.SCAMPER_H, "they come in from above the top of the view");
            Assert.AreEqual(3, dropped, "the whole pack lands and comes for him");
            Assert.IsTrue(pack.TrueForAll(s => Mathf.Abs(s.y - 460) < 1 || s.state == RivetSim.ScamperState.Cling), "on the street (or already on him)");
        }

        [Test]
        public void Scampers_OneThatDropsOntoRivet_GrabsOn()
        {
            var sim = Level(Levels.CityStart + 1);
            var s0 = sim.scampers.Find(s => s.def.x0 == 2380 && !s.def.reserve);
            Place(sim, s0.def.x, 460);
            for (int k = 0; k < 3f / Dt && sim.clingers.Count == 0; k++) { sim.Step(Dt, new SimInput()); Place(sim, s0.def.x, 460); }
            Assert.Greater(sim.clingers.Count, 0, "dropped straight onto him and grabbed on");
        }

        // ---------------- tremors and debris ----------------

        [Test]
        public void Tremor_DebrisFallsAroundRivet_AndKillsIfHeStandsUnderIt()
        {
            var sim = Level(Levels.CityStart + 1); sim.scampers.Clear();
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
            var sim = Level(Levels.CityStart + 1); sim.scampers.Clear();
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
            var sim = Level(Levels.CityStart); sim.scampers.Clear();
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
                var sim = Level(Levels.CityStart + 1); sim.scampers.Clear(); Place(sim, 3500, 460);
                float sum = 0;
                for (int k = 0; k < 14 / Dt; k++) { sim.Step(Dt, new SimInput { move = k % 400 < 200 ? 1 : -1 }); foreach (var c in sim.chunks) sum += c.x; }
                return sum;
            }
            Assert.AreEqual(Run(), Run());
        }

        [Test]
        public void ActTwo_LevelsSurviveTheEditorRoundTrip()
        {
            for (int i = Levels.CityStart; i < Levels.Count; i++)
            {
                var a = Levels.Get(i);
                var b = LevelDoc.FromJson(LevelDoc.FromLevel(a).ToJson()).ToLevel();
                Assert.AreEqual(a.scampers.Count, b.scampers.Count);
                Assert.AreEqual(a.vehicles.Count, b.vehicles.Count);
                Assert.AreEqual(a.debris.Count, b.debris.Count);
                Assert.AreEqual(a.fires.Count, b.fires.Count);
                Assert.AreEqual(a.tremorPeriod, b.tremorPeriod);
                Assert.AreEqual(a.backdrop, b.backdrop);
                if (a.vehicles.Count > 1) Assert.AreEqual(a.vehicles[1].flip, b.vehicles[1].flip);   // the unbuilt placeholder levels have none
                for (int k = 0; k < a.vehicles.Count; k++)
                {
                    Assert.AreEqual(a.vehicles[k].rot, b.vehicles[k].rot, 1e-3f, $"Level {i + 1} vehicle {k} rot");
                    Assert.AreEqual(a.vehicles[k].thrown, b.vehicles[k].thrown, $"Level {i + 1} vehicle {k} thrown");
                    var pa = a.vehicles[k].Points; var pb = b.vehicles[k].Points;
                    for (int q = 0; q < pa.Length; q++) Assert.Less(Vector2.Distance(pa[q], pb[q]), 0.01f, $"Level {i + 1} vehicle {k} point {q}");
                }
            }
        }
    }
}
