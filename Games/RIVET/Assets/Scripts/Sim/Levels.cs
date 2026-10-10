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

        public static int Count => 7;

        public static LevelDef Get(int i) => i switch
        {
            0 => LoadingFloor(),
            1 => AbandonedWarehouse(),
            2 => FreightLifts(),
            3 => ChemicalVats(),
            4 => AcidHall(),
            5 => SinkingLifts(),
            6 => RottingGantries(),
            _ => throw new System.ArgumentOutOfRangeException(nameof(i)),
        };

        // Powers a level starts with: whatever earlier levels' charging bays grant (prototype beginLevel).
        public static (bool magnet, bool dbl) PowersBefore(int i)
        {
            bool magnet = false, dbl = false;
            for (int k = 0; k < i; k++)
            {
                var c = Get(k).cubby;
                if (c == null) continue;
                if (c.grants == "magnet") magnet = true;
                if (c.grants == "double") dbl = true;
            }
            return (magnet, dbl);
        }

        static Vector3 Acid(float x0, float x1) => new(x0, x1, RivetSim.TOX);

        static LevelDef AbandonedWarehouse() => new LevelDef
        {
            name = "The Abandoned Warehouse",
            xMax = 6680,
            polys = new List<Vector2[]>
            {
                P(-300,FB, -300,-300, -60,-300, -60,460, 600,460, 900,340, 1200,340, 1400,460, 1700,460, 1700,FB),
                P(1850,FB, 1850,460, 2250,460, 2450,360, 2650,360, 2650,FB),
                P(3800,FB, 3800,400, 4200,400, 4500,260, 4700,260, 4700,460, 5200,460, 5200,FB),
                P(5850,FB, 5850,460, 6600,460, 6600,-300, 6900,-300, 6900,FB),
            },
            crates = new List<Rect> { new(300,410,80,50), new(2040,420,60,40), new(2052,380,40,40), new(4900,410,70,50), new(6100,425,50,35) },
            catwalks = new List<CatwalkDef>
            {
                new(960,230,180,true), new(2750,330,160,false), new(2980,290,140,true), new(3180,250,160,false),
                new(3400,300,140,true), new(3600,340,160,false), new(5300,420,120,true), new(5480,380,120,true), new(5660,420,120,false),
            },
            cells = new List<Vector2>
            {
                new(340,368), new(760,380), new(1050,290), new(1050,185), new(1550,410), new(1775,380), new(2100,330), new(2830,285), new(3050,245),
                new(3260,205), new(3470,255), new(3680,295), new(4350,270), new(4600,205), new(4935,370), new(5360,375), new(5540,335), new(5720,375), new(6250,410),
            },
            checkpoints = new List<Vector2> { new(60,460), new(1920,460), new(3880,400), new(5930,460) },
            exit = new Vector2(6450, 460),
            skylights = new List<Vector2Int> { new(140,0), new(760,1), new(1420,0), new(2200,1), new(2900,1), new(3550,0), new(4300,1), new(5000,0), new(5650,1), new(6250,0) },
            lamps = new List<Vector2> { new(2350,170), new(4850,180), new(6180,165) },
        };

        static LevelDef FreightLifts() => new LevelDef
        {
            name = "The Freight Lifts",
            xMax = 6180,
            polys = new List<Vector2[]>
            {
                P(-300,FB, -300,-300, -60,-300, -60,460, 700,460, 900,380, 1100,380, 1100,FB),
                P(1400,FB, 1400,240, 1700,240, 2000,460, 2400,460, 2400,FB),
                P(3300,FB, 3300,420, 3720,420, 3720,FB),
                P(3900,FB, 3900,175, 4300,175, 4600,340, 4800,340, 4800,FB),
                P(5160,FB, 5160,460, 5500,460, 5700,380, 6100,380, 6100,-300, 6400,-300, 6400,FB),
            },
            crates = new List<Rect> { new(450,420,50,40), new(3480,380,60,40), new(5300,420,50,40) },
            catwalks = new List<CatwalkDef> { new(2660,330,130,false), new(3080,370,120,true) },
            lifts = new List<LiftDef>
            {
                new(1170,110,480,230,5), new(2480,100,470,300,4.5f), new(2860,100,250,480,4.5f), new(3750,110,480,175,6), new(4880,120,340,500,5),
            },
            toxic = new List<Vector3> { Acid(1100,1400), Acid(2400,3300), Acid(3720,3900), Acid(4800,5160) },
            barrels = new List<Vector2> { new(940,380), new(2220,460), new(3640,420), new(4760,340), new(5420,460) },
            cells = new List<Vector2>
            {
                new(400,420), new(800,340), new(1000,330), new(1225,190), new(1550,200), new(2530,260), new(2725,290), new(2910,210), new(3140,330), new(3510,340),
                new(3805,140), new(4100,130), new(4700,300), new(4940,300), new(5330,380), new(5850,340), new(2320,390), new(2120,390), new(1960,410), new(1750,260),
            },
            checkpoints = new List<Vector2> { new(60,460), new(1480,240), new(3380,420), new(5220,460) },
            exit = new Vector2(5960, 380),
            skylights = new List<Vector2Int> { new(150,0), new(700,1), new(1300,0), new(1900,1), new(2550,1), new(3150,0), new(3800,1), new(4450,0), new(5050,1), new(5700,0) },
            lamps = new List<Vector2> { new(2700,180), new(4420,110), new(5350,170) },
        };

        static LevelDef AcidHall() => new LevelDef
        {
            name = "The Acid Hall",
            xMax = 5040,
            camMin = 40,
            polys = new List<Vector2[]>
            {
                P(-300,FB, -300,-300, -60,-300, -60,460, 420,460, 420,FB),
                P(2400,FB, 2400,430, 2560,430, 2560,FB),
                P(4600,FB, 4600,460, 5040,460, 5040,-300, 5300,-300, 5300,FB),
            },
            toxic = new List<Vector3> { Acid(420,2400), Acid(2560,4600) },
            chains = new List<ChainDef>
            {
                new(580,270), new(920,250), new(1260,280), new(1600,245), new(1940,270), new(2250,250),
                new(2720,260), new(3060,250), new(3400,280), new(3740,250), new(4080,270), new(4420,250),
            },
            signs = new List<Sign>
            {
                new(40, 250, "JUMP, THEN SPACE: LATCH ON", false, "JUMP (A), THEN X: LATCH ON"),
                new(40, 295, "▲▼ CLIMB   ◀▶ SWING", false, "LEFT STICK: CLIMB AND SWING"),
                new(40, 340, "SPACE: LET GO", false, "A: LET GO"),
            },
            barrels = new List<Vector2> { new(330,460), new(4700,460) },
            cells = new List<Vector2>
            {
                new(750,200), new(1090,190), new(1430,210), new(1770,190), new(2100,200), new(2480,380),
                new(2890,200), new(3230,190), new(3570,210), new(3910,190), new(4250,200), new(4800,420),
            },
            checkpoints = new List<Vector2> { new(60,460), new(2480,430), new(4680,460) },
            exit = new Vector2(4900, 460),
            skylights = new List<Vector2Int> { new(300,1), new(800,0), new(1300,1), new(1800,0), new(2300,1), new(2800,1), new(3300,0), new(3800,1), new(4300,0), new(4800,1) },
            lamps = new List<Vector2> { new(2480,200), new(4750,180) },
        };

        static LevelDef SinkingLifts() => new LevelDef
        {
            name = "The Sinking Lifts",
            xMax = 5290,
            camMin = 40,
            polys = new List<Vector2[]>
            {
                P(-300,FB, -300,-300, -60,-300, -60,460, 420,460, 420,FB),
                P(2300,FB, 2300,430, 2460,430, 2460,FB),
                P(4850,FB, 4850,460, 5290,460, 5290,-300, 5550,-300, 5550,FB),
            },
            toxic = new List<Vector3> { Acid(420,2300), Acid(2460,4850) },
            chains = new List<ChainDef> { new(770,260), new(1100,250), new(1780,260), new(2140,250), new(3250,270), new(3580,250), new(4050,270), new(4390,250) },
            lifts = new List<LiftDef>
            {
                new(510,130,440,610,5), new(1290,140,330,600,5.5f,0.25f), new(1520,130,600,300,5.5f,0.6f), new(2550,130,440,610,4.5f),
                new(2770,130,610,360,4.5f,0.35f), new(2990,130,380,610,4.5f,0.7f), new(3780,140,320,610,6,0.5f), new(4590,140,400,610,5,0.3f),
            },
            signs = new List<Sign> { new(40, 250, "THE LIFTS SINK INTO THE ACID."), new(40, 295, "DON’T RIDE THEM DOWN.") },
            barrels = new List<Vector2> { new(330,460), new(4950,460) },
            cells = new List<Vector2>
            {
                new(575,330), new(930,190), new(1380,250), new(1615,220), new(1970,190), new(2380,380), new(2615,360),
                new(2835,300), new(3055,320), new(3410,190), new(3860,250), new(4220,190), new(4660,330), new(5050,420),
            },
            checkpoints = new List<Vector2> { new(60,460), new(2380,430), new(4930,460) },
            exit = new Vector2(5130, 460),
            skylights = new List<Vector2Int> { new(250,0), new(760,1), new(1300,0), new(1850,1), new(2400,0), new(2950,1), new(3500,0), new(4050,1), new(4600,0), new(5100,1) },
            lamps = new List<Vector2> { new(2380,200), new(5000,180) },
        };

        static LevelDef RottingGantries() => new LevelDef
        {
            name = "The Rotting Gantries",
            xMax = 6200,
            camMin = 40,
            requires = "double",
            polys = new List<Vector2[]>
            {
                P(-300,FB, -300,-300, -60,-300, -60,460, 420,460, 420,FB),
                P(3160,FB, 3160,430, 3320,430, 3320,FB),
                P(5560,FB, 5560,460, 6200,460, 6200,392, 6120,392, 6120,-300, 6450,-300, 6450,FB),
                P(5940,280, 5940,260, 6120,260, 6120,280),
            },
            toxic = new List<Vector3> { Acid(420,3160), Acid(3320,5560) },
            chains = new List<ChainDef> { new(1320,260), new(1660,250), new(2660,260), new(3000,250), new(4190,270), new(4530,250) },
            lifts = new List<LiftDef> { new(1880,130,340,610,5,0.2f), new(3420,130,410,610,4.5f), new(4750,140,330,610,5.5f,0.3f) },
            catwalks = new List<CatwalkDef>
            {
                new(520,420,140,true), new(790,380,140,true), new(1060,340,130,true),
                new(2090,330,140,false), new(2400,300,130,true),
                new(3640,380,130,true), new(3880,340,150,true),
                new(5000,360,120,true), new(5300,400,130,false),
            },
            cubby = new Cubby { x0 = 6120, x1 = 6200, top = 392, floor = 460, grants = "double", cost = 50 },
            signs = new List<Sign>
            {
                new(40, 250, "THE GANTRIES ARE ROTTEN."), new(40, 295, "DON’T STOP ON THEM."),
                new(5700, 215, "DOUBLE JUMP  ▲▲", true, "DOUBLE JUMP: A, A"),
            },
            barrels = new List<Vector2> { new(330,460), new(5640,460) },
            cells = new List<Vector2>
            {
                new(590,380), new(860,340), new(1125,300), new(1490,190), new(1945,300), new(2160,290), new(2465,260), new(2830,190), new(3240,380),
                new(3485,370), new(3705,340), new(3955,300), new(4360,190), new(4820,290), new(5060,320), new(5365,360), new(6030,220),
            },
            checkpoints = new List<Vector2> { new(60,460), new(3240,430), new(5640,460) },
            exit = new Vector2(6010, 260),
            skylights = new List<Vector2Int> { new(300,1), new(850,0), new(1400,1), new(1950,0), new(2500,1), new(3050,0), new(3600,1), new(4150,0), new(4700,1), new(5250,0), new(5800,1) },
            lamps = new List<Vector2> { new(3240,200), new(5800,170) },
        };

        static LevelDef ChemicalVats() => new LevelDef
        {
            name = "The Chemical Vats",
            xMax = 6800,
            backdrop = "vats",
            requires = "magnet",
            polys = new List<Vector2[]>
            {
                P(-300,FB, -300,-300, -60,-300, -60,460, 500,460, 500,FB),
                P(1220,FB, 1220,300, 1600,300, 1600,FB),
                P(2320,FB, 2320,200, 2700,200, 2900,460, 3300,460, 3300,FB),
                P(4300,FB, 4300,440, 4800,440, 4800,FB),
                P(5600,FB, 5600,460, 6000,460, 6250,340, 6700,340, 6780,340, 6780,272, 6700,272, 6700,-300, 7000,-300, 7000,FB),
            },
            crates = new List<Rect> { new(1450,260,50,40), new(4600,400,60,40), new(5780,420,50,40) },
            catwalks = new List<CatwalkDef>
            {
                new(1700,340,110,true), new(1900,300,110,false), new(3380,400,100,false),
                new(3760,260,120,false), new(4130,400,110,true), new(5040,190,200,false),
            },
            lifts = new List<LiftDef>
            {
                new(560,100,440,320,4), new(780,100,470,280,4), new(1000,100,250,440,4), new(2100,110,460,200,5),
                new(3560,100,470,250,3.5f), new(3960,100,250,480,3.5f), new(4870,100,440,180,6), new(5320,100,180,460,6),
            },
            toxic = new List<Vector3> { Acid(500,1220), Acid(1600,2320), Acid(3300,4300), Acid(4800,5600) },
            barrels = new List<Vector2> { new(380,460), new(1560,300), new(3200,460), new(4720,440), new(5680,460) },
            cells = new List<Vector2>
            {
                new(300,420), new(610,280), new(830,240), new(1050,210), new(1400,260), new(1755,300), new(1955,260), new(2155,160), new(2500,160), new(3100,420),
                new(3430,360), new(3610,210), new(3820,220), new(4185,360), new(4520,400), new(4920,140), new(5140,150), new(5370,140), new(5900,420), new(6400,300),
            },
            checkpoints = new List<Vector2> { new(60,460), new(1300,300), new(2400,200), new(4380,440), new(5680,460) },
            exit = new Vector2(6560, 340),
            cubby = new Cubby { x0 = 6700, x1 = 6780, top = 272, floor = 340, grants = "magnet", cost = 20 },
            skylights = new List<Vector2Int> { new(200,1), new(850,0), new(1450,1), new(2100,0), new(2750,1), new(3400,1), new(4050,0), new(4700,1), new(5350,0), new(6000,1), new(6450,0) },
            lamps = new List<Vector2> { new(1400,150), new(3850,130), new(6450,160) },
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
