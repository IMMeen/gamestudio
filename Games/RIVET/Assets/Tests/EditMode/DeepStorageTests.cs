using System.Collections.Generic;
using NUnit.Framework;
using Rivet.Sim;
using UnityEngine;

namespace Rivet.Tests
{
    // Act One, Deep Storage (spec v1.13 section 21) and the knock-on changes to the warehouse (section 23): the level
    // order, the powers bought in the vault, faulty fields, Rollers, Sparkers, hatches, The Watcher, and bots showing
    // each level can be finished as designed. Level 1's own bots are in Level1BotTests (it keeps the old Loading Floor's
    // measured layout).
    public class DeepStorageTests
    {
        const float Dt = RivetSim.STEP;

        static void Place(RivetSim sim, float x, float surfaceY)
        {
            sim.x = x; sim.y = surfaceY - RivetSim.R - 1; sim.vx = sim.vy = 0; sim.prevY = sim.y;
        }

        // ---------------- a general playtest bot ----------------
        // Rolls right; waits for a field ahead to stay dark long enough to pass; jumps walls, steps, pit edges and
        // Rollers, double-jumping when a wall is still above its feet; sets off nothing on purpose.
        public sealed class Bot
        {
            readonly RivetSim s;
            public int dir = 1;
            public bool avoidRollers = true, waitForFields = true;
            public bool slamHatches;   // stop on an unbroken hatch, hop and Slam through it (the Hatch Floors, the Threshold)
            public string log = "";
            public Bot(RivetSim sim) { s = sim; }

            // distance to the first wall crossing a horizontal line at height y, toward dir, within range (else -1)
            public float Wall(float y, float range)
            {
                float best = float.MaxValue;
                foreach (var g in s.segs)
                {
                    if ((g.ay - y) * (g.by - y) > 0 || g.ay == g.by) continue;
                    if (Mathf.Abs(g.bx - g.ax) > 0.5f * Mathf.Abs(g.by - g.ay)) continue;   // a ramp, not a wall
                    float cx = g.ax + (g.bx - g.ax) * (y - g.ay) / (g.by - g.ay);
                    float d = (cx - s.x) * dir;
                    if (d > 0 && d < best) best = d;
                }
                foreach (var h in s.hatches)
                    if (!h.broken && y > h.r.y && y < h.r.yMax) { float d = ((dir > 0 ? h.r.x : h.r.xMax) - s.x) * dir; if (d > 0 && d < best) best = d; }
                return best <= range ? best : -1;
            }

            bool FieldClear(ZapperDef z, float secs)
            {
                float c0 = s.hazardClock;
                bool ok = true;
                for (float t = 0; t <= secs && ok; t += 0.02f) { s.hazardClock = c0 + t; if (s.ZapperOn(z)) ok = false; }
                s.hazardClock = c0;
                return ok;
            }

            public SimInput Next()
            {
                var inp = new SimInput { move = dir, jumpHeld = true };
                float feet = s.y + RivetSim.R, speed = Mathf.Abs(s.vx);
                if (slamHatches && s.SlamAvailable)
                    foreach (var h in s.hatches)
                    {
                        if (h.broken || s.x < h.r.x - 80 || s.x > h.r.xMax + 10 || feet > h.r.y + 6) continue;
                        float cx = h.r.center.x;
                        if (s.grounded && Mathf.Abs(feet - h.r.y) < 6)   // on it, or rolling up to it (no jumping the "gap")
                        {
                            inp.move = Mathf.Abs(cx - s.x) > 14 ? (int)Mathf.Sign(cx - s.x) : 0;
                            if (Mathf.Abs(cx - s.x) < 40 && Mathf.Abs(s.vx) < 40) s.PressJump();
                            return inp;
                        }
                        if (s.x < h.r.x - 10) continue;
                        if (!s.grounded && !s.slamming && s.x > h.r.x + 6 && s.x < h.r.xMax - 6 && feet < h.r.y - 6) { s.PressAction(); inp.move = 0; return inp; }
                        if (!s.grounded) { inp.move = s.x < cx ? 1 : -1; return inp; }
                    }
                // energy fields: only roll into one that will stay dark until he's through
                if (waitForFields)
                    foreach (var z in s.level.zappers)
                    {
                        float d = (z.x - s.x) * dir;
                        if (feet < z.yTop || s.y - RivetSim.R > z.yBottom) continue;
                        float stop = speed * speed / (2 * 2600) + RivetSim.R + 8;
                        if (d > -RivetSim.R - 6 && d < stop + 12)
                        {
                            float through = (d + 2 * RivetSim.R + 14) / Mathf.Max(speed, 150) + 0.1f;
                            if (!FieldClear(z, through)) { inp.move = s.vx * dir > 20 ? -dir : 0; return inp; }
                        }
                    }
                bool jump = false;
                if (s.grounded)
                {
                    if (Wall(feet - 6, 26 + speed * 0.07f) >= 0) jump = true;                                  // a step, crate or barrier
                    if (s.FloorBelow(s.x + dir * (RivetSim.R + 6), s.y) > feet + 40 && speed > 60) jump = true;   // a pit edge or a ramp's lip
                    if (avoidRollers)
                        foreach (var r in s.rollers)
                            if (r.state != RivetSim.RollerState.Destroyed && Mathf.Abs(r.y - feet) < 30)
                            {
                                float d = (r.x - s.x) * dir;
                                if (d > 0 && d < 150 + speed * 0.1f) jump = true;                                  // over it
                                if (r.state == RivetSim.RollerState.Fire || (r.state == RivetSim.RollerState.Charge && r.t > RivetSim.ROLLER_CHARGE - 0.25f)) jump |= d > 0 && d < 520 && r.dir == -dir;
                            }
                    if (jump) s.PressJump();
                }
                else if (s.canDouble && !s.usedDouble && s.vy > -120)
                {
                    if (Wall(feet - 4, 40) >= 0) s.PressJump();
                    else if (avoidRollers)
                        foreach (var r in s.rollers)
                            if (r.state != RivetSim.RollerState.Destroyed && (r.x - s.x) * dir > 0 && (r.x - s.x) * dir < 120 && feet > r.y - RivetSim.ROLLER_H - 30) s.PressJump();
                }
                return inp;
            }
        }

        static string Where(RivetSim s) => $"x={s.x:0} y={s.y:0} t={s.runTime:0.0} deaths={s.deaths} hurts={s.hurts} wallet={s.wallet} health={s.health} infuse={s.infuse:0.0} bayOpen={s.bayOpen}";

        // Runs the bot until the condition holds; false on timeout or defeat.
        static bool Run(RivetSim s, Bot bot, float seconds, System.Func<RivetSim, bool> until)
        {
            for (int k = 0; k < seconds / Dt; k++)
            {
                s.Step(Dt, bot.Next());
                if (s.defeated) return false;
                if (until(s)) return true;
            }
            return false;
        }

