using System.Collections.Generic;
using UnityEngine;

namespace Rivet.Sim
{
    // Challenge Mode courses, generated exactly as the prototype builds them (makeLongAcidHall / makeAcidRun).
    public static class Challenges
    {
        const float FB = Levels.FB;

        public static int Count => 2;

        public static LevelDef Get(int i) => i switch
        {
            0 => AcidHallTrial(),
            1 => AcidRun(),
            _ => throw new System.ArgumentOutOfRangeException(nameof(i)),
        };

        public static RivetSim NewSim(LevelDef def, int wallet = 0) => new RivetSim(def, wallet, def.powerMagnet, def.powerDouble) { canJump = def.powerJump };

        static Vector2[] P(params float[] xy)
        {
            var pts = new Vector2[xy.Length / 2];
            for (int i = 0; i < pts.Length; i++) pts[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]);
            return pts;
        }

        static Vector3 Acid(float x0, float x1) => new(x0, x1, RivetSim.TOX);

        // The Acid Hall, twice as long: Level 5's crossing repeated after its old exit platform, which becomes a rest stop.
        static LevelDef AcidHallTrial()
        {
            var a = Levels.Get(Levels.WarehouseStart + 5);   // The Acid Hall
            const float S = 4620;
            var def = new LevelDef
            {
                id = "acid-hall-trial", name = "Acid Hall Time Trial", challenge = true,
                blurb = "The Acid Hall, twice as long. Cross it as fast as you can.",
                powerJump = true, powerMagnet = true, powerDouble = false,
                xMax = 10080, camMin = 40,
                polys = new List<Vector2[]>
                {
                    P(-300,FB, -300,-300, -60,-300, -60,460, 420,460, 420,FB),
                    P(2400,FB, 2400,430, 2560,430, 2560,FB),
                    P(4600,FB, 4600,460, 5040,460, 5040,FB),
                    P(2400+S,FB, 2400+S,430, 2560+S,430, 2560+S,FB),
                    P(9220,FB, 9220,460, 10020,460, 10020,-300, 10300,-300, 10300,FB),
                },
                toxic = new List<Vector3> { Acid(420, 2400), Acid(2560, 4600), Acid(420 + S, 2400 + S), Acid(2560 + S, 9220) },
                barrels = new List<Vector2> { new(330, 460), new(4700, 460), new(9320, 460) },
                checkpoints = new List<Vector2> { new(60, 460), new(2480, 430), new(4680, 460), new(2480 + S, 430), new(9300, 460) },
                exit = new Vector2(9820, 460),
            };
            def.chains.AddRange(a.chains);
            foreach (var c in a.chains) def.chains.Add(new ChainDef(c.x + S, c.len, c.ay));
            def.signs.Add(new Sign(40, 205, "TIME TRIAL: REACH THE FAR SIDE"));
            def.signs.AddRange(a.signs);
            foreach (var s in a.skylights) def.skylights.Add(s);
            foreach (var s in a.skylights) if (s.x + S < 9900) def.skylights.Add(new Vector2Int((int)(s.x + S), s.y));
            def.lamps.AddRange(a.lamps);
            foreach (var l in a.lamps) def.lamps.Add(new Vector2(l.x + S, l.y));
            return def;
        }

        // A flat sprint over acid, jump only: big single pits (full jumps) alternate with runs of stepping stones
        // (110-130 px pits on 140-150 px strips) that only short, tapped hops can land on.
        static LevelDef AcidRun()
        {
            List<Vector2> Stones(int n, float pit, float strip, float end)
            {
                var a = new List<Vector2>();
                for (int i = 0; i < n; i++) a.Add(new Vector2(pit + (i * 7 % 3) * 10, strip - (i * 5 % 2) * 10));
                a[^1] = new Vector2(a[^1].x, end);
                return a;
            }
            var seq = new List<Vector2> { new(120, 300) };
            seq.AddRange(Stones(3, 110, 150, 300)); seq.Add(new Vector2(180, 300));
            seq.AddRange(Stones(4, 110, 150, 300)); seq.Add(new Vector2(200, 300));
            seq.AddRange(Stones(5, 110, 150, 300)); seq.Add(new Vector2(210, 300));
            seq.AddRange(Stones(5, 120, 140, 300)); seq.Add(new Vector2(220, 300));
            seq.AddRange(Stones(4, 120, 140, 0));

            var ground = new List<Vector2> { new(-60, 600) };
            var toxic = new List<Vector3>();
            float x = 600;
            foreach (var step in seq)
            {
                float pit = step.x, run = step.y;
                if (x + pit > 9300) break;
                toxic.Add(new Vector3(x, x + pit, RivetSim.TOX)); x += pit;
                if (run > 0) { ground.Add(new Vector2(x, x + run)); x += run; }
            }
            float endX = x;
            ground.Add(new Vector2(endX, 10020));

            var polys = new List<Vector2[]> { P(-300, FB, -300, -300, -60, -300, -60, 460, ground[0].y, 460, ground[0].y, FB) };
            for (int i = 1; i < ground.Count - 1; i++) polys.Add(P(ground[i].x, FB, ground[i].x, 460, ground[i].y, 460, ground[i].y, FB));
            polys.Add(P(endX, FB, endX, 460, 10020, 460, 10020, -300, 10300, -300, 10300, FB));

            // checkpoints only on full-length strips, so a respawn always has a run-up
            var cps = new List<Vector2> { new(60, 460) };
            float nextCp = 2200;
            for (int i = 1; i < ground.Count - 1; i++)
            {
                var g = ground[i];
                if (g.x >= nextCp && g.y - g.x >= 290) { cps.Add(new Vector2(g.x + 60, 460)); nextCp = g.x + 1800; }
            }
            cps.Add(new Vector2(endX + 80, 460));

            var sky = new List<Vector2Int>();
            for (int sx = 300; sx < 9900; sx += 650) sky.Add(new Vector2Int(sx, (sx / 650) % 2));
            var lamps = new List<Vector2>();
            for (int lx = 1400; lx < 9800; lx += 2100) lamps.Add(new Vector2(lx, 170));

            return new LevelDef
            {
                id = "acid-run-v2", name = "Acid Run", challenge = true,
                blurb = "A long flat sprint over acid pits. Roll and jump only.",
                powerJump = true, powerMagnet = false, powerDouble = false,
                xMax = 10080, camMin = 40,
                polys = polys, toxic = toxic,
                signs = new List<Sign> { new(40, 300, "ROLL AND JUMP: REACH THE FAR SIDE") },
                barrels = new List<Vector2> { new(440, 460), new(endX + 200, 460) },
                checkpoints = cps, exit = new Vector2(9820, 460), skylights = sky, lamps = lamps,
            };
        }

        // Times are shown in whole hundredths (an old rounding bug showed 19.90 as 19.89).
        public static string Clock(float t)
        {
            int c = Mathf.FloorToInt(t * 100 + 1e-4f);
            return $"{c / 6000:00}:{c / 100 % 60:00}.{c % 100:00}";
        }
    }
}
