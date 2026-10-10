using System.Collections.Generic;
using UnityEngine;

namespace Rivet.Sim
{
    // Built-in levels, transcribed from Docs/Rivet_ The Abandoned Warehouse.html (LEVELS array).
    public static class Levels
    {
        public const float FB = 1100f; // floor-bottom: polygon vertices this low are off-screen fill

        static Vector2[] P(params float[] xy)
        {
            var pts = new Vector2[xy.Length / 2];
            for (int i = 0; i < pts.Length; i++) pts[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]);
            return pts;
        }

        public static int Count => 1;

        public static LevelDef Get(int i) => i switch
        {
            0 => LoadingFloor(),
            _ => throw new System.ArgumentOutOfRangeException(nameof(i)),
        };

        static LevelDef LoadingFloor() => new LevelDef
        {
            name = "The Loading Floor",
            xMax = 5900,
            noJump = true,
            requires = "jump",
            polys = new List<Vector2[]>
            {
                P(-300,FB, -300,-300, -60,-300, -60,460, 1750,460, 1750,FB),
                P(1870,FB, 1870,460, 3200,460, 3200,FB),
                P(3340,FB, 3340,460, 4650,460, 4650,FB),
                P(4775,FB, 4775,460, 5880,460, 5880,392, 5800,392, 5800,-300, 6100,-300, 6100,FB),
                P(5660,370, 5660,350, 5800,350, 5800,370),
            },
            ramps = new List<Ramp> { new(790, 940, 45), new(1600, 1750, 72), new(3040, 3200, 78), new(4490, 4650, 82) },
            pits = new List<Vector2> { new(1750, 1870), new(3200, 3340), new(4650, 4775) },
            cubby = new Cubby { x0 = 5800, x1 = 5880, top = 392, floor = 460, grants = "jump", cost = 6 },
            signs = new List<Sign>
            {
                new(250, 300, "ROLL  ◀  ▶"),
                new(1430, 290, "BUILD SPEED. RAMPS LAUNCH."),
                new(5560, 420, "CHARGING BAY ▶"),
                new(5490, 300, "JUMP  ▲", true, "JUMP  (A)"),
            },
            cells = new List<Vector2>
            {
                new(865,385), new(1815,370), new(2700,420), new(3270,360), new(4150,420), new(4712,360),
                new(5250,420), new(5670,320), new(-40,380), new(-40,320), new(-40,350), new(-40,290),
            },
            checkpoints = new List<Vector2> { new(60, 460), new(2300, 460), new(3770, 460), new(4940, 460) },
            exit = new Vector2(5705, 350),
            skylights = new List<Vector2Int> { new(180,0), new(820,1), new(1460,0), new(2100,1), new(2740,0), new(3380,1), new(4020,0), new(4660,1), new(5300,0), new(5680,1) },
            lamps = new List<Vector2> { new(2500, 170), new(4300, 180) },
        };
    }
}