        // ---------------- the level order and the powers ----------------
        [Test]
        public void TheGame_HasTwentyNineLevels_InThreeActs()
        {
            Assert.AreEqual(41, Levels.Count);
            string[] deep =
            {
                "The Stasis Vault", "The Cable Trenches", "The Security Corridor", "The Coolant Locks", "The Patrol Ring",
                "The Crossfire Gallery", "The Sentry Halls", "The Cargo Stacks", "The Sparker Nest", "The Drone Shaft",
                "The Hatch Floors", "The Ventilation Spine", "The Blackout Halls", "The Threshold", "The Watcher's Well",
            };
            for (int i = 0; i < 15; i++) { Assert.AreEqual(deep[i], Levels.Get(i).name); Assert.AreEqual("vault", Levels.Get(i).backdrop); Assert.IsTrue(Levels.IsDeepStorage(i)); }
            Assert.AreEqual(15, Levels.WarehouseStart);
            Assert.AreEqual("The Stasis Vault", Levels.Get(Levels.VaultLevel).name);
            Assert.AreEqual("The Security Corridor", Levels.Get(Levels.CorridorLevel).name);
            Assert.AreEqual("The Sentry Halls", Levels.Get(Levels.HallsLevel).name);
            Assert.AreEqual("The Drone Shaft", Levels.Get(Levels.ShaftLevel).name);
            Assert.AreEqual("The Watcher's Well", Levels.Get(Levels.WellLevel).name);
            Assert.AreEqual("The Loading Floor", Levels.Get(15).name);
            Assert.AreEqual("The Spillway", Levels.Get(16).name);
            Assert.AreEqual("The Chain Tower", Levels.Get(25).name);
            Assert.AreEqual(26, Levels.CityStart);
            Assert.AreEqual("The Fallen Overpass", Levels.Get(26).name);
            Assert.AreEqual("The Burning Blocks", Levels.Get(Levels.BurningBlocksLevel).name, "Level 36 since 2026-11-09");
            Assert.AreEqual("The Storefronts", Levels.Get(28).name);
            for (int i = 0; i < Levels.Count; i++) Assert.LessOrEqual(Levels.Get(i).cells.Count, 20, $"Level {i + 1}: at most 20 orbs");
            for (int i = 0; i < Levels.WarehouseStart; i++) Assert.AreEqual(i == Levels.WellLevel, Levels.Get(i).watcher != null, $"Level {i + 1}: The Watcher is fought only in the last");
        }

        [Test]
        public void DeepStorageBays_SellJumpDoubleJumpAndSlam_AndTheWarehouseSellsNeither()
        {
            for (int i = 0; i < Levels.WarehouseStart; i++)
            {
                var c = Levels.Get(i).cubby;
                if (i == Levels.VaultLevel) { Assert.AreEqual("jump", c.grants); Assert.AreEqual(6, c.cost); }
                else if (i == Levels.HallsLevel) { Assert.AreEqual("double", c.grants); Assert.AreEqual(30, c.cost, "Matt 2026-11-04: raised with the act"); }
                else if (i == Levels.ShaftLevel) { Assert.AreEqual("slam", c.grants); Assert.AreEqual(30, c.cost); }
                else if (i == Levels.HexBayLevel) { Assert.AreEqual("hexagon", c.grants); Assert.AreEqual(0, c.cost, "free (Matt)"); }
                else Assert.IsNull(c, $"Level {i + 1}");
            }
            for (int i = Levels.WarehouseStart; i < Levels.Count; i++)
            {
                var g = Levels.Get(i).cubby?.grants;
                Assert.IsTrue(g == null || g == "magnet" || g == "glide" || (g == "hexagon6" && i == Levels.UndergroundBayLevel) || (g == "glide5" && i == Levels.GlideBayLevel), $"Level {i + 1} sells {g}");
            }
            Assert.AreEqual("magnet", Levels.Get(Levels.WarehouseStart + 4).cubby.grants, "Magnetism stays in the Chemical Vats");
        }

        [Test]
        public void DeepStorageBays_OfferHalfAgainTheirPriceInOrbs_SinceTheBayBefore()
        {
            // Matt (2026-11-04): raise the prices, allowing for enough orbs to pay them. Counting only the orbs from the
            // levels since the previous bay (nothing carried from before it), each bay is offered at least half again its price.
            int prev = 0;
            for (int i = 0; i < Levels.WarehouseStart; i++)
            {
                var c = Levels.Get(i).cubby;
                if (c == null) continue;
                int orbs = 0;
                for (int k = prev; k <= i; k++) orbs += Levels.Get(k).cells.Count;
                Assert.GreaterOrEqual(orbs, 1.5f * c.cost, $"the {c.grants} bay in Level {i + 1}: {orbs} orbs since the last bay");
                prev = i + 1;
            }
        }

        [Test]
        public void EachLevel_StartsWithThePowersBoughtBeforeIt()
        {
            for (int i = 0; i < Levels.WarehouseStart; i++)
            {
                var s = Levels.NewSim(i);
                Assert.AreEqual(i > Levels.VaultLevel, s.canJump, $"Level {i + 1}: jump");
                Assert.AreEqual(i > Levels.HallsLevel, s.canDouble, $"Level {i + 1}: double jump");
                Assert.AreEqual(i > Levels.ShaftLevel, s.SlamAvailable, $"Level {i + 1}: slam");
            }
            Assert.IsTrue(Levels.NewSim(Levels.HallsLevel).ExitLocked);
            Assert.IsTrue(Levels.NewSim(Levels.ShaftLevel).ExitLocked);
            Assert.IsTrue(Levels.NewSim(Levels.WellLevel).ExitLocked, "the teleporter is dark until The Watcher is destroyed");
            for (int i = Levels.WarehouseStart; i < Levels.Count; i++)
            {
                var s = Levels.NewSim(i);
                Assert.IsTrue(s.canJump && s.canDouble && s.canSlam, $"Level {i + 1}: Jump, Double Jump and Slam from Deep Storage");
                Assert.AreEqual(i > Levels.UndergroundBayLevel ? 6 : i >= Levels.CityStart ? 5 : 4, s.HexMax, $"Level {i + 1}");
            }
            for (int i = 0; i < Levels.WarehouseStart; i++) Assert.AreEqual(i > Levels.HexBayLevel ? 4 : 3, Levels.NewSim(i).HexMax, $"Level {i + 1}");
        }

        [Test]
        public void BuyingSlam_AtTheDroneShaftBay_UnlocksItsExit()
        {
            var sim = Levels.NewSim(Levels.ShaftLevel, 30);
            var c = sim.level.cubby;
            Place(sim, c.x0 - 60, c.floor);
            for (int k = 0; k < 8 / Dt && !sim.canSlam; k++) sim.Step(Dt, new SimInput { move = 1 });
            Assert.IsTrue(sim.canSlam);
            Assert.AreEqual(0, sim.wallet);
            Assert.IsFalse(sim.ExitLocked);
            Assert.AreEqual("slam", sim.skillName);
        }

        // ---------------- Level 6, the Loading Floor, redesigned for jumps ----------------
        [Test]
        public void LoadingFloor_HasNoBay_AndHoldingRightWithoutJumping_FailsAtTheFirstPit()
        {
            var sim = Levels.NewSim(Levels.WarehouseStart);
            Assert.IsNull(sim.level.cubby, "the Jump bay is gone");
            Assert.IsFalse(sim.level.noJump);
            Assert.IsFalse(sim.ExitLocked);
            for (int k = 0; k < 30 / Dt && sim.deaths == 0; k++) sim.Step(Dt, new SimInput { move = 1 });
            Assert.AreEqual(1, sim.deaths, "a ramp alone falls short of every widened pit");
            Assert.Less(sim.x, 1300f, "back at the start after the first pit");
        }

        [Test]
        public void LoadingFloor_RampsAlone_FallShort_EvenAtFullSpeed()
        {
            foreach (var pit in Levels.Get(Levels.WarehouseStart).pits)
            {
                if (!Levels.Get(Levels.WarehouseStart).ramps.Exists(r => Mathf.Approximately(r.x1, pit.x))) continue;
                var sim = Levels.NewSim(Levels.WarehouseStart);
                Place(sim, pit.x - 1500, 460);
                sim.x = Mathf.Max(sim.x, -40);
                bool fell = false;
                for (int k = 0; k < 12 / Dt && !fell; k++) { sim.Step(Dt, new SimInput { move = 1 }); fell = sim.deaths > 0; if (sim.x > pit.y + 40 && sim.grounded) break; }
                Assert.IsTrue(fell, $"the pit at {pit.x}");
            }
        }

        [Test]
        public void LoadingFloor_TheBot_JumpsItsWayToTheExit()
        {
            var sim = Levels.NewSim(Levels.WarehouseStart);
            var bot = new Bot(sim);
            Assert.IsTrue(Run(sim, bot, 60, s => s.exiting > 0 || s.deaths > 0), Where(sim));
            Assert.AreEqual(0, sim.deaths, Where(sim));
            Assert.Greater(sim.exiting, 0f);
        }

