using System.Collections.Generic;
using UnityEngine;

namespace Rivet.Sim
{
    // Built-in levels. Act One, Deep Storage, is Levels 1-15 (Levels.DeepStorage.cs and Levels.DeepStorageClimb.cs,
    // Matt 2026-11-04: fifteen levels climbing to The Watcher); the warehouse levels (Act Two, transcribed from
    // Docs/Rivet_ The Abandoned Warehouse.html, LEVELS array) are 16-26; the city (Act Three) 27-29.
    public static partial class Levels
    {
        public const float FB = 1100f; // floor-bottom: polygon vertices this low are off-screen fill

        // A flat, empty street with an exit at the far end: the slot of a city level that is not built yet.
        // Level 29, The Storefronts (Streets): the first Flinger level. A long frontage of shuttered shops (the storefront kit stands behind the
        // strip), a lone Scamper, a crack, a toxic puddle that Rivet clears from a van's roof, then the Flinger on the flat past the van: the
        // shop-front's shadows are the cover. Hidden optional orb (the 20th) high above the van's roof.
        public static bool BackgroundFlingers = true;   // the pilot switch (captures turn it off for the "before" shots)
        // v0.13.4: every Flinger stands in the background (the Level 29 pilot was approved). The ledge is 270 px above the floor it covers.
        const float BgRange = 800;
        static FlingerDef Perched(float x, float floor, float x0, float x1, int perch = 0, float depth = BgDepth, float range = BgRange, float lift = 270)
            => new(x, floor - lift, x0, x1, -1, 0, depth, perch, range);
        const float TunnelLift = 110;   // a tunnel gantry stands low: the pipe and cable runs hang at 3.1 u and must clear the robot's head
        public const float BgLedgeY = 190, BgDepth = 7, TunnelDepth = 3.6f;   // the tunnels' station furniture stands at z 1 to 2.6: the gantry is just behind it   // the pilot background Flinger: its roof height (game px) and distance behind the lane (world units)
        static LevelDef Storefronts() => new LevelDef
        {
            name = "The Storefronts",
            xMax = 6600,
            backdrop = "city",
            polys = new List<Vector2[]>
            {
                Concat(P(-300,FB, -300,-300, -60,-300, -60,Street), CrackRight(1500)),
                Concat(CrackLeft(1680), P(2700,Street, 2700,FB)),
                Concat(P(2880,FB, 2880,Street), CrackRight(4700)),
                Concat(CrackLeft(4880), P(6500,Street, 6500,-300, 6800,-300, 6800,FB)),
            },
            toxic = new List<Vector3> { new(2700, 2880, Waste) },
            vehicles = new List<VehicleDef> { new("car", 700), new("van", 3150, flip: true), new("car", 5500) },
            flingers = new List<FlingerDef> { BackgroundFlingers ? new(4300, BgLedgeY, 4150, 4450, -1, 0, BgDepth) : new(4300, Street, 4150, 4450, -1) },   // PILOT (v0.13.2): up on a ruined shopfront roof in the background, throwing over the street
            scampers = Packs(Pack(450, 650, 2), Reserve(450, 650, 1), Pack(2000, 2500, 4), Reserve(2000, 2500, 3), Pack(5200, 5490, 5), Reserve(5200, 5490, 4)),
            scampersDrop = true,
            debris = new List<DebrisDef> { new(5000, 5900) },
            tremorPeriod = 12, tremorLength = 3.2f, tremorFromX = 4800,
            signs = new List<Sign> { new(120, 300, "SHADE IS COVER"), new(3950, 320, "FLINGER: ROLL OUT OF ITS SHADOW") },
            cells = Pts(430,430, 510,430, 590,430, 800,250, 1535,340, 1575,325, 1615,340, 2340,430, 2420,430, 2500,430, 2580,430, 2735,340, 2775,325, 2815,340, 3300,150, 3500,50, 3700,150, 4735,340, 4775,325, 4815,340),
            checkpoints = Pts(60,460),
            exit = new Vector2(6300, Street),
            fires = Pts(1000,460, 2900,460, 5300,460),
        };

        // Level 32, The Subway Stairs: the Underground's first level and the Phase 2 look test (CityUnderground); the layout is still a placeholder
        // with no fires (there is no sky down here).
        // ---------------- the rest of the city, built from a few segments (2026-11-09) ----------------
        // Segs: the ground as runs of flat floor (x0, x1, y), a gap between two runs being a crack or a pit (a fall costs a hexagon and puts Rivet back on the
        // edge, never a death). Rooftop levels step the y between runs. Gaps are at most 200 px (a double jump), steps up at most 90 px.
        static LevelDef FromSegs(string name, float xMax, params float[] segs)
        {
            var d = new LevelDef { name = name, xMax = xMax, backdrop = "city", polys = new List<Vector2[]>() };
            int n = segs.Length / 3;
            for (int i = 0; i < n; i++)
            {
                float x0 = segs[i * 3], x1 = segs[i * 3 + 1], y = segs[i * 3 + 2];
                var pts = new List<Vector2>();
                if (i == 0) { pts.Add(new(-300, FB)); pts.Add(new(-300, -300)); pts.Add(new(-60, -300)); pts.Add(new(-60, y)); }
                else { pts.Add(new(x0, FB)); pts.Add(new(x0, y)); }
                if (i == n - 1) { x1 += 300; pts.Add(new(x1, y)); pts.Add(new(x1, -300)); pts.Add(new(x1 + 300, -300)); pts.Add(new(x1 + 300, FB)); }
                else { pts.Add(new(x1, y)); pts.Add(new(x1, FB)); }
                d.polys.Add(pts.ToArray());
            }
            d.checkpoints = new List<Vector2> { new(60, segs[2]) };
            return d;
        }

        static List<Vector2> Orbs(float y, params float[] xs) { var l = new List<Vector2>(); foreach (var x in xs) l.Add(new(x, y)); return l; }

