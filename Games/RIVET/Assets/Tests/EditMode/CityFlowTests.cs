using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Rivet.Sim;
using UnityEngine;

namespace Rivet.Tests
{
    // The city flow retune (Matt, 2026-11-25; Docs/Reviews/City_Flow_Review_v1.md): orbs sit where a roll or a natural jump collects them,
    // and encounters are spaced so Rivet can keep moving. These checks hold for Levels 28-41 (Level 27 keeps its own layout).
    public class CityFlowTests
    {
        const float Dt = RivetSim.STEP;
        static readonly int[] Flow = { 27, 28, 29, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 40 };   // indices: Levels 28-41

        // ---- the rolling bot: holds right, jumps only for a gap or a wall (no extra hops, no double jump), never stops ----
        static int Collected(int index, float speedBoost)
        {
            var sim = Levels.NewSim(index);
            sim.debrisOff = true; sim.scampers.Clear(); sim.flingers.Clear(); sim.loaders.Clear();
            sim.canDouble = false; sim.canGlide = false;
            for (int k = 0; k < 150 / Dt && !sim.gone && sim.exiting <= 0 && !sim.defeated; k++)
            {
                sim.events.Clear();
                var inp = new SimInput { move = 1 };
                if (sim.grounded)
                {
                    float floor = sim.y + RivetSim.R;
                    bool gap = sim.FloorBelow(sim.x + 70, floor - 5) > floor + 40;
                    bool wall = sim.FloorBelow(sim.x + 60, floor - 300) < floor - 12;
                    if (gap || wall) sim.PressJump();
                }
                inp.jumpHeld = true;   // held, like the other bots: a full-height jump
                sim.Step(Dt, inp);
            }
            return sim.orbs.Count(o => o.got);
        }

        [TestCaseSource(nameof(Flow))]
        public void ARollingBot_CollectsAtLeastTwelveOfTwentyOrbs_WithoutStopping(int index)
        {
            if (index == Levels.BurningBlocksLevel) Assert.Ignore("the Burning Blocks needs Glide over its long gaps (ActTwoTests.Level36)");
            int got = Collected(index, 0);
            Assert.GreaterOrEqual(got, 12, $"Level {index + 1}: only {got} of 20 orbs on the running line");
        }

        // ---- encounters ----
        struct Enc { public float c, x0, x1, y; public string kind; public int n; }

        static List<Enc> Encounters(LevelDef d)
        {
            var list = new List<Enc>();
            foreach (var g in d.scampers.Where(s => s.kind != ScamperDef.Lookout).GroupBy(s => (s.x0, s.x1, s.y)))
                list.Add(new Enc { c = (g.Key.x0 + g.Key.x1) / 2, x0 = g.Key.x0, x1 = g.Key.x1, y = g.Key.y, kind = "pack", n = g.Count() });
            foreach (var f in d.flingers) list.Add(new Enc { c = f.x, x0 = f.x0, x1 = f.x1, y = f.y, kind = "flinger", n = 1 });
            foreach (var l in d.loaders) list.Add(new Enc { c = l.x, x0 = l.x0, x1 = l.x1, y = l.y, kind = "loader", n = 1 });
            return list.OrderBy(e => e.c).ToList();
        }

        [TestCaseSource(nameof(Flow))]
        public void Encounters_AreAtLeastSevenHundredPixelsApart(int index)
        {
            var e = Encounters(Levels.Get(index));
            for (int i = 0; i + 1 < e.Count; i++)
                Assert.GreaterOrEqual(e[i + 1].c - e[i].c, 700, $"Level {index + 1}: {e[i].kind} at {e[i].c} and {e[i + 1].kind} at {e[i + 1].c}");
        }

        [TestCaseSource(nameof(Flow))]
        public void NoFlingerStandsInsideAPackStrip(int index)
        {
            var e = Encounters(Levels.Get(index));
            foreach (var f in e.Where(x => x.kind == "flinger"))
                foreach (var p in e.Where(x => x.kind == "pack"))
                    Assert.IsFalse(f.x0 < p.x1 && p.x0 < f.x1, $"Level {index + 1}: the Flinger strip {f.x0}-{f.x1} overlaps the pack strip {p.x0}-{p.x1}");
        }

        // the far lip of every gap is followed by 300 px with no encounter strip starting in it
        [TestCaseSource(nameof(Flow))]
        public void ALandingIsClearFor300Px(int index)
        {
            var d = Levels.Get(index); var sim = Levels.NewSim(index);
            var lips = new List<float>();
            bool inGap = false;
            for (float x = 0; x < d.exit.x; x += 10)
            {
                bool has = sim.FloorBelow(x, 100) < 700;
                if (!has) inGap = true; else if (inGap) { lips.Add(x); inGap = false; }
            }
            foreach (var lip in lips)
                foreach (var e in Encounters(d))
                    Assert.IsFalse(e.x0 >= lip - 1 && e.x0 < lip + 300 - 1, $"Level {index + 1}: a {e.kind} strip starts at {e.x0}, {e.x0 - lip:0} px after the landing at {lip}");
        }

        // Matt (2026-11-25): more Scampers in every pack, escalating across the act, so lingering is the danger. The first Scamper of Levels 27 and 28 stays a lone tutorial.
        [TestCaseSource(nameof(Flow))]
        public void PacksAreBig_AndReinforcementsComeInOnTheBiggerOnes(int index)
        {
            var d = Levels.Get(index);
            var packs = d.scampers.Where(s => s.kind != ScamperDef.Lookout).GroupBy(s => (s.x0, s.x1, s.y)).OrderBy(g => g.Key.x0).Select(g => new { total = g.Count(), reserve = g.Count(s => s.reserve), len = g.Key.x1 - g.Key.x0, climbers = g.Any(s => s.kind == ScamperDef.Climber) }).ToList();
            Assert.GreaterOrEqual(packs.Max(p => p.total), index >= 35 ? 9 : 6, $"Level {index + 1}: the biggest pack");
            Assert.GreaterOrEqual(packs.Sum(p => p.total), index >= 35 && index <= 39 ? 15 : 10, $"Level {index + 1}: Scampers in all");
            foreach (var p in packs.Where(p => p.total >= 5 && !p.climbers)) Assert.GreaterOrEqual(p.reserve, 2, $"Level {index + 1}: a pack of {p.total} has reinforcements");
            foreach (var p in packs) Assert.LessOrEqual(p.total, 10, $"Level {index + 1}: no pack over 10");
            foreach (var p in packs) Assert.GreaterOrEqual(p.len, 40 * (p.total - p.reserve), $"Level {index + 1}: the strip fits the Scampers standing on it");
            if (index >= 28) Assert.GreaterOrEqual(packs.Last().total, packs.First(x => x.total > 1).total, $"Level {index + 1}: the last pack is not smaller than the first");
        }

        [TestCaseSource(nameof(Flow))]
        public void EveryLevelStillHasTwentyOrbs_AndOneHiddenAboveTheRunningLine(int index)
        {
            var d = Levels.Get(index);
            Assert.AreEqual(20, d.cells.Count);
            Assert.IsTrue(d.cells.Any(c => c.y <= 300), $"Level {index + 1}: an optional high orb remains");
        }
    }
}