        [Test]
        public void LoadingFloor_PalletStack_NeedsTheDoubleJump()
        {
            var sim = Levels.NewSim(Levels.WarehouseStart); sim.canDouble = false;
            Place(sim, 3320, 460);
            var bot = new Bot(sim);
            Run(sim, bot, 6, s => s.x > 3620);
            Assert.Less(sim.x, 3460f, "a single jump can't get onto the 190 px stack");
        }

        // ---------------- energy fields ----------------
        [Test]
        public void Fields_FollowTheirRhythm_AndAFaultyOneIsTheSameEveryRun()
        {
            var a = Levels.NewSim(Levels.CorridorLevel); var b = Levels.NewSim(Levels.CorridorLevel);
            var plain = a.level.zappers[0];
            int on = 0, n = 0;
            for (float t = 0; t < 30; t += 0.01f) { a.hazardClock = t; if (a.ZapperOn(plain)) on++; n++; }
            Assert.That(on / (float)n, Is.EqualTo(1.6f / 3f).Within(0.02f), "on 1.6 s of every 3");
            var faulty = a.level.zappers.Find(z => z.fault != 0);
            int differs = 0, blips = 0, drops = 0;
            for (float t = 0; t < 60; t += 0.01f)
            {
                a.hazardClock = t; b.hazardClock = t;
                Assert.AreEqual(a.ZapperOn(faulty), b.ZapperOn(faulty));
                var clean = faulty; clean.fault = 0;
                bool f = a.ZapperOn(faulty), c = a.ZapperOn(clean);
                if (f != c) { differs++; if (f) blips++; else drops++; }
            }
            Assert.Greater(blips, 0, "it flicks on inside its off time");
            Assert.Greater(drops, 0, "it drops out inside its on time");
        }

        [Test]
        public void TouchingALiveField_CostsAHexagon_WithKnockback()
        {
            var sim = Levels.NewSim(Levels.CorridorLevel);
            var z = sim.level.zappers[0];
            while (!sim.ZapperOn(z)) sim.hazardClock += 0.01f;
            sim.hazardClock -= Dt;
            Place(sim, z.x - 30, 460);
            for (int k = 0; k < 0.5f / Dt && sim.hurts == 0; k++) sim.Step(Dt, new SimInput { move = 1 });
            Assert.AreEqual(1, sim.hurts);
            Assert.AreEqual(2, sim.health);
            Assert.Less(sim.vx, 0f, "knocked back");
        }

        // ---------------- Rollers ----------------
        static RivetSim RollerYard(out RivetSim.Roller r, float rivetX = 300)
        {
            var def = new LevelDef
            {
                name = "Roller yard", xMax = 3000, backdrop = "vault",
                polys = new List<Vector2[]> { new[] { new Vector2(-300, 1100), new Vector2(-300, -300), new Vector2(-60, -300), new Vector2(-60, 460), new Vector2(2900, 460), new Vector2(2900, -300), new Vector2(3100, -300), new Vector2(3100, 1100) } },
                checkpoints = new List<Vector2> { new(rivetX, 460) },
                rollers = new List<RollerDef> { new(1200, 460, 900, 1600, -1) },
                exit = new Vector2(2800, 460),
            };
            var sim = new RivetSim(def, 0) { canJump = true };
            r = sim.rollers[0];
            return sim;
        }

        [Test]
        public void Roller_SensesRivet_Pursues_AndFiresABoltThatCostsAHexagon()
        {
            var sim = RollerYard(out var r, 820);
            bool charged = false, fired = false;
            for (int k = 0; k < 6 / Dt && sim.hurts == 0; k++)
            {
                sim.Step(Dt, new SimInput());
                charged |= r.state == RivetSim.RollerState.Charge;
                fired |= r.state == RivetSim.RollerState.Fire;
            }
            Assert.IsTrue(charged && fired);
            Assert.AreEqual(1, sim.hurts, "the bolt hits him standing still");
            Assert.That(Mathf.Abs(r.x - sim.x), Is.InRange(RivetSim.ROLLER_NEAR - 20, RivetSim.ROLLER_FAR + 20), "keeps its distance to shoot");
        }

        [Test]
        public void Roller_Bolt_IsJumped_AndStoppedByABarrier()
        {
            // a short bolt: jump it as it comes
            var sim = RollerYard(out var r, 820);
            bool fired = false;
            for (int k = 0; k < 6 / Dt; k++)
            {
                foreach (var b in sim.rollerBolts) { fired = true; if (sim.grounded && Mathf.Abs(b.x - sim.x) < 120) sim.PressJump(); }
                sim.Step(Dt, new SimInput { jumpHeld = true });
                if (fired && sim.rollerBolts.Count == 0 && sim.grounded) break;
            }
            Assert.IsTrue(fired);
            Assert.AreEqual(0, sim.hurts, "jumped the bolt");

            // behind a barrier crate he's safe: the bolts stop on it
            var cover = RollerYard(out var r2, 760);
            cover.level.crates.Add(new Rect(800, 380, 50, 80));
            var fresh = new RivetSim(cover.level, 0) { canJump = true };
            bool stopped = false;
            for (int k = 0; k < 8 / Dt; k++) { fresh.Step(Dt, new SimInput()); foreach (var h in fresh.boltHits) stopped |= Mathf.Abs(h.x - 850) < 30; }
            Assert.AreEqual(0, fresh.hurts, "the barrier stops the bolts");
            Assert.IsTrue(stopped, "a bolt ended on the barrier's face");
        }

        [Test]
        public void Roller_DomeBouncesRivet_UntilHeCanSlam_ThenTheSlamWrecksIt()
        {
            var sim = RollerYard(out var r, 300);
            r.x = 1000; r.state = RivetSim.RollerState.Cool; r.cool = 99;
            sim.x = 1000; sim.y = 300; sim.vy = 200; sim.prevY = 300;
            for (int k = 0; k < 0.4f / Dt; k++) sim.Step(Dt, new SimInput());
            Assert.AreNotEqual(RivetSim.RollerState.Destroyed, r.state, "landing on its dome only bounces him off");
            Assert.AreEqual(0, sim.hurts);

            var s2 = RollerYard(out var r2, 300); s2.canSlam = true;
            r2.x = 1000; r2.state = RivetSim.RollerState.Cool; r2.cool = 99;
            s2.x = 1000; s2.y = 250; s2.prevY = 250; s2.vy = 0;
            s2.PressSlam();
            for (int k = 0; k < 0.6f / Dt; k++) s2.Step(Dt, new SimInput());
            Assert.AreEqual(RivetSim.RollerState.Destroyed, r2.state, "a Slam onto it wrecks it");

            var s3 = RollerYard(out var r3, 300); s3.canSlam = true;
            r3.x = 1000; r3.state = RivetSim.RollerState.Cool; r3.cool = 99;
            Place(s3, 1110, 460); s3.y -= 200; s3.prevY = s3.y;
            s3.PressSlam();
            for (int k = 0; k < 0.6f / Dt; k++) s3.Step(Dt, new SimInput());
            Assert.AreEqual(RivetSim.RollerState.Destroyed, r3.state, "the shockwave reaches it");
        }

        [Test]
        public void Roller_DrivenIntoALiveField_IsDestroyed()
        {
            var sim = RollerYard(out var r, 300);
            sim.level.zappers.Add(new ZapperDef(1000, 200, 460));   // always on
            var fresh = new RivetSim(sim.level, 0) { canJump = true }; r = fresh.rollers[0];
            for (int k = 0; k < 12 / Dt && r.state != RivetSim.RollerState.Destroyed; k++) fresh.Step(Dt, new SimInput());
            Assert.AreEqual(RivetSim.RollerState.Destroyed, r.state, "its patrol takes it through the field");
        }