        // Level 30, The Bus Depot: wrecks, a crack, a toxic puddle, a Flinger past the second van, then the Mega Loader's arena; the exit stays locked until it is down.
        public const int MegaLoaderLevel = 29;
        public const float MegaLoaderX = 5550, MegaLoaderX0 = 4850, MegaLoaderX1 = 6250;   // start, and the ends of its strip (the arena's edges)
        static LevelDef BusDepot()
        {
            var d = FromSegs("The Bus Depot", 6900, -300, 1900, Street, 2080, 4300, Street, 4480, 6700, Street);
            d.toxic = new List<Vector3> { new(1900, 2080, Waste) };
            d.vehicles = new List<VehicleDef> { new("car", 900), new("car", 2600), new("car", 3750) };
            d.flingers = new List<FlingerDef> { Perched(3560, Street, 3400, 3700, 0, BgDepth, 600) };
            d.scampers = Packs(Pack(500, 700, 2), Reserve(500, 700, 1), Pack(2400, 2900, 4), Reserve(2400, 2900, 3));
            d.scampersDrop = true;
            d.debris = new List<DebrisDef> { new(2300, 3000) };
            d.tremorPeriod = 12; d.tremorLength = 3.2f; d.tremorFromX = 2200;
            d.loaders = new List<LoaderDef> { new(MegaLoaderX, Street, MegaLoaderX0, MegaLoaderX1, -1, 0, mega: true) };
            d.requires = "megaloader";
            d.signs = new List<Sign> { new(4600, 300, "MEGA LOADER AHEAD"), new(4600, 340, "ITS SPIN CLAWS MISS THE FLOOR: STAY LOW") };
            d.cells = Pts(540,430, 620,430, 700,430, 780,430, 1100,250, 1935,340, 1975,325, 2015,340, 3100,150, 3180,430, 3260,430, 3340,430, 3550,265, 4200,300, 4335,340, 4375,325, 4415,340, 5660,430, 5740,430, 5820,430);
            d.exit = new Vector2(6700, Street);
            d.fires = Pts(1000,460, 3000,460, 5000,460);
            return d;
        }

        // Level 31, The Crossroads: two Flingers cover the junction between cracks; shade and wrecks are the cover.
        static LevelDef Crossroads()
        {
            var d = FromSegs("The Crossroads", 6600, -300, 1400, Street, 1600, 2900, Street, 3100, 4600, Street, 4800, 6400, Street);
            d.vehicles = new List<VehicleDef> { new("car", 600), new("van", 2000, flip: true), new("car", 3500), new("van", 5160, flip: true) };
            d.flingers = new List<FlingerDef> { Perched(4050, Street, 3940, 4200, 0, BgDepth, 750) };
            d.scampers = Packs(Pack(400, 600, 2), Reserve(400, 600, 1), Pack(1900, 2200, 4), Reserve(1900, 2200, 3), Pack(6000, 6320, 5), Reserve(6000, 6320, 4), Lk(6310));
            d.scampersDrop = true;
            d.debris = new List<DebrisDef> { new(3300, 3800), new(5000, 5600) };
            d.tremorPeriod = 11; d.tremorLength = 3.2f; d.tremorFromX = 3000;
            d.signs = new List<Sign> { new(80, 330, "FLINGERS AHEAD") };
            d.cells = Pts(600,260, 1435,340, 1475,325, 1515,340, 2935,340, 2975,325, 3015,340, 3450,300, 4240,430, 4320,430, 4400,430, 4480,430, 4635,340, 4675,325, 4715,340, 5200,160, 5400,130, 6100,430, 6180,430, 6260,430);
            d.exit = new Vector2(6400, Street);
            d.fires = Pts(900,460, 2400,460, 4000,460);
            return d;
        }

        // Levels 32-35, the Underground (tubes, kit and key lights; placeholders no more). No sky: the Scampers wander instead of dropping in.
        static LevelDef Underground(string name, float xMax, params float[] segs)
        {
            var d = FromSegs(name, xMax, segs);
            d.fires = new List<Vector2>(); d.underground = true; d.scampersDrop = false;
            return d;
        }

        static LevelDef SubwayStairs()
        {
            var d = Underground("The Subway Stairs", 6200, -300, 1500, Street, 1700, 3400, Street, 3600, 6000, Street);
            d.scampers = Packs(Pack(700, 1000, 2), Reserve(700, 1000, 2), Pack(2400, 2800, 4), Reserve(2400, 2800, 3), Pack(5400, 5750, 4), Reserve(5400, 5750, 4));
            d.flingers = new List<FlingerDef> { Perched(4700, Street, 4500, 4900, 2, TunnelDepth, 600, TunnelLift) };
            d.signs = new List<Sign> { new(150, 300, "UP THE STAIRS: FOLLOW THE DAYLIGHT") };
            d.cells = Pts(1040,430, 1120,430, 1200,430, 1280,430, 1535,340, 1575,325, 1615,340, 2840,430, 2920,430, 3000,430, 3080,430, 3435,340, 3475,325, 3515,340, 4900,430, 4980,430, 5060,430, 5140,430, 5220,430, 5600,265);
            d.exit = new Vector2(6000, Street);
            return d;
        }

        // Level 33, The Platform: the free sixth-hexagon bay under a low overhang, a track trench to jump, a Flinger covering the far platform.
        public const int UndergroundBayLevel = 32;
        static LevelDef Platform()
        {
            var d = Underground("The Platform", 6600, -300, 1000, Street, 1200, 3800, Street, 4000, 6400, Street);
            d.cubby = new Cubby { x0 = 2200, x1 = 2280, top = 392, floor = 460, grants = "hexagon6", cost = 0 };
            d.scampers = Packs(Pack(1500, 1850, 3), Reserve(1500, 1850, 3), Climbers(4350, 4700, 4), Pack(5600, 5950, 5), Reserve(5600, 5950, 4), Lk(5940));
            d.flingers = new List<FlingerDef> { Perched(3000, Street, 2800, 3300, 2, TunnelDepth, BgRange, TunnelLift) };
            d.signs = new List<Sign> { new(150, 300, "A FREE HEXAGON UNDER THE LOW ROOF") };
            d.cells = Pts(1035,340, 1075,325, 1115,340, 1830,430, 1910,430, 1990,430, 2070,430, 3340,430, 3420,430, 3500,430, 3580,430, 3835,340, 3875,325, 3915,340, 4700,430, 4780,430, 4860,430, 4940,430, 5020,430, 5900,265);
            d.exit = new Vector2(6400, Street);
            return d;
        }

        // Level 34, The Flooded Tunnel: three flooded stretches (waste-level water) to clear, two Flingers, a pack in the dark.
        static LevelDef FloodedTunnel()
        {
            var d = Underground("The Flooded Tunnel", 6800, -300, 1800, Street, 2000, 3300, Street, 3500, 4800, Street, 5000, 6600, Street);
            d.toxic = new List<Vector3> { new(1800, 2000, Waste), new(3300, 3500, Waste), new(4800, 5000, Waste) };
            d.scampers = Packs(Pack(900, 1200, 2), Reserve(900, 1200, 2), Pack(3900, 4400, 4), Reserve(3900, 4400, 4));
            d.flingers = new List<FlingerDef> { Perched(2650, Street, 2500, 2850, 2, TunnelDepth, BgRange, TunnelLift), Perched(5600, Street, 5400, 5850, 2, TunnelDepth, BgRange, TunnelLift) };
            d.signs = new List<Sign> { new(150, 300, "FLOODED: JUMP THE WATER") };
            d.cells = Pts(1240,430, 1320,430, 1400,430, 1480,430, 1835,340, 1875,325, 1915,340, 2930,430, 3010,430, 3090,430, 3335,340, 3375,325, 3415,340, 4480,430, 4560,430, 4640,430, 4835,340, 4875,325, 4915,340, 6000,265);
            d.exit = new Vector2(6600, Street);
            return d;
        }