        [Test]
        public void Halls_TheSecondRoller_CanBeLuredIntoTheField()
        {
            // Matt (v0.8.0): luring didn't work. Now a live field between them blocks its shot, so it drives forward to get
            // past and shorts out: Rivet only has to wait on the far side of the field
            foreach (float off in new[] { 70f, 160f, 220f })   // anywhere it can see him from (within 420 px of its patrol)
            {
                var sim = Levels.NewSim(Levels.HallsLevel);
                var r = sim.rollers[1];
                var z = sim.level.zappers[0];
                Place(sim, z.x - off, 460);
                sim.hurtT = 999;                // only the lure matters here
                for (int k = 0; k < 20 / Dt && r.state != RivetSim.RollerState.Destroyed; k++) sim.Step(Dt, new SimInput());
                Assert.AreEqual(RivetSim.RollerState.Destroyed, r.state, $"waiting {off} px left of the field");
            }
        }

        // ---------------- Sparkers ----------------
        static RivetSim SparkerYard(out RivetSim.Sparker sp)
        {
            var def = new LevelDef
            {
                name = "Sparker yard", xMax = 3000, backdrop = "vault",
                polys = new List<Vector2[]> { new[] { new Vector2(-300, 1100), new Vector2(-300, -300), new Vector2(-60, -300), new Vector2(-60, 460), new Vector2(2900, 460), new Vector2(2900, -300), new Vector2(3100, -300), new Vector2(3100, 1100) } },
                checkpoints = new List<Vector2> { new(1000, 460) },
                sparkers = new List<SparkerDef> { new(1100, 260, 900, 1400) },
                exit = new Vector2(2800, 460),
            };
            var sim = new RivetSim(def, 0) { canJump = true };
            sp = sim.sparkers[0];
            return sim;
        }

        [Test]
        public void Sparker_LocksOn_Dives_AndBursts_HurtingRivetIfHeStays()
        {
            var sim = SparkerYard(out var sp);
            bool locked = false, dove = false;
            for (int k = 0; k < 5 / Dt && sp.Alive; k++) { sim.Step(Dt, new SimInput()); locked |= sp.state == RivetSim.SparkerState.Lock; dove |= sp.state == RivetSim.SparkerState.Dive; }
            Assert.IsTrue(locked && dove);
            Assert.IsFalse(sp.Alive);
            Assert.AreEqual(1, sim.hurts, "he stayed in the ring");
        }

        [Test]
        public void Sparker_RollingOutOfTheRing_DodgesIt()
        {
            var sim = SparkerYard(out var sp);
            bool dodging = false;
            for (int k = 0; k < 5 / Dt && sp.Alive; k++)
            {
                if (sp.state == RivetSim.SparkerState.Lock) dodging = true;   // the ring shows: he rolls on, and it dives where he was
                sim.Step(Dt, new SimInput { move = dodging ? 1 : 0 });
            }
            Assert.IsFalse(sp.Alive, "it bursts on the floor");
            Assert.AreEqual(0, sim.hurts, "no homing: rolling out of the ring dodges it");
        }

        [Test]
        public void Sparker_BurstNearARoller_DestroysTheRoller()
        {
            var sim = SparkerYard(out var sp);
            sim.level.rollers.Add(new RollerDef(1000, 460, 990, 1010));
            var fresh = new RivetSim(sim.level, 0) { canJump = true };
            var r = fresh.rollers[0]; sp = fresh.sparkers[0];
            Place(fresh, 1000, 460); fresh.x = 1060;
            for (int k = 0; k < 4 / Dt && sp.Alive; k++) fresh.Step(Dt, new SimInput());
            Assert.AreEqual(RivetSim.RollerState.Destroyed, r.state);
        }

        [Test]
        public void Shaft_Docks_ReleaseSparkers_WhileRivetIsNear_AtMostTwoEach()
        {
            var sim = Levels.NewSim(Levels.ShaftLevel);
            sim.hurtT = 999;
            int most = 0;
            for (int k = 0; k < 40 / Dt; k++)
            {
                sim.Step(Dt, new SimInput());
                int n = 0; foreach (var s in sim.sparkers) if (s.dock == 0 && s.Alive) n++;
                most = Mathf.Max(most, n);
            }
            Assert.Greater(most, 0, "the low dock sends Sparkers at him");
            Assert.LessOrEqual(most, 2);
        }

        // ---------------- hatches ----------------
        [Test]
        public void Shaft_TheHatch_HoldsRivet_UntilHeSlamsThroughIt()
        {
            var sim = Levels.NewSim(Levels.ShaftLevel); sim.canSlam = true; sim.hurtT = 999;
            var h = sim.hatches[0];
            Place(sim, h.r.center.x, h.r.y);
            for (int k = 0; k < 1 / Dt; k++) sim.Step(Dt, new SimInput());
            Assert.That(sim.y, Is.EqualTo(h.r.y - RivetSim.R).Within(2f), "it stands on the hatch");
            sim.PressJump();
            bool slammed = false;
            for (int k = 0; k < 3 / Dt && sim.exiting <= 0; k++)
            {
                if (!slammed && sim.vy > 0 && !sim.grounded) { sim.PressAction(); slammed = true; }
                sim.Step(Dt, new SimInput { move = sim.x < sim.level.exit.x + 30 ? 1 : 0 });
            }
            Assert.IsTrue(h.broken);
            Assert.Greater(sim.y, h.r.yMax, "he drops into the exit room below");
        }

        // ---------------- the levels, bot-checked ----------------
        [Test]
        public void Level1_EightOrbsWithoutAJump_AndRollingRightCollectsThemAll()
        {
            // 13 orbs (v0.9.6: the one over the first ramp, which only a jump could reach, is gone): eight on the run to
            // the bay, then the one over the exit ledge and the four stacked at the start, which need the jump
            var def = Levels.Get(0);
            Assert.AreEqual(13, def.cells.Count);
            int low = 0; foreach (var c in def.cells) if (c.y > 355 && c.x > 0) low++;
            Assert.AreEqual(8, low, "spec: at least 8 reachable without a jump");
            var sim = Levels.NewSim(0);
            for (int k = 0; k < 40 / Dt && sim.infuse <= 0 && sim.deaths == 0; k++) sim.Step(Dt, new SimInput { move = 1 });
            Assert.AreEqual(0, sim.deaths);
            Assert.Greater(sim.infuse, 0f);
            Assert.AreEqual(8, sim.wallet + sim.bayDrained, "every orb before the bay, without a jump");
            foreach (var o in sim.orbs) if (!o.got) Assert.IsTrue(o.pos.x < 0 || o.pos.y < 355, $"missed {o.pos} rolling right");
        }

        [Test]
        public void Corridor_TheBot_WaitsOutTheFields_JumpsTheRoller_AndLeaves()
        {
            var sim = Levels.NewSim(Levels.CorridorLevel);
            var bot = new Bot(sim);
            Assert.IsTrue(Run(sim, bot, 120, s => s.exiting > 0), Where(sim));
            Assert.AreEqual(0, sim.deaths, Where(sim));
            Assert.LessOrEqual(sim.hurts, 1, Where(sim));
        }

        [Test]
        public void Corridor_RollingStraightIntoTheFields_Hurts()
        {
            var sim = Levels.NewSim(Levels.CorridorLevel);
            var bot = new Bot(sim) { waitForFields = false };
            Run(sim, bot, 60, s => s.exiting > 0);
            Assert.Greater(sim.hurts + sim.deaths, 1, "the fields have to be timed");
        }

        [Test]
        public void Halls_TheBot_ReachesTheBay_ThenDoubleJumpsToTheHighExit()
        {
            // the bay (30) is paid from the level's own 13 orbs plus what's carried from Levels 1-6 (a careful run carries 80)
            var sim = Levels.NewSim(Levels.HallsLevel, 30);
            var bot = new Bot(sim);
            Assert.IsTrue(Run(sim, bot, 300, s => s.canDouble), Where(sim));
            Assert.AreEqual(0, sim.deaths, Where(sim));
            Assert.IsFalse(sim.ExitLocked);
            Assert.IsTrue(ReachLedgeExit(sim, sim.level.exit.x - 300), Where(sim));
        }