        // Level 35, The Maintenance Crawl: the Underground's darkest: four small gaps and four packs, one Flinger covering the last stretch.
        static LevelDef MaintenanceCrawl()
        {
            var d = Underground("The Maintenance Crawl", 6200, -300, 1200, Street, 1380, 2300, Street, 2480, 3400, Street, 3580, 4500, Street, 4680, 6000, Street);
            d.scampers = Packs(Pack(600, 950, 3), Reserve(600, 950, 2), Pack(1750, 2150, 4), Reserve(1750, 2150, 3), Climbers(3000, 3350, 4), Pack(3950, 4450, 5), Reserve(3950, 4450, 5), Lk(4440));
            d.flingers = new List<FlingerDef> { Perched(5200, Street, 5000, 5400, 2, TunnelDepth, 700, TunnelLift) };
            d.signs = new List<Sign> { new(150, 300, "TIGHT AND DARK: PACKS AHEAD") };
            d.cells = Pts(790,430, 870,430, 950,430, 1030,430, 1235,340, 1275,325, 1315,340, 1930,430, 2010,430, 2090,430, 2335,340, 2375,325, 2415,340, 3435,340, 3475,325, 3515,340, 4535,340, 4575,325, 4615,340, 5600,265);
            d.exit = new Vector2(6000, Street);
            return d;
        }

        // Rooftops: runs of roof at different heights, gaps of 160-200 px between (a fall resets Rivet to the edge, costing a hexagon).
        static LevelDef Rooftops(string name, float xMax, params float[] segs)
        {
            var d = FromSegs(name, xMax, segs);
            d.fires = Pts(900, 460, 3000, 460, 5000, 460);
            return d;
        }

        static LevelDef FireEscapes()
        {
            var d = Rooftops("The Fire Escapes", 6400, -300, 1100, 460, 1300, 2300, 380, 2500, 3500, 300, 3700, 4700, 380, 4900, 6200, 460);
            d.scampers = Packs(Pack(1600, 1950, 3, 380), Reserve(1600, 1950, 2, 380), Pack(4000, 4450, 5, 380), Reserve(4000, 4450, 4, 380), Lk(4440, 380), Pack(5300, 5750, 5), Reserve(5300, 5750, 5));
            d.scampersDrop = true;
            d.flingers = new List<FlingerDef> { Perched(3050, 300, 2850, 3250) };
            d.signs = new List<Sign> { new(150, 300, "UP THE ROOFS: THE FIRE IS BELOW") };
            d.cells = Pts(1135,340, 1175,325, 1215,340, 1930,350, 2010,350, 2090,350, 2170,350, 2335,260, 2375,245, 2415,260, 3210,270, 3290,270, 3370,270, 3535,180, 3575,165, 3615,180, 4735,260, 4775,245, 4815,260, 5600,265);
            d.exit = new Vector2(6200, 460);
            return d;
        }

        static LevelDef CraneYard()
        {
            var d = Rooftops("The Crane Yard", 6600, -300, 1000, 460, 1200, 2100, 400, 2300, 3000, 340, 3200, 3900, 400, 4100, 5000, 340, 5200, 6400, 460);
            d.scampers = Packs(Pack(1500, 1850, 3, 400), Reserve(1500, 1850, 3, 400), Climbers(3500, 3850, 4, 400), Pack(4400, 4780, 5, 340), Reserve(4400, 4780, 4, 340), Lk(4770, 340));
            d.scampersDrop = true;
            d.flingers = new List<FlingerDef> { Perched(2700, 340, 2600, 2900, 1), Perched(5800, Street, 5600, 6000, 1) };
            d.signs = new List<Sign> { new(150, 300, "CRANE YARD: THREE FLINGERS") };
            d.cells = Pts(1035,340, 1075,325, 1115,340, 1690,370, 1770,370, 1850,370, 1930,370, 2135,280, 2175,265, 2215,280, 3035,220, 3075,205, 3115,220, 3935,280, 3975,265, 4015,280, 5035,220, 5075,205, 5115,220, 6000,265);
            d.exit = new Vector2(6400, 460);
            return d;
        }

        static LevelDef Skybridge()
        {
            var d = Rooftops("The Skybridge", 6800, -300, 1200, 460, 1380, 2400, 460, 2580, 3600, 460, 3780, 4800, 460, 4980, 6600, 460);
            d.scampers = Packs(Pack(1700, 2050, 3), Reserve(1700, 2050, 3), Pack(4100, 4550, 5), Reserve(4100, 4550, 4), Lk(4540), Climbers(5300, 5650, 4), Pack(6100, 6500, 5), Reserve(6100, 6500, 5));
            d.scampersDrop = true;
            d.flingers = new List<FlingerDef> { Perched(3100, Street, 2900, 3300, 1) };
            d.debris = new List<DebrisDef> { new(1500, 2300), new(3800, 4700) };
            d.tremorPeriod = 10; d.tremorLength = 3.2f; d.tremorFromX = 1300;
            d.signs = new List<Sign> { new(150, 300, "THE SKYBRIDGE: MIND THE GAPS") };
            d.cubby = new Cubby { x0 = 880, x1 = 960, top = 392, floor = 460, grants = "glide5", cost = 6 };   // optional: 6 orbs for two more seconds of Glide
            d.cells = Pts(1235,340, 1275,325, 1315,340, 2030,430, 2110,430, 2190,430, 2270,430, 2435,340, 2475,325, 2515,340, 3320,430, 3400,430, 3480,430, 3635,340, 3675,325, 3715,340, 4835,340, 4875,325, 4915,340, 5900,265);
            d.exit = new Vector2(6600, 460);
            return d;
        }

        // Level 40: the last climb to the beacon: roofs under a searchlight, flingers on three of them (the Beacon's key light is its red pulse).
        static LevelDef BeaconRoofs()
        {
            var d = Rooftops("The Beacon Roofs", 6600, -300, 1100, 460, 1300, 2200, 380, 2400, 3400, 300, 3600, 4600, 380, 4800, 6400, 460);
            d.scampers = Packs(Pack(1600, 1950, 4, 380), Reserve(1600, 1950, 3, 380), Pack(3900, 4300, 5, 380), Reserve(3900, 4300, 4, 380), Lk(4290, 380), Climbers(5100, 5450, 4), Pack(5900, 6350, 5), Reserve(5900, 6350, 5));
            d.scampersDrop = true;
            d.flingers = new List<FlingerDef> { Perched(3000, 300, 2800, 3200) };
            d.signs = new List<Sign> { new(150, 300, "THE BEACON: ALMOST THROUGH") };
            d.cells = Pts(1135,340, 1175,325, 1215,340, 1790,350, 1870,350, 1950,350, 2030,350, 2235,260, 2275,245, 2315,260, 3080,270, 3160,270, 3240,270, 3435,180, 3475,165, 3515,180, 4635,260, 4675,245, 4715,260, 5700,265);
            d.exit = new Vector2(6400, 460);
            return d;
        }