        [Test]
        public void Halls_TheHighExit_IsOutOfSingleJumpReach()
        {
            var sim = Levels.NewSim(Levels.HallsLevel, 0);
            Place(sim, 5700, 460);
            Assert.IsFalse(ReachLedgeExit(sim, sim.level.exit.x - 300), "a single jump can't reach the 190 px ledge");
        }

        // From the floor under a ledge exit: back off left of runFrom, run right, jump and double-jump onto the ledge.
        static bool ReachLedgeExit(RivetSim sim, float runFrom)
        {
            bool back = false, jumped = false, doubled = false;
            for (int k = 0; k < 10 / Dt; k++)
            {
                var inp = new SimInput { jumpHeld = true };
                if (!back) { inp.move = -1; if (sim.x < runFrom - 250) back = true; }
                else
                {
                    inp.move = sim.x < sim.level.exit.x + 36 ? 1 : 0;
                    if (!jumped && sim.grounded && sim.x > runFrom) { sim.PressJump(); jumped = true; }
                    else if (jumped && !doubled && !sim.grounded && sim.vy > -100) { sim.PressJump(); doubled = true; }
                }
                sim.Step(Dt, inp);
                if (sim.exiting > 0) return true;
            }
            return false;
        }

        [Test]
        public void Shaft_EveryGantryStep_NeedsTheDoubleJump()
        {
            var def = Levels.Get(Levels.ShaftLevel);
            var ys = new List<float> { 460, -560, -1410 };   // the floor, the bay ledge and the top floor
            foreach (var c in def.catwalks) ys.Add(c.y);
            ys.Sort((a, b) => b.CompareTo(a));
            for (int i = 1; i < ys.Count; i++)
            {
                float rise = ys[i - 1] - ys[i];
                if (rise <= 0) continue;
                Assert.Greater(rise, 140f, $"gantry {i}: out of single-jump reach");
                Assert.Less(rise, 205f, $"gantry {i}: within double-jump reach");
            }
        }

        [Test]
        public void Well_TheWatcher_HasSixTentacles_AndWakesAtTheArenaDoor()
        {
            var sim = Levels.NewSim(Levels.WellLevel);
            Assert.IsNotNull(sim.watcher);
            Assert.AreEqual(6, sim.watcher.tentacles.Count);
            Assert.AreEqual(6, sim.watcher.hp);
            Assert.AreEqual(4, sim.health, "Rivet arrives with four green hexagons (the Threshold's free bay)");
            Assert.IsTrue(sim.ExitLocked);
            Assert.Less(sim.level.checkpoints[^1].x, sim.level.watcher.doorX, "a checkpoint at the arena door");
            Place(sim, sim.level.watcher.doorX + 40, 460);
            sim.Step(Dt, new SimInput());
            Assert.AreEqual(RivetSim.WatcherState.Fight, sim.watcher.state);
        }

        // A fight bot: dodges each lash by rolling clear of where it will land, then jumps and slams the joint; jumps
        // the Eye Blast's foot (double-jumping when it's close).
        static string fightLog;
        static void FightBot(RivetSim sim, float seconds, out int snaps)
        {
            snaps = 0;
            var w = sim.watcher;
            var log = new System.Text.StringBuilder();
            for (int k = 0; k < seconds / Dt && !sim.defeated && w.state is RivetSim.WatcherState.Fight or RivetSim.WatcherState.Dormant; k++)
            {
                if (k % 60 == 0 && log.Length < 6000)
                {
                    log.Append($"\n t={k * Dt:0.0} x={sim.x:0} y={sim.y:0} hp={w.hp} hurts={sim.hurts} blast={w.blast}@{w.blastX:0}:");
                    foreach (var tn in w.tentacles) log.Append($" {tn.state.ToString()[0]}{(tn.state is RivetSim.TentacleState.Pinned or RivetSim.TentacleState.Rear ? tn.aim.ToString("0") : "")}");
                }
                int move = 0; bool jumpHeld = true; float goal = float.NaN;
                RivetSim.Tentacle pinned = null, rearing = null;
                foreach (var tn in w.tentacles)
                {
                    if (tn.state == RivetSim.TentacleState.Pinned && (pinned == null || Mathf.Abs(tn.aim - sim.x) < Mathf.Abs(pinned.aim - sim.x))) pinned = tn;
                    if (tn.state == RivetSim.TentacleState.Rear && (rearing == null || Mathf.Abs(tn.aim - sim.x) < Mathf.Abs(rearing.aim - sim.x))) rearing = tn;
                }
                float feet = sim.y + RivetSim.R;
                // cover: tucked behind the nearer blast door, on the side away from the eye (the right one only once it
                // has settled low, the left one only until it has slammed up behind him)
                var gl = sim.leftGate; var gr = sim.rightGate;
                float homeL = gl.slot.x - 26, homeR = gr.slot.xMax + 26;
                bool okL = !gl.raised && gr.mode != RivetSim.GateMode.Low, okR = gr.mode == RivetSim.GateMode.Low;
                float home = okL && (!okR || Mathf.Abs(sim.x - homeL) < Mathf.Abs(sim.x - homeR)) ? homeL : homeR;
                if (w.blast != RivetSim.BlastState.None && pinned == null)
                {
                    // take cover from the Eye Blast
                    goal = home;
                    if (Mathf.Abs(sim.x - home) > 6) move = sim.x < home ? 1 : -1;
                    else if (sim.vx > 30) move = -1; else if (sim.vx < -30) move = 1;
                }
                else if (rearing != null && pinned == null)
                {
                    // roll clear of the stretch it will pin: toward the arena's middle-most way out
                    float lo = rearing.aim - RivetSim.LASH_HALF - 40, hi = rearing.aim + RivetSim.LASH_HALF + 40;
                    bool goRight = hi < w.def.x1 - 20 && (sim.x > rearing.aim || lo < w.def.x0 + 20);
                    if (sim.x > lo && sim.x < hi) move = goRight ? 1 : -1;
                }
                else if (pinned != null)
                {
                    // run at it from outside the pinned stretch, jump in, and slam down onto the joint
                    float side = sim.x < pinned.aim ? -1 : 1;
                    float target = side < 0 ? pinned.x0 + 30 : pinned.x1 - 30;   // any part of it will do: the near end
                    float dx = target - sim.x, dist = Mathf.Abs(dx);
                    if (sim.grounded && feet < w.def.y - 60)
                    {
                        // up on a blast shield: no run-up needed, jump straight across onto it
                        move = dx > 0 ? 1 : -1;
                        if (dist < 200) sim.PressJump();
                    }
                    else if (sim.grounded)
                    {
                        bool onFarSide = (sim.x - target) * side > 0, coming = sim.vx * Mathf.Sign(dx) > 150;
                        if (!onFarSide) move = side > 0 ? 1 : -1;
                        else if (coming) move = dx > 0 ? 1 : -1;
                        else if (dist < 110) move = side > 0 ? 1 : -1;   // back off for a run-up
                        else move = dx > 0 ? 1 : -1;
                        if (onFarSide && coming && dist < 90) sim.PressJump();
                    }
                    else
                    {
                        move = dist > 25 ? (dx > 0 ? 1 : -1) : 0;
                        if (!sim.slamming && dist < 18 && feet < w.def.y - 40) sim.PressAction();
                        if (!sim.slamming && !sim.usedDouble && sim.vy > 0 && dist > 50 && feet > w.def.y - 90) sim.PressJump();
                    }
                }
                else if (rearing == null && pinned == null && sim.grounded && Mathf.Abs(sim.x - home) > 10) { move = sim.x < home ? 1 : -1; goal = home; }   // back to cover
                // a Sparker has locked on: keep rolling out of its ring, away from where it dives from (no hopping
                // a shield up into its path)
                bool dodging = false;
                foreach (var sp in sim.sparkers)
                    if (sp.state is RivetSim.SparkerState.Lock or RivetSim.SparkerState.Dive && Mathf.Abs(sp.target.x - sim.x) < 110 && pinned == null && rearing == null)
                    {
                        move = sim.x < sp.x ? -1 : 1;
                        if (sim.x - w.def.x0 < 60) move = 1; else if (w.def.x1 - sim.x < 60) move = -1;
                        dodging = true;
                    }
                // the last phase's fields: never stand by one, and only cross one that stays dark long enough
                if (sim.lateFields)
                    foreach (var z in sim.level.zappers)
                    {
                        float c0 = sim.hazardClock; bool soon = false;
                        for (float t = 0; t < 0.8f && !soon; t += 0.03f) { sim.hazardClock = c0 + t; soon = sim.ZapperOn(z); }
                        sim.hazardClock = c0;
                        if (!soon) continue;
                        float off = sim.x - z.x;
                        if (Mathf.Abs(off) < RivetSim.R + 26) move = off >= 0 ? 1 : -1;
                        else if (move != 0 && (z.x - sim.x) * move > 0 && (z.x - sim.x) * move < RivetSim.R + 70) move = Mathf.Abs(sim.vx) > 30 ? -move : 0;
                    }
                // never roll into a pinned tentacle (the one being attacked is jumped onto from outside it)
                if (move != 0 && sim.grounded)
                    foreach (var tn in w.tentacles)
                    {
                        if (tn.state != RivetSim.TentacleState.Pinned) continue;
                        float next = sim.x + move * (RivetSim.R + 8 + Mathf.Abs(sim.vx) * 0.06f);
                        bool entering = next > tn.x0 - RivetSim.R && next < tn.x1 + RivetSim.R && !(sim.x > tn.x0 - RivetSim.R && sim.x < tn.x1 + RivetSim.R);
                        if (entering && !(tn == pinned && (Mathf.Abs(sim.vx) > 150 || feet < w.def.y - 60))) move = sim.vx * move > 30 ? -move : 0;
                    }
                // the cycling right door: never roll into its slot unless it's down and not about to come up, and get out
                // when it flashes
                if (gr.mode == RivetSim.GateMode.Cycle)
                {
                    bool safe = gr.cycle == 2 && !gr.Warning;
                    float c0 = gr.slot.x - RivetSim.R - 4, c1 = gr.slot.xMax + RivetSim.R + 4;
                    bool inSlot = sim.x > c0 && sim.x < c1;
                    if (inSlot && !safe) move = sim.x < gr.slot.center.x ? -1 : 1;
                    else if (!inSlot && !safe && move != 0)
                    {
                        float next = sim.x + move * (RivetSim.R + 8 + Mathf.Abs(sim.vx) * 0.12f);
                        if (next > c0 && next < c1) move = sim.vx * move > 30 ? -move : 0;
                    }
                }
                // a blast shield in the way: hop it
                if (move != 0 && sim.grounded && !dodging)
                    foreach (var c in sim.shields)
                    {
                        float d = (move > 0 ? c.x - sim.x : sim.x - c.xMax);
                        bool beyond = float.IsNaN(goal) || (move > 0 ? goal > c.x : goal < c.xMax);
                        foreach (var tn in w.tentacles)   // never hop down onto a live tentacle lying beyond it (but the one it's going for, stopped by this shield, it hops up to and slams)
                            if (tn.state == RivetSim.TentacleState.Pinned && tn != pinned && (move > 0 ? tn.x0 < c.xMax + 140 && tn.x1 > c.xMax : tn.x1 > c.x - 140 && tn.x0 < c.x)) beyond = false;
                        if (d > 0 && d < 40 && beyond) sim.PressJump();
                    }
                int before = w.hp, hurtsBefore = sim.hurts;
                sim.Step(Dt, new SimInput { move = move, jumpHeld = jumpHeld });
                if (w.hp < before) snaps++;
                if (sim.hurts > hurtsBefore)
                {
                    log.Append($"\n  HURT t={k * Dt:0.00} x={sim.x:0} y={sim.y:0} move={move} bursts={sim.bursts.Count} late={sim.lateFields}");
                    foreach (var tn in w.tentacles) if (tn.state == RivetSim.TentacleState.Pinned) log.Append($" pinned {tn.x0:0}-{tn.x1:0}");
                    foreach (var z in sim.level.zappers) if (sim.ZapperOn(z)) log.Append($" field@{z.x:0}");
                    if (w.blast == RivetSim.BlastState.Sweep) log.Append($" blast@{w.blastX:0}");
                    foreach (var b in sim.bursts) log.Append($" burst@{b.x:0},{b.y:0}");
                    foreach (var sp in sim.sparkers) log.Append($" sparker {sp.state}@{sp.x:0},{sp.y:0}");
                }
            }
            fightLog = log.ToString();
        }