        // Level 41: the portal out. A short walk of the last street, one Flinger, a Scamper pack, then the green portal (the ending follows it).
        static LevelDef PortalStreet()
        {
            var d = FromSegs("The Portal", 5200, -300, 1400, Street, 1600, 5000, Street);
            d.scampers = Packs(Pack(800, 1100, 2), Reserve(800, 1100, 2), Pack(2800, 3300, 5), Reserve(2800, 3300, 4), Lk(3290));
            d.scampersDrop = true;
            d.flingers = new List<FlingerDef> { Perched(3900, Street, 3700, 4100, 0, BgDepth, 600) };
            d.signs = new List<Sign> { new(150, 300, "THE PORTAL: WALK TOWARD THE GREEN") };
            d.cells = Pts(550,430, 630,430, 710,430, 790,430, 1020,430, 1100,430, 1180,430, 1260,430, 1435,340, 1475,325, 1515,340, 3340,430, 3420,430, 3500,430, 3580,430, 4140,430, 4220,430, 4300,430, 4380,430, 4600,265);
            d.exit = new Vector2(5000, Street);
            return d;
        }

        static LevelDef CityPlaceholder(string name, float width) => new LevelDef
        {
            name = name,
            xMax = width,
            backdrop = "city",
            polys = new List<Vector2[]> { P(-300,FB, -300,-300, -60,-300, -60,Street, width + 100,Street, width + 100,-300, width + 400,-300, width + 400,FB) },
            checkpoints = Pts(60, Street),
            exit = new Vector2(width - 300, Street),
            fires = Pts(width * 0.3f, Street, width * 0.7f, Street),
        };

        static Vector2[] P(params float[] xy)
        {
            var pts = new Vector2[xy.Length / 2];
            for (int i = 0; i < pts.Length; i++) pts[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]);
            return pts;
        }

        public static int Count => 41;
        public const int WarehouseStart = 15;  // Levels 16-26: Act Two, The Abandoned Warehouse
        public const int CityStart = 26;       // Levels 27-41: Act Three, The Devastation (fifteen levels, city critique 2026-11-09)
        // Challenge targets for the city levels (Levels 29-41; 0 = none): a clean run beating the target earns the 'Target beaten' line on the
        // clear screen. Set at about twice a flightless bot's run (12-17 s); the Bus Depot adds a minute for the Mega Loader fight.
        public static float TargetSeconds(int i) => i switch
        {
            28 => 30, 29 => 90, 30 => 35, 31 => 25, 32 => 30, 33 => 30, 34 => 25, 35 => 30, 36 => 25, 37 => 30, 38 => 30, 39 => 30, 40 => 25,
            _ => 0,
        };
        public const int GlideBayLevel = 38;   // Level 39 The Skybridge: the optional bay that stretches Glide from 3 s to 5 s; later levels start with it
        public const int BurningBlocksLevel = 35;   // Level 36: the Burning Blocks moved to the Rooftops' first slot (Matt, 2026-11-09)
        public const int CityEnd = 40;              // Level 41: the last city level, a portal out to the next game area (no boss)

        // Deep Storage's five original levels (build v0.9.8 numbering 1-5) in the fifteen-level act
        public const int VaultLevel = 0, CorridorLevel = 2, HallsLevel = 6, ShaftLevel = 9, WellLevel = 14;
        // The Ventilation Spine (Level 12, the first of the Threshold) opens on a free bay that gives Rivet a fourth
        // hexagon (Matt, 2026-11-04: called out with its own look, not just happening)
        public const int HexBayLevel = 11;

        // No checkpoints in the warehouse or the city for now (Matt, 2026-11-05): only the start remains, until Matt's full
        // playthrough tells us where to put them back. Deep Storage already has none (v0.10.3).
        public static LevelDef Get(int i)
        {
            var d = GetRaw(i);
            if (i >= WarehouseStart && d.checkpoints.Count > 1) d.checkpoints.RemoveRange(1, d.checkpoints.Count - 1);
            return d;
        }

        static LevelDef GetRaw(int i) => i switch
        {
            // Act One, Deep Storage: the Cradle Deck (1-3), the Sentry Galleries (4-7), the Drone Works (8-11), the
            // Threshold (12-14) and The Watcher's Well (15)
            0 => StasisVault(),
            1 => CableTrenches(),
            2 => SecurityCorridor(),
            3 => CoolantLocks(),
            4 => PatrolRing(),
            5 => CrossfireGallery(),
            6 => SentryHalls(),
            7 => CargoStacks(),
            8 => SparkerNest(),
            9 => DroneShaft(),
            10 => HatchFloors(),
            11 => VentilationSpine(),
            12 => BlackoutHalls(),
            13 => Threshold(),
            14 => WatchersWell(),
            15 => LoadingFloor(),     // redesigned for jumps (spec v1.13 section 23)
            16 => Spillway(),         // Matt (2026-10-24): a new warehouse level straight after the Loading Floor
            17 => AbandonedWarehouse(),
            18 => FreightLifts(),
            19 => ChemicalVats(),
            20 => AcidHall(),
            21 => SinkingLifts(),
            22 => RottingGantries(),
            23 => StairwellShaft(),
            24 => RustedStack(),
            25 => ChainTower(),
            26 => FallenOverpass(),   // Matt (2026-10-16): the Glide chamber comes first in the city
            27 => BrokenStreets(),
            // city levels 29-41 (Matt's 15-level plan, 2026-11-09): placeholders until each is built (Phase 3)
            28 => Storefronts(),
            29 => BusDepot(),
            30 => Crossroads(),
            31 => SubwayStairs(),
            32 => Platform(),
            33 => FloodedTunnel(),
            34 => MaintenanceCrawl(),
            35 => BurningBlocks(),
            36 => FireEscapes(),
            37 => CraneYard(),
            38 => Skybridge(),
            39 => BeaconRoofs(),
            40 => PortalStreet(),
            _ => throw new System.ArgumentOutOfRangeException(nameof(i)),
        };

        public static bool IsDeepStorage(int i) => i >= 0 && i < WarehouseStart;

        // The powers a level starts with: whatever earlier levels' charging bays grant (prototype beginLevel).
        public struct StartPowers { public bool jump, dbl, slam, magnet, glide; }

        public static StartPowers PowersBefore(int i)
        {
            var p = new StartPowers();
            for (int k = 0; k < i; k++)
                switch (Get(k).cubby?.grants)
                {
                    case "jump": p.jump = true; break;
                    case "double": p.dbl = true; break;
                    case "slam": p.slam = true; break;
                    case "magnet": p.magnet = true; break;
                    case "glide": p.glide = true; break;
                }
            return p;
        }