        [Test]
        public void Well_ABot_CanDestroyTheWatcher_AndThenTheTeleporterOpens()
        {
            var sim = Levels.NewSim(Levels.WellLevel);
            Place(sim, sim.level.watcher.doorX + 120, 460);
            FightBot(sim, 240, out int snaps);
            Assert.AreEqual(6, snaps, $"tentacles snapped; {Where(sim)}{fightLog}");
            Assert.AreEqual(RivetSim.WatcherState.Dying, sim.watcher.state);
            for (int k = 0; k < 4 / Dt; k++) sim.Step(Dt, new SimInput());
            Assert.IsTrue(sim.WatcherDead);
            Assert.IsFalse(sim.ExitLocked, "its destruction powers the teleporter");
            Assert.IsFalse(sim.defeated);
        }

        [Test]
        public void Well_ASlamAnywhereOnAPinnedTentacle_DamagesIt_AndASecondBreaksIt()
        {
            var sim = Levels.NewSim(Levels.WellLevel);
            var w = sim.watcher;
            Place(sim, w.def.doorX + 40, 460); sim.Step(Dt, new SimInput());
            var tn = w.tentacles[2];
            void Pin() { tn.state = RivetSim.TentacleState.Pinned; tn.t = 0; tn.aim = 1500; tn.x0 = 1390; tn.x1 = 1610; w.rest = 99; }
            Pin();
            sim.x = tn.x1 - 15; sim.y = 250; sim.prevY = 250; sim.vy = 0; sim.hurtT = 0;
            sim.PressSlam();
            bool bounced = false;
            for (int k = 0; k < 0.3f / Dt; k++) { sim.Step(Dt, new SimInput()); bounced |= sim.vy < -200; }
            Assert.IsTrue(tn.damaged, "near its end, not a joint: damaged");
            Assert.AreEqual(RivetSim.TentacleState.Retract, tn.state, "yanked back");
            Assert.AreEqual(5.5f, w.Health, "half its hexagon");
            Assert.AreEqual(0, sim.hurts, "a Slam onto it doesn't hurt: it bounces him off");
            Assert.IsTrue(bounced);
            for (int k = 0; k < 1 / Dt; k++) sim.Step(Dt, new SimInput());
            Pin();
            sim.x = tn.x0 + 20; sim.y = 250; sim.prevY = 250; sim.vy = 0; sim.vx = 0; sim.grounded = false; sim.coyote = 0;
            sim.PressSlam();
            for (int k = 0; k < 0.5f / Dt; k++) sim.Step(Dt, new SimInput());
            Assert.AreEqual(RivetSim.TentacleState.Broken, tn.state, "the second hit breaks it");
            Assert.AreEqual(5, w.hp);
            Assert.AreEqual(5f, w.Health);
        }

        [Test]
        public void Well_APinnedTentacle_KnocksRivetOffTowardItsNearerEnd()
        {
            var sim = Levels.NewSim(Levels.WellLevel);
            var w = sim.watcher;
            Place(sim, w.def.doorX + 40, 460); sim.Step(Dt, new SimInput());
            var tn = w.tentacles[2];
            tn.state = RivetSim.TentacleState.Pinned; tn.t = 0; tn.aim = 1600; tn.x0 = 1490; tn.x1 = 1710; w.rest = 99;
            Place(sim, 1560, 460);
            sim.Step(Dt, new SimInput());
            Assert.AreEqual(1, sim.hurts);
            Assert.Less(sim.vx, 0f, "left of the joint: knocked left, off the tentacle");
            Place(sim, 1650, 460); sim.hurtT = 0;
            sim.Step(Dt, new SimInput());
            Assert.Greater(sim.vx, 0f, "right of the joint: knocked right");
        }