        // A run of built-in level i (def: a saved edit of it), with the powers, Static Burst and hexagons it starts with.
        public static RivetSim NewSim(int i, int wallet = 0, LevelDef def = null)
        {
            def ??= Get(i);
            var p = PowersBefore(i);
            var sim = new RivetSim(def, wallet, p.magnet, p.dbl, p.glide) { canBurst = def.powerBurst || BurstFrom(i), HexMax = HexagonsFor(i), GlideMax = i > GlideBayLevel ? 5 : RivetSim.GLIDE_TIME, canSlam = p.slam, edgeReset = i >= CityStart };   // edgeReset: the city has no instant death (Matt, 2026-11-09)
            return sim;
        }

        // Backdrops are dressed with a random seed per level. The warehouse and city levels keep the seeds they had
        // before Deep Storage (and before that The Spillway) went in, so they look exactly as they did.
        // the five original vault levels keep seeds 30-34; the ten that joined them in 2026-11 take 35-44
        static readonly int[] DeepSeeds = { 30, 35, 31, 36, 37, 38, 32, 39, 40, 33, 41, 42, 43, 44, 34 };

        public static int BackdropSeed(int i)
        {
            if (i < WarehouseStart) return DeepSeeds[i];
            int o = i - WarehouseStart;   // the build v0.7.0 index
            return o <= 0 ? o : o == 1 ? 20 : o - 1;
        }

        // The city: Rivet has his Static Burst from Level 17 on; it's how he frees himself from a pile of Scampers.
        public static bool BurstFrom(int i) => i >= CityStart;

        // Rivet's health hexagons: three in Deep Storage, one more for each act he reaches (warehouse four, city five).
        public static float HexagonsFor(int i) => i >= CityStart ? (i > UndergroundBayLevel ? 6 : 5) : i >= WarehouseStart || i > HexBayLevel ? 4 : 3;