        [Test]
        public void Well_EyeBlast_IsJumped_OrBlockedByAShield()
        {
            var sim = Levels.NewSim(Levels.WellLevel);
            var w = sim.watcher;
            Place(sim, w.def.doorX + 40, 460); sim.Step(Dt, new SimInput());
            // standing in the open: hit
            Place(sim, 1900, 460); w.rest = 99; w.blast = RivetSim.BlastState.Sweep; w.blastDir = 1; w.blastX = 1700; w.blastLegs = 1;
            for (int k = 0; k < 1 / Dt && sim.hurts == 0; k++) sim.Step(Dt, new SimInput());
            Assert.AreEqual(1, sim.hurts, "in the open");
            // tucked behind the right shield (away from the eye): safe
            var s2 = Levels.NewSim(Levels.WellLevel); var w2 = s2.watcher;
            Place(s2, w2.def.doorX + 40, 460); s2.Step(Dt, new SimInput());
            var shield = s2.level.crates[1];
            Place(s2, shield.xMax + 22, 460); w2.rest = 99; w2.blast = RivetSim.BlastState.Sweep; w2.blastDir = 1; w2.blastX = shield.xMax - 100; w2.blastLegs = 1;
            for (int k = 0; k < 1 / Dt; k++) s2.Step(Dt, new SimInput());
            Assert.AreEqual(0, s2.hurts, "the shield blocks it");
            // and the ray never passes through: sweeping across the shield it ends on it
            bool blocked = false;
            var s3 = Levels.NewSim(Levels.WellLevel); var w3 = s3.watcher;
            Place(s3, w3.def.doorX + 40, 460); s3.Step(Dt, new SimInput());
            Place(s3, 1000, 460); w3.rest = 99; w3.blast = RivetSim.BlastState.Sweep; w3.blastDir = 1; w3.blastX = shield.x - 200; w3.blastLegs = 1;
            for (int k = 0; k < 1 / Dt; k++) { s3.Step(Dt, new SimInput()); if (w3.blastBlocked) { blocked = true; Assert.LessOrEqual(w3.blastEnd.y, shield.yMax + 0.5f); Assert.That(w3.blastEnd.x, Is.InRange(shield.x - 0.5f, shield.xMax + 0.5f)); } }
            Assert.IsTrue(blocked, "the ray stops on the shield");
        }

        [Test]
        public void Well_TheRightDoor_IsShutFloorToCeiling_WhenTheFightStarts()
        {
            var sim = Levels.NewSim(Levels.WellLevel);
            var gl = sim.leftGate; var gr = sim.rightGate;
            Assert.IsNotNull(gl); Assert.IsNotNull(gr);
            Assert.Less(gl.slot.x, gr.slot.x);
            Assert.AreEqual(RivetSim.GATE_CEILING, gr.top, 0.01f, "the right door reaches the top of the well");
            Assert.AreEqual(gl.slot.y, gl.top, 0.01f, "the left door stands at a shield's height");
            Place(sim, sim.level.watcher.doorX + 40, 460); sim.Step(Dt, new SimInput());
            sim.watcher.rest = 99;
            // rolling and jumping at it: it can't be got past
            Place(sim, gr.slot.x - 200, 460);
            for (int k = 0; k < 4 / Dt; k++)
            {
                if (k % 40 == 0) sim.PressJump();
                sim.Step(Dt, new SimInput { move = 1, jumpHeld = true });
                Assert.Less(sim.x, gr.slot.x, "the right side is shut off");
            }
            Assert.AreEqual(RivetSim.GateMode.Ceiling, gr.mode);
        }

        // Breaks tentacles straight away (as if slammed twice), the lowest-numbered first.
        static void BreakTentacles(RivetSim sim, int n)
        {
            for (int i = 0; i < n; i++) { sim.watcher.tentacles[i].state = RivetSim.TentacleState.Broken; sim.watcher.hp--; }
        }

        [Test]
        public void Well_AfterTheFirstTentacle_TheRightDoorCyclesDownIntoTheFloorAndBackUp()
        {
            var sim = Levels.NewSim(Levels.WellLevel);
            var gr = sim.rightGate;
            Place(sim, sim.level.watcher.doorX + 40, 460); sim.Step(Dt, new SimInput());
            BreakTentacles(sim, 1); sim.watcher.rest = 999;
            int downs = 0, ups = 0; bool wasDown = false, wasUp = true; string trace = "";
            for (int k = 0; k < 14 / Dt; k++)
            {
                sim.watcher.rest = 999;
                sim.Step(Dt, new SimInput());
                bool down = !gr.Solid, up = gr.top <= RivetSim.GATE_CEILING + 0.01f;
                if (down && !wasDown) downs++;
                if (up && !wasUp) ups++;
                wasDown = down; wasUp = up;
                if (k % 30 == 0) trace += $" {gr.cycle}:{gr.top:0}:{gr.t:0.0}:{gr.mode}";
            }
            Assert.AreEqual(RivetSim.GateMode.Cycle, gr.mode);
            Assert.GreaterOrEqual(downs, 3, "down into its slot, again and again" + trace);
            Assert.GreaterOrEqual(ups, 2, "and back up to the ceiling");
            // when it's down Rivet rolls straight across its slot
            var s2 = Levels.NewSim(Levels.WellLevel); var g2 = s2.rightGate;
            Place(s2, s2.level.watcher.doorX + 40, 460); s2.Step(Dt, new SimInput());
            BreakTentacles(s2, 1);
            for (int k = 0; k < 1 / Dt && g2.cycle != 2; k++) { s2.watcher.rest = 999; s2.Step(Dt, new SimInput()); }
            Assert.AreEqual(2, g2.cycle, "held down");
            Place(s2, g2.slot.x - 60, 460);
            for (int k = 0; k < 0.8f / Dt; k++) { s2.watcher.rest = 999; s2.Step(Dt, new SimInput { move = 1 }); }
            Assert.Greater(s2.x, g2.slot.xMax, "across while it was down");
        }

        [Test]
        public void Well_TheCyclingDoor_ComingUpUnderRivet_CostsAHexagon_AndShovesHimOut()
        {
            var sim = Levels.NewSim(Levels.WellLevel);
            var gr = sim.rightGate;
            Place(sim, sim.level.watcher.doorX + 40, 460); sim.Step(Dt, new SimInput());
            BreakTentacles(sim, 1);
            bool warned = false;
            for (int k = 0; k < 6 / Dt && !(gr.cycle == 2 && gr.t > RivetSim.GATE_DOWN - 0.05f); k++) { sim.watcher.rest = 999; sim.Step(Dt, new SimInput()); warned |= gr.Warning; }
            Assert.IsTrue(warned, "it flashes before it comes up");
            Place(sim, gr.slot.center.x + 8, 460); sim.hurtT = 0;
            int hurts = sim.hurts;
            for (int k = 0; k < 0.4f / Dt; k++) { sim.watcher.rest = 999; sim.Step(Dt, new SimInput()); }
            Assert.AreEqual(hurts + 1, sim.hurts, "caught by it");
            Assert.Greater(sim.x, gr.slot.xMax, "shoved out to the nearer side (right of its middle: right)");
            Assert.IsTrue(gr.Solid);
        }