        // Glide is bought in the city (the Level 17 Upgrade Chamber).
        public static bool GlideBefore(int i)
        {
            for (int k = 0; k < i; k++) if (Get(k).cubby?.grants == "glide") return true;
            return false;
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
            // The warehouse's first corrupted worker (Matt, 2026-11-05): a Heavy Loader wandering the exit run; it needs a double jump to clear and Rivet can't destroy it yet
            loaders = new List<LoaderDef> { new(6380, 460, 6150, 6560, -1) },
            exit = new Vector2(6450, 460),
            skylights = new List<Vector2Int> { new(260,1), new(1500,0), new(2700,1), new(4250,0), new(5900,1) },   // five, uneven, one big gap: the dark between them is the point (warehouse lighting plan, Level 18)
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
            loaders = new List<LoaderDef> { new(2300, 460, 2090, 2380, -1) },   // a Heavy Loader on the flat below the ramp, before the acid: jump it (Matt, 2026-11-05)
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
                new(40, 250, "JUMP, THEN X: LATCH ON", false, "JUMP (A), THEN X: LATCH ON"),   // with Double Jump owned, a second Space jumps again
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

        // Its Double Jump bay is gone (Rivet buys Double Jump in Deep Storage); the exit ledge still needs it.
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
                P(5560,FB, 5560,460, 6120,460, 6120,-300, 6450,-300, 6450,FB),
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
            signs = new List<Sign>
            {
                new(40, 250, "THE GANTRIES ARE ROTTEN."), new(40, 295, "DON’T STOP ON THEM."),
                new(5700, 215, "DOUBLE JUMP  ▲▲", false, "DOUBLE JUMP: A, A"),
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

        static List<CatwalkDef> Gantries(params float[] xywc)
        {
            var list = new List<CatwalkDef>();
            for (int i = 0; i < xywc.Length; i += 4) list.Add(new CatwalkDef(xywc[i], xywc[i + 1], xywc[i + 2], xywc[i + 3] != 0));
            return list;
        }

        static List<Vector2> Pts(params float[] xy)
        {
            var list = new List<Vector2>();
            for (int i = 0; i < xy.Length; i += 2) list.Add(new Vector2(xy[i], xy[i + 1]));
            return list;
        }

        static LevelDef StairwellShaft() => new LevelDef
        {
            name = "The Stairwell Shaft",
            vertical = true, roof = -1800, xMax = 1180,
            polys = new List<Vector2[]>
            {
                P(-300,FB, -300,-2200, -60,-2200, -60,460, 1100,460, 1100,-2200, 1400,-2200, 1400,FB),
                P(800,-1580, 800,-1600, 1100,-1600, 1100,-1580),
            },
            catwalks = Gantries(
                80,350,280,0, 400,240,280,0, 720,130,280,0, 400,20,280,0, 80,-90,280,0, 400,-200,280,0, 720,-310,280,0, 400,-420,280,0, 80,-530,280,0,
                400,-640,280,0, 720,-750,280,0, 400,-860,280,0, 80,-970,280,0, 400,-1080,280,0, 720,-1190,280,0, 400,-1300,280,0, 80,-1410,280,0, 480,-1500,260,0),
            barrels = Pts(980,460),
            cells = Pts(540,180, 540,-40, 540,-260, 540,-480, 540,-700, 540,-920, 540,-1140, 540,-1360, 620,-1560, 1000,400, -20,-150, 1040,-760),
            checkpoints = Pts(60,460, 760,-310, 120,-970),
            exit = new Vector2(940, -1600),
            signs = new List<Sign> { new(400, 410, "THE ONLY WAY OUT IS UP.") },
            skylights = new List<Vector2Int> { new(100,1), new(480,0), new(860,1) },
            lamps = Pts(1040,150, -10,-450, 1040,-1050),
        };

        static LevelDef RustedStack() => new LevelDef
        {
            name = "The Rusted Stack",
            vertical = true, roof = -2200, xMax = 1180,
            polys = new List<Vector2[]>
            {
                P(-300,FB, -300,-2600, -60,-2600, -60,460, 1100,460, 1100,-2600, 1400,-2600, 1400,FB),
                P(800,-1980, 800,-2000, 1100,-2000, 1100,-1980),
            },
            catwalks = Gantries(
                80,350,280,0, 400,240,280,1, 720,130,280,0, 400,20,280,0, 80,-90,280,1, 400,-260,280,0, 720,-370,280,0, 400,-480,280,1, 80,-590,280,0, 400,-700,280,0,
                720,-870,280,1, 400,-980,280,0, 80,-1090,280,0, 400,-1200,280,1, 720,-1310,280,0, 400,-1480,280,0, 80,-1590,280,1, 400,-1700,280,0, 720,-1810,280,0, 440,-1920,260,0),
            barrels = Pts(980,460),
            cells = Pts(860,70, 220,-150, 860,-430, 220,-650, 860,-930, 220,-1150, 860,-1370, 220,-1650, 860,-1870, 240,-175, 560,-785, 560,-1395),
            checkpoints = Pts(60,460, 760,-370, 120,-1090, 440,-1700),
            exit = new Vector2(940, -2000),
            signs = new List<Sign> { new(400, 410, "THE ROTTEN ONES WON’T WAIT.") },
            skylights = new List<Vector2Int> { new(100,0), new(480,1), new(860,1) },
            lamps = Pts(1040,150, -10,-500, 1040,-1150, -10,-1750),
        };

        static LevelDef ChainTower() => new LevelDef
        {
            name = "The Chain Tower",
            vertical = true, roof = -2550, xMax = 1180,
            polys = new List<Vector2[]>
            {
                P(-300,FB, -300,-2950, -60,-2950, -60,460, 1100,460, 1100,-2950, 1400,-2950, 1400,FB),
                P(760,0, 760,-20, 1100,-20, 1100,0),
                P(-60,-780, -60,-800, 400,-800, 400,-780),
                P(780,-2240, 780,-2260, 1100,-2260, 1100,-2240),
            },
            catwalks = Gantries(
                100,350,260,0, 420,240,260,0, 60,130,240,0, 560,-260,240,0, 240,-370,240,0, 560,-480,240,1, 840,-590,240,0, 410,-910,190,0, 60,-1020,240,1,
                360,-1130,240,0, 660,-1430,240,0, 340,-1540,240,1, 40,-1650,240,0, 340,-1760,240,1, 640,-1870,240,0, 340,-1980,240,0, 40,-2090,240,0,
                940,-140,160,0, 940,-1300,160,1, 130,-2400,170,0),
            chains = new List<ChainDef> { new(680,200,-242), new(660,340,-1000), new(780,230,-1412), new(520,340,-2480) },
            barrels = Pts(980,460),
            cells = Pts(230,300, 550,190, 180,80, 680,-40, 680,-320, 360,-420, 960,-640, 520,-800, 180,-860, 480,-1180, 780,-1300, 460,-1590, 160,-1700, 760,-1920,
                160,-2140, 700,-2250, 860,-2310, 1070,-190, 1020,-1340, 210,-2450),
            checkpoints = Pts(60,460, 920,-590, 400,-1130, 80,-1650, 380,-1980),
            exit = new Vector2(940, -2260),
            signs = new List<Sign> { new(400, 410, "SWING ACROSS. CLIMB UP.") },
            skylights = new List<Vector2Int> { new(100,1), new(480,0), new(860,1) },
            lamps = Pts(-10,250, 1040,-350, -10,-1250, 1040,-1700, -10,-2200),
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

        // Level 6, the warehouse's opening, redesigned (spec v1.13 section 23) for Rivet arriving from Deep Storage with
        // Jump, Double Jump and Slam: no Jump bay, and it can't be finished without jumping. Three ramp pits too wide for
        // a ramp alone, a loading dock to jump onto, a pallet stack that needs the double jump, a wide unramped pit after
        // a long run-up, and crate steps to the exit ledge. Rivet arrives on a long-dead teleporter pad at the start.
        static LevelDef LoadingFloor() => new LevelDef
        {
            name = "The Loading Floor",
            xMax = 5900,
            polys = new List<Vector2[]>
            {
                P(-300,FB, -300,-300, -60,-300, -60,460, 1150,460, 1150,FB),
                P(1360,FB, 1360,460, 1800,460, 1800,FB),
                P(2030,FB, 2030,460, 2400,460, 2400,FB),
                P(2640,FB, 2640,460, 2900,460, 2900,350, 3300,350, 3300,460, 3450,460, 3450,270, 3600,270, 3600,460, 4250,460, 4250,FB),  // dock, pallet stack
                P(4550,FB, 4550,460, 5200,460, 5200,140, 5880,140, 5880,-300, 6100,-300, 6100,FB),   // the exit ledge
            },
            ramps = new List<Ramp> { new(1000, 1150, 72), new(1650, 1800, 78), new(2250, 2400, 82) },
            pits = new List<Vector3> { new(1150, 1360, 460), new(1800, 2030, 460), new(2400, 2640, 460), new(4250, 4550, 460) },
            // a crate to hop on the dock, and the crate steps up to the ledge (105 px each: a single jump)
            crates = new List<Rect> { new(3100,300,60,50), new(4900,355,150,105), new(5050,355,150,105), new(5050,250,150,105) },
            signs = new List<Sign> { new(700, 300, "RAMP, THEN JUMP") },
            cells = new List<Vector2>
            {
                new(-40,380), new(-40,350), new(-40,320), new(-40,290),
                new(420,420), new(760,420), new(1255,330), new(1915,320), new(2520,310),
                new(3000,320), new(3230,320), new(3525,232), new(3950,420), new(4400,330),
                new(4975,320), new(5125,215), new(5500,110),
            },
            checkpoints = new List<Vector2> { new(60, 460), new(2720, 460), new(3750, 460), new(4680, 460) },
            exit = new Vector2(5700, 140),
            skylights = new List<Vector2Int> { new(180,0), new(820,1), new(1460,0), new(2100,1), new(2740,0), new(3380,1), new(4020,0), new(4660,1), new(5300,0), new(5680,1) },
            lamps = new List<Vector2> { new(2500, 170), new(4300, 180) },
        };

        // Level 2 (Matt, 2026-10-24): ramps and acid pits too wide to clear. Each ramp launches Rivet onto a post standing
        // in the acid, and he jumps from the post to the far side; a jump at the top of a ramp falls short. The floors
        // between the pits are long enough for a skilled player to take the whole level in one unbroken roll (see
        // SpillwayTests). Pits 520-800 px; posts land the ramp launch at any speed; the last pit has two posts.
        static LevelDef Spillway() => new LevelDef
        {
            name = "The Spillway",
            xMax = 5600,
            camMin = 40,
            polys = new List<Vector2[]>
            {
                P(-300,FB, -300,-300, -60,-300, -60,460, 750,460, 750,FB),
                P(840,FB, 840,460, 1070,460, 1070,FB),                       // post 1
                P(1270,FB, 1270,460, 1900,460, 1900,FB),
                P(2000,FB, 2000,460, 2200,460, 2200,FB),                     // post 2
                P(2460,FB, 2460,460, 3050,460, 3050,FB),
                P(3140,FB, 3140,460, 3330,460, 3330,FB),                     // post 3a
                P(3560,FB, 3560,460, 3700,460, 3700,FB),                     // post 3b
                P(3850,FB, 3850,460, 4300,460, 4300,FB),
                P(4420,FB, 4420,460, 4640,460, 4640,FB),                     // post 4
                P(4900,FB, 4900,460, 5600,460, 5600,-300, 5900,-300, 5900,FB),
            },
            ramps = new List<Ramp> { new(600, 750, 60), new(1750, 1900, 60), new(2900, 3050, 60), new(4150, 4300, 60) },
            toxic = new List<Vector3> { Acid(750,1270), Acid(1900,2460), Acid(3050,3850), Acid(4300,4900) },
            signs = new List<Sign>
            {
                new(80, 250, "THE RAMPS FALL SHORT."),
                new(80, 295, "LAND ON THE POST,"),
                new(80, 340, "THEN JUMP ▲", false, "THEN JUMP (A)"),
            },
            barrels = new List<Vector2> { new(1560,460), new(2700,460), new(5300,460) },
            cells = new List<Vector2>
            {
                new(420,420), new(795,372), new(990,428), new(1190,318),
                new(1950,370), new(2130,428), new(2340,312),
                new(3100,370), new(3450,312), new(3780,328),
                new(4350,370), new(4560,428), new(4800,312), new(5150,420),
            },
            checkpoints = new List<Vector2> { new(60,460), new(1450,460), new(2600,460), new(3950,460) },
            exit = new Vector2(5450, 460),
            skylights = new List<Vector2Int> { new(200,0), new(800,1), new(1400,0), new(2000,1), new(2600,0), new(3200,1), new(3800,0), new(4400,1), new(5000,0), new(5450,1) },
            lamps = new List<Vector2> { new(1500,175), new(3950,180), new(5250,170) },
        };

        // ================= Act Two: The Devastation =================
        // The ruined city streets. Street level is y 460. Deep cracks are gaps with jagged walls (a fall is fatal),
        // toxic pits are gaps holding waste at y 500, wrecked vehicles are climbed over (VehicleDef profiles), Scampers
        // keep to their pack's strip of street, and tremors shake debris loose from the ruins over the debris stretches.

        const float Street = 460, Waste = 500;

        // The left end of a street block: a jagged crack wall going down from (x, 460).
        static IEnumerable<Vector2> CrackLeft(float x) { yield return new(x, FB); yield return new(x - 8, 690); yield return new(x + 9, 600); yield return new(x - 6, 520); yield return new(x, Street); }
        // The right end of a street block.
        static IEnumerable<Vector2> CrackRight(float x) { yield return new(x, Street); yield return new(x + 10, 505); yield return new(x - 7, 585); yield return new(x + 8, 680); yield return new(x, FB); }

        static Vector2[] Concat(IEnumerable<Vector2> a, IEnumerable<Vector2> b) { var l = new List<Vector2>(a); l.AddRange(b); return l.ToArray(); }

        // A pack of n Scampers spread across the strip x0..x1.
        static IEnumerable<ScamperDef> Pack(float x0, float x1, int n, float y = Street)
        {
            for (int i = 0; i < n; i++)
            {
                float x = Mathf.Lerp(x0 + 40, x1 - 40, n == 1 ? 0.5f : i / (float)(n - 1));
                yield return new ScamperDef(x, y, x0, x1, (i * 0.37f) % 1);
            }
        }

        // Lookouts (one, standing) and Climbers (a pack that grapples up to ledges), approved 2026-11-09
        static IEnumerable<ScamperDef> Lk(float x, float y = Street) { yield return new ScamperDef(x, y, x, x, 0, ScamperDef.Lookout); }
        static IEnumerable<ScamperDef> Climbers(float x0, float x1, int n, float y = Street)
        {
            foreach (var d in Pack(x0, x1, n, y)) yield return new ScamperDef(d.x, d.y, d.x0, d.x1, d.phase, ScamperDef.Climber);
        }

        // Reinforcements for a pack on the same strip: n Scampers that wait out of sight and drop in one after another while Rivet lingers (RivetSim.ReserveStep)
        static IEnumerable<ScamperDef> Reserve(float x0, float x1, int n, float y = Street)
        {
            for (int i = 0; i < n; i++) yield return new ScamperDef(Mathf.Lerp(x0 + 40, x1 - 40, n == 1 ? 0.5f : i / (float)(n - 1)), y, x0, x1, i, 0, true);
        }

        static List<ScamperDef> Packs(params IEnumerable<ScamperDef>[] packs) { var l = new List<ScamperDef>(); foreach (var p in packs) l.AddRange(p); return l; }

        // Level 13: the broken streets. Cars to climb, two cracks, a toxic pit, a lone Scamper under the signs, then
        // packs of two and three; tremors (from the van roof on) shake debris off the ruins before the second crack
        // and over the bus. Docs/Reviews/Level11_Flow_Review_v1.md fixes 1, 2, 4 and 5 (written when this was Level 11).
        // Thrown wrecks (Docs/Reviews/ActTwo_Orbs_Vehicles_Review_v1.md): an upturned car bridges the widest crack and
        // another is tipped up against the bus as a ramp.
        static LevelDef BrokenStreets() => new LevelDef
        {
            name = "The Broken Streets",
            xMax = 7200,
            backdrop = "city",
            polys = new List<Vector2[]>
            {
                Concat(P(-300,FB, -300,-300, -60,-300, -60,Street), CrackRight(1300)),
                Concat(CrackLeft(1460), P(1900,Street, 1900,FB)),
                Concat(P(2080,FB, 2080,Street), CrackRight(4100)),
                Concat(CrackLeft(4380), P(7120,Street, 7120,-300, 7400,-300, 7400,FB)),
            },
            toxic = new List<Vector3> { new(1900, 2080, Waste) },
            vehicles = new List<VehicleDef>
            {
                new("car", 560), new("van", 2700, flip: true),
                VehicleDef.Thrown("car", 4010, 178, 504),             // upturned across the widest crack, boot and bonnet on the lips: a bridge 90 px up
                VehicleDef.Thrown("car", 5068, 18),                   // tipped up against the bus: its roof is a ramp to the bus roof
                new("bus", 5480),
            },
            // the lone Scamper waits on screen under the signs; the pack of three sits 200 px past the checkpoint
            scampers = Packs(Pack(400, 540, 1), Pack(2380, 2680, 3), Reserve(2380, 2680, 3), Pack(4700, 5030, 4), Reserve(4700, 5030, 4)),   // Matt: bigger packs, dropping in from above
            scampersDrop = true,
            // the first Flinger (test placement, Matt approved the design 2026-11-09): on the flat past the bus, before the exit
            flingers = new List<FlingerDef> { Perched(6790, Street, 6700, 6840) },
            // the first debris ends well before the 280 px crack, so it's never jumped under falling chunks
            debris = new List<DebrisDef> { new(3500, 3900), new(5500, 6450) },
            tremorPeriod = 12, tremorLength = 3.2f, tremorFromX = 3000,   // the first tremor hits as Rivet reaches the van roof
            signs = new List<Sign>
            {
                new(150, 290, "PILED ON? F: STATIC BURST", false, "PILED ON? Y: STATIC BURST"),
                new(2150, 215, "LAND ON ONE TO FLATTEN IT"),
                new(3050, 170, "TREMORS! WATCH ABOVE"),
            },
            cells = Pts(745,280, 930,330, 1335,340, 1375,325, 1415,340, 1935,340, 1975,325, 2015,340, 2310,430, 2390,430, 2470,430, 2720,285, 2940,162, 4240,322, 4660,430, 4740,430, 4820,430, 5215,228, 5700,140, 6100,140),
            checkpoints = Pts(60,460, 1520,460, 3420,460, 4440,460, 6560,460),
            exit = new Vector2(6900, Street),
            fires = Pts(745,325, 2300,460, 3900,460, 5900,190, 6950,460),
        };

        // Level 12, Act Two's first: the fallen overpass. Its broken deck hangs over the street with the exit on top,
        // out of reach. The street runs on under it, past Scamper packs and a toxic pit, up a rubble slope onto a
        // rooftop where the Upgrade Chamber sells Glide. Then Rivet jumps off the roof edge and glides back over the
        // street to the deck. Being first, it introduces the Scampers (a lone one under the signs), Static Burst and
        // the tremors (the first one hits as Rivet reaches the street under the deck). Its one thrown wreck, an upturned
        // car leaning off the van's back across the first toxic pit, teaches that wrecks at odd angles are routes.
        static LevelDef FallenOverpass() => new LevelDef
        {
            name = "The Fallen Overpass",
            xMax = 6400,
            camMin = -200,   // the camera rises with Rivet onto the roof and the deck
            backdrop = "city",
            requires = "glide",
            polys = new List<Vector2[]>
            {
                Concat(P(-300,FB, -300,-300, -60,-300, -60,Street), CrackRight(1150)),
                Concat(CrackLeft(1350), P(2500,Street, 2500,FB)),
                Concat(P(2720,FB, 2720,Street), CrackRight(3300)),
                Concat(CrackLeft(3560), P(4760,Street, 4760,FB)),
                P(4940,FB, 4940,Street, 5100,Street, 5700,160, 6300,160, 6300,92, 6220,92, 6220,-300, 6600,-300, 6600,FB),
                P(3900,195, 3900,160, 4600,160, 4600,195),   // the overpass deck
            },
            toxic = new List<Vector3> { new(2500, 2720, Waste), new(4760, 4940, Waste) },
            vehicles = new List<VehicleDef>
            {
                new("car", 520), new("van", 1700, flip: true),
                VehicleDef.Thrown("car", 2341, 150, 490),            // upturned, leaning off the van's back across the toxic pit: a ramp down over it
            },
            scampers = Packs(Pack(380, 510, 1), Pack(1700, 2000, 3), Reserve(1700, 2000, 2), Pack(4000, 4550, 4), Reserve(4000, 4550, 3)),   // the first level: it builds up
            scampersDrop = true,
            debris = new List<DebrisDef> { new(3600, 4600, 200), new(4960, 5600) },
            tremorPeriod = 10, tremorLength = 3f, tremorFromX = 3600,
            // 18 orbs before the chamber (the deck's two come after Glide): two to spare (Matt: always one or two)
            cubby = new Cubby { x0 = 6220, x1 = 6300, top = 92, floor = 160, grants = "glide", cost = 16 },
            signs = new List<Sign>
            {
                new(150, 290, "PILED ON? F: STATIC BURST", false, "PILED ON? Y: STATIC BURST"),
                new(150, 335, "LAND ON ONE TO FLATTEN IT"),
                new(3620, 300, "TREMORS! WATCH ABOVE"),
                new(5720, -70, "UPGRADE CHAMBER ▶"),
                new(5720, 10, "GLIDE: JUMP, THEN HOLD G", true, "GLIDE: JUMP, THEN HOLD RT"),
            },
            cells = Pts(350,410, 785,280, 1250,330, 1520,410, 1835,200, 2100,160, 2520,248, 2690,340, 3430,330, 3700,410,
                        3950,410, 4850,318, 4500,410, 4985,410, 5300,320, 5550,190, 5800,115, 6100,115, 4150,120, 4300,120),
            checkpoints = Pts(60,460, 1400,460, 2800,460, 3620,460, 5900,160),
            exit = new Vector2(4000, 160),
            fires = Pts(785,325, 2150,210, 3000,460, 4300,460, 5400,330),
        };

        // Level 14: glide put to work. A crevasse too wide to jump, a toxic lake, debris over the middle blocks and a
        // long glide off a van's roof over a second crevasse, with three packs of Scampers along the way. Thrown wrecks: a car
        // dropped nose-down on another at the lake's edge (the launch over it) and one dropped on the van (a higher perch).
        static LevelDef BurningBlocks() => new LevelDef
        {
            name = "The Burning Blocks",
            xMax = 7600,
            camMin = -150,
            backdrop = "city",
            polys = new List<Vector2[]>
            {
                Concat(P(-300,FB, -300,-300, -60,-300, -60,Street), CrackRight(1000)),
                Concat(CrackLeft(1700), P(3000,Street, 3000,FB)),
                Concat(P(3800,FB, 3800,Street), CrackRight(5500)),
                Concat(CrackLeft(6350), P(7500,Street, 7500,-300, 7800,-300, 7800,FB)),
            },
            toxic = new List<Vector3> { new(3000, 3800, Waste) },
            vehicles = new List<VehicleDef>
            {
                new("car", 2500),
                VehicleDef.Thrown("car", 2608, -16, 379),             // dropped nose-down on it, bonnet over the lake: the launch for the glide across
                new("van", 4800, flip: true),
                VehicleDef.Thrown("car", 5010, 0, 198),               // dropped on the van's roof: a perch 135 px higher to glide off
            },
            scampers = Packs(Pack(2000, 2450, 4), Reserve(2000, 2450, 3), Pack(4100, 4700, 5), Reserve(4100, 4700, 4), Pack(6700, 7150, 5), Reserve(6700, 7150, 5)),
            scampersDrop = true,
            debris = new List<DebrisDef> { new(3900, 5100), new(6500, 7200) },
            tremorPeriod = 9, tremorLength = 3.5f, tremorPhase = 0.5f,
            signs = new List<Sign> { new(150, 300, "TOO FAR? JUMP, THEN HOLD G", false, "TOO FAR? JUMP, THEN HOLD RT") },
            cells = Pts(2040,430, 2120,430, 2200,430, 2280,430, 2830,163, 3200,195, 3420,192, 3640,218, 4290,430, 4370,430, 4450,430, 4530,430, 4815,285, 5195,15, 5650,-2, 5950,50, 6250,95, 7030,430, 7110,430, 7190,430),
            checkpoints = Pts(60,460, 1760,460, 3860,460, 6460,460),
            exit = new Vector2(7300, Street),
            // the Burning Blocks: fires all along, at least one always in frame (art pass v1, item 9)
            fires = Pts(500,460, 1150,460, 1900,460, 2545,378, 3400,500, 3950,460, 4500,460, 5045,133, 5800,460, 6550,460, 7000,460, 7350,460),
        };
    }
}