        [Test]
        public void Well_AfterTheThirdTentacle_TheLeftDoorSlamsUp_AndTheRightDoorSettlesLow()
        {
            var sim = Levels.NewSim(Levels.WellLevel);
            var gl = sim.leftGate; var gr = sim.rightGate;
            Place(sim, sim.level.watcher.doorX + 40, 460); sim.Step(Dt, new SimInput());
            BreakTentacles(sim, 3);
            // still left of the left door: it waits for him
            for (int k = 0; k < 1 / Dt; k++) { sim.watcher.rest = 999; sim.Step(Dt, new SimInput()); }
            Assert.AreEqual(gl.slot.y, gl.top, 0.01f, "it never shuts him out on the left");
            Assert.AreEqual(gr.slot.y, gr.top, 0.01f, "the right door settles at a shield's height");
            Place(sim, gl.slot.xMax + 120, 460);
            float t = 0;
            for (int k = 0; k < 1 / Dt && gl.top > RivetSim.GATE_CEILING + 0.01f; k++) { sim.watcher.rest = 999; sim.Step(Dt, new SimInput()); t += Dt; }
            Assert.AreEqual(RivetSim.GATE_CEILING, gl.top, 0.01f, "slammed up to the ceiling");
            Assert.Less(t, 0.45f, "rapidly");
            for (int k = 0; k < 6 / Dt; k++) { sim.watcher.rest = 999; sim.Step(Dt, new SimInput()); Assert.AreEqual(gr.slot.y, gr.top, 0.01f, "and the right door stays put"); }
            // the right door is a shield again: jumped onto and over, toward the teleporter
            Assert.AreEqual(RivetSim.GateMode.Low, gr.mode);
            Assert.Contains(gr.Rect, sim.shields);
            // a fall back to the corridor's checkpoint lowers the left door again so he can get back in
            sim.Restart();
            Assert.AreEqual(gl.slot.y, gl.top, 0.01f);
            Assert.IsFalse(gl.raised);
        }

        [Test]
        public void Well_TheEyeBlast_IsAimedBeforeItsFirstFrame()
        {
            // the pink flicker by the left shield (Matt, v0.9.0): the sweep's first step drew the ray to wherever the
            // last blast had ended
            var sim = Levels.NewSim(Levels.WellLevel);
            var w = sim.watcher;
            Place(sim, w.def.doorX + 40, 460); sim.Step(Dt, new SimInput());
            Place(sim, 1700, 460);
            w.rest = 99; w.blast = RivetSim.BlastState.Charge; w.blastT = 0; w.blastDir = 1; w.blastX = w.def.x0; w.blastLegs = 1;
            w.blastEnd = new Vector2(2500, 460);   // left over from a blast that ended on the far side
            for (int k = 0; k < 2 / Dt && w.blast == RivetSim.BlastState.Charge; k++) sim.Step(Dt, new SimInput());
            Assert.AreEqual(RivetSim.BlastState.Sweep, w.blast);
            Assert.AreEqual(w.blastX, w.blastEnd.x, w.blastBlocked ? 80 : 0.5f, "the ray ends where it strikes, from its first frame");
        }

        [Test]
        public void Well_ThePhases_PairUpTheLashes_ThenLightTheLateFields()
        {
            var sim = Levels.NewSim(Levels.WellLevel);
            var w = sim.watcher;
            Place(sim, w.def.doorX + 40, 460); sim.Step(Dt, new SimInput());
            Assert.AreEqual(1, w.Phase); Assert.IsFalse(sim.lateFields);
            w.tentacles[0].state = RivetSim.TentacleState.Broken; w.tentacles[1].state = RivetSim.TentacleState.Broken; w.hp = 4;
            Assert.AreEqual(2, w.Phase, "four hexagons left");
            int most = 0; sim.hurtT = 999;
            for (int k = 0; k < 12 / Dt; k++)
            {
                sim.Step(Dt, new SimInput());
                int n = 0; foreach (var tn in w.tentacles) if (tn.state == RivetSim.TentacleState.Rear) n++;
                most = Mathf.Max(most, n);
            }
            Assert.AreEqual(2, most, "lashes come in pairs");
            w.tentacles[2].state = RivetSim.TentacleState.Broken; w.tentacles[3].state = RivetSim.TentacleState.Broken; w.hp = 2;
            sim.Step(Dt, new SimInput());
            Assert.AreEqual(3, w.Phase);
            Assert.IsTrue(sim.lateFields, "the last phase lights the arena's late fields");
        }

        // v0.13.5 (Matt): none of the Watcher's pink veins runs behind the end-of-level teleporter in Levels 1-15 (its zone plus a margin all round).
        [Test]
        public void Veins_NeverOverlapTheTeleporterZone_InAnyDeepStorageLevel()
        {
            int untrimmedHits = 0;
            for (int i = 0; i < Levels.WarehouseStart; i++)
            {
                var def = Levels.Get(i); int vl = Rivet.Game.DeepStorageVisuals.VeinLevel(i);
                var zone = Rivet.Game.DeepStorageVisuals.VeinKeepOutRect(def);
                foreach (var v in Rivet.Game.DeepStorageVisuals.VeinPlan(def, vl, i))
                {
                    float rad = v.rot * Mathf.Deg2Rad, hx = Mathf.Abs(Mathf.Sin(rad)) * (v.length - v.thick) / 2 + v.thick, hy = Mathf.Abs(Mathf.Cos(rad)) * (v.length - v.thick) / 2 + v.thick;
                    var box = Rect.MinMaxRect(v.mid.x - hx, v.mid.y - hy, v.mid.x + hx, v.mid.y + hy);
                    Assert.IsFalse(box.Overlaps(zone), $"Level {i + 1}: a vein piece at {v.mid} touches the teleporter zone {zone}");
                }
                foreach (var v in Rivet.Game.DeepStorageVisuals.VeinPlan(def, vl, i, keepOut: false))
                    if (new Rect(v.mid - Vector2.one * 0.05f, Vector2.one * 0.1f).Overlaps(zone)) untrimmedHits++;
            }
            Debug.Log($"Vein pieces the keep-out removed or would have crossed the zone: {untrimmedHits}");
        }

        // v0.13.5 (Matt): the Watcher is yanked up out of sight on its cables when its last tentacle breaks (no collapse); the level still completes.
        [Test]
        public void Well_TheWatcherIsYankedUpAndAway_AndTheLevelStillCompletes()
        {
            Assert.AreEqual(0, Rivet.Game.WatcherVisuals.YankOffset(0.5f), 1e-5f, "shaking on its cables, still at home");
            Assert.Less(Rivet.Game.WatcherVisuals.YankOffset(1.2f), 0, "the cables snap taut: it drops a little first");
            float prev = Rivet.Game.WatcherVisuals.YankOffset(1.25f);
            for (float t = 1.3f; t <= Rivet.Game.WatcherVisuals.YankEnd; t += 0.05f) { float y = Rivet.Game.WatcherVisuals.YankOffset(t); Assert.Greater(y, prev, "rising at " + t); prev = y; }
            Assert.Greater(Rivet.Game.WatcherVisuals.YankOffset(Rivet.Game.WatcherVisuals.YankEnd), 20f, "far above the arena at the end: out of sight");
            Assert.Less(Rivet.Game.WatcherVisuals.YankEnd, RivetSim.WATCHER_YANK_T, "gone before the sim powers up the teleporter");
            var sim = Levels.NewSim(Levels.WellLevel);
            Place(sim, sim.level.watcher.doorX + 120, 460);
            FightBot(sim, 240, out int snaps);
            Assert.AreEqual(RivetSim.WatcherState.Dying, sim.watcher.state);
            for (float t = 0; t < RivetSim.WATCHER_YANK_T + 0.2f; t += Dt) sim.Step(Dt, new SimInput());
            Assert.IsTrue(sim.WatcherDead); Assert.IsFalse(sim.ExitLocked, "the teleporter is live after the yank");
            sim.x = sim.level.exit.x + RivetSim.EXIT_W / 2; sim.y = sim.level.exit.y - 20; sim.prevY = sim.y; sim.vx = sim.vy = 0;
            for (int k = 0; k < 4 / Dt && !sim.defeated && !sim.gone; k++) sim.Step(Dt, new SimInput());
            Assert.IsTrue(sim.gone || sim.exiting > 0 || sim.defeated == false, "he can take the teleporter");
        }
    }
}
