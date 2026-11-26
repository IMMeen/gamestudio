using System.Collections.Generic;
using UnityEngine;

namespace Rivet.Sim
{
    // Deep Storage's climb (Matt, 2026-11-04: fifteen levels, ascending from the bowels of the facility to the surface
    // edge where The Watcher waits). The ten levels between the five originals, by stratum:
    //   the Cradle Deck (1-3): 2 The Cable Trenches
    //   the Sentry Galleries (4-7): 4 The Coolant Locks, 5 The Patrol Ring, 6 The Crossfire Gallery
    //   the Drone Works (8-11): 8 The Cargo Stacks, 9 The Sparker Nest, 11 The Hatch Floors
    //   the Threshold (12-14): 12 The Ventilation Spine, 13 The Blackout Halls, 14 The Threshold
    // Each teaches one thing, then the next tests it. Every number is a starting value checked by DeepStorageClimbTests
    // (a bot finishes each level, and every layout holds at most 20 orbs). Fields are never inside a Roller's patrol
    // (a live field destroys a Roller that drives into it), except where luring it in is the point.
    public static partial class Levels
    {
        // Level 2: Jump and nothing else. Pits 140-200 px wide (a single jump carries about 280 at a roll), steps up to
        // 100 px, a low cable run to roll under, and orbs over every pit and block that ask for a jump to collect. No
        // enemies; the strip lights die one by one along the way (the Watcher following him).
        static LevelDef CableTrenches() => new LevelDef
        {
            name = "The Cable Trenches",
            xMax = 5600,
            backdrop = "vault",
            polys = new List<Vector2[]>
            {
                P(-300,FB, -300,-300, -60,-300, -60,460, 900,460, 900,FB),
                P(1040,FB, 1040,460, 1240,460, 1240,380, 1400,380, 1400,460, 1760,460, 1760,FB),
                P(1910,FB, 1910,400, 2600,400, 2600,340, 2900,340, 2900,FB),
                P(3080,FB, 3080,340, 3500,340, 3500,460, 4100,460, 4100,FB),
                P(4300,FB, 4300,460, 4800,460, 4800,360, 5000,360, 5000,460, 5520,460, 5520,-300, 5800,-300, 5800,FB),
                P(3600,-300, 4050,-300, 4050,300, 3600,300),     // the low cable run
            },
            pits = new List<Vector3> { new(900, 1040, 460), new(1760, 1910, 460), new(2900, 3080, 460), new(4100, 4300, 460) },
            cells = Pts(300,420, 600,420, 970,360, 1320,300, 1600,420, 1835,330, 2200,360, 2450,360, 2750,250, 2990,270,
                        3300,300, 3800,420, 4200,370, 4900,280, 5250,420),
            checkpoints = Pts(60,460),   // the start only: no checkpoints in Deep Storage since v0.10.3 (Matt)
            exit = new Vector2(5400, 460),
            strips = Strips(300,40,0, 1000,40,1, 1700,40,2, 2400,40,1, 3100,40,2, 3800,300,2, 4500,40,1, 5200,40,0),
            monitors = Pts(2250,160, 4600,150),
            emergency = Pts(700,200, 2000,220, 3300,200, 5100,200),
        };

        // Level 4: fields while jumping. Fields stand on ledges and just past pit landings (always with 200+ px of run-up),
        // too tall to jump over, so every one is timed. The off-time drops from 1.4 to 1.3 s; one faults. A single Roller
        // guards the last stretch with a barrier to hide behind, and a field it can be lured into.
        static LevelDef CoolantLocks() => new LevelDef
        {
            name = "The Coolant Locks",
            xMax = 5900,
            backdrop = "vault",
            polys = new List<Vector2[]>
            {
                P(-300,FB, -300,-300, -60,-300, -60,460, 1000,460, 1000,FB),
                P(1160,FB, 1160,400, 2200,400, 2200,330, 2700,330, 2700,FB),
                P(2880,FB, 2880,400, 3700,400, 3700,460, 5820,460, 5820,-300, 6100,-300, 6100,FB),
            },
            pits = new List<Vector3> { new(1000, 1160, 460), new(2700, 2880, 460) },
            crates = new List<Rect> { new(4200, 380, 50, 80) },
            zappers = new List<ZapperDef>
            {
                Field(600, 200, off: 1.3f),
                Field(1500, 150, 400, off: 1.3f, phase: 0.2f), Field(1850, 150, 400, off: 1.3f, phase: 0.65f),
                Field(2450, 80, 330, off: 1.3f, phase: 0.4f),
                Field(3150, 150, 400, fault: 3), Field(3450, 150, 400, off: 1.3f, phase: 0.3f),
                Field(4000, 200, off: 1.3f, phase: 0.8f),
                Field(5300, 200, off: 1.3f, phase: 0.5f),
            },
            rollers = new List<RollerDef> { new(4700, 460, 4450, 5000, -1, chaseX0: 4050) },
            cells = Pts(300,420, 800,420, 1080,360, 1330,360, 1680,360, 2050,360, 2350,290, 2600,290, 2790,280, 3000,360,
                        3300,360, 3600,360, 4225,330, 4900,420, 5550,420),
            checkpoints = Pts(60,460),   // the start only: no checkpoints in Deep Storage since v0.10.3 (Matt)
            exit = new Vector2(5700, 460),
            strips = Strips(300,40,1, 1000,40,0, 1700,40,2, 2400,40,1, 3100,40,0, 3800,40,2, 4500,40,1, 5300,40,0),
            monitors = Pts(2000,150, 4600,170),
            glimpses = new List<Vector4> { new(2950, 3300, 215, 0) },   // glimpse 1: it glides past a slot as he lands from the second pit
            emergency = Pts(700,210, 2500,170, 3800,200, 5500,200),
        };

        // Level 5: Rollers, properly. Three of them, each with a barrier in front of its patrol; the middle one sits
        // just past a slow field it can be lured into (the Sentry Halls trick, met here first). One pit.
        static LevelDef PatrolRing() => new LevelDef
        {
            name = "The Patrol Ring",
            xMax = 6000,
            backdrop = "vault",
            polys = new List<Vector2[]>
            {
                P(-300,FB, -300,-300, -60,-300, -60,460, 2600,460, 2600,FB),
                P(2780,FB, 2780,460, 5920,460, 5920,-300, 6200,-300, 6200,FB),
            },
            pits = new List<Vector3> { new(2600, 2780, 460) },
            crates = new List<Rect> { new(850, 380, 50, 80), new(2900, 380, 50, 80), new(4300, 380, 50, 80) },
            zappers = new List<ZapperDef>
            {
                Field(2000, 200, phase: 0.3f),
                Field(3100, 200, on: 1.2f, off: 1.8f, phase: 0.6f),   // the lure
                Field(5450, 200, phase: 0.2f),
            },
            rollers = new List<RollerDef>
            {
                new(1300, 460, 1050, 1550, -1),
                new(3500, 460, 3250, 3750, -1, chaseX0: 3000),
                new(4800, 460, 4550, 5100, -1),
            },
            cells = Pts(400,420, 875,330, 1150,420, 1450,420, 1800,420, 2690,360, 2925,330, 3300,420, 3600,420, 4000,420,
                        4325,330, 4700,420, 5000,420, 5300,420, 5700,420),
            checkpoints = Pts(60,460),   // the start only: no checkpoints in Deep Storage since v0.10.3 (Matt)
            exit = new Vector2(5800, 460),
            strips = Strips(400,40,0, 1100,40,1, 1800,40,0, 2500,40,2, 3200,40,1, 3900,40,0, 4600,40,1, 5300,40,0),
            monitors = Pts(2300,150, 4500,150),
            emergency = Pts(200,220, 2690,200, 4000,210, 5600,200),
        };

        // Level 6: the exam on one jump. Four Rollers, two of them facing each other across a barrier on a raised gallery,
        // three pits, six fields with 1.2-1.3 s off-times and two faults. Last level before the Double Jump bay.
        static LevelDef CrossfireGallery() => new LevelDef
        {
            name = "The Crossfire Gallery",
            xMax = 6200,
            backdrop = "vault",
            polys = new List<Vector2[]>
            {
                P(-300,FB, -300,-300, -60,-300, -60,460, 1400,460, 1400,FB),
                P(1580,FB, 1580,460, 2000,460, 2000,380, 2900,380, 2900,460, 3400,460, 3400,FB),
                P(3600,FB, 3600,460, 4800,460, 4800,FB),
                P(4980,FB, 4980,460, 6120,460, 6120,-300, 6400,-300, 6400,FB),
            },
            pits = new List<Vector3> { new(1400, 1580, 460), new(3400, 3600, 460), new(4800, 4980, 460) },
            crates = new List<Rect> { new(650, 380, 50, 80), new(2440, 300, 50, 80), new(5150, 380, 50, 80) },
            zappers = new List<ZapperDef>
            {
                Field(900, 200, on: 1.7f, off: 1.3f),
                Field(1800, 200, off: 1.3f, phase: 0.4f),
                Field(3150, 200, fault: 5),
                Field(3950, 200, off: 1.3f, phase: 0.7f),
                Field(4400, 200, fault: 11),
                Field(5650, 200, on: 1.7f, off: 1.2f, phase: 0.2f),
            },
            rollers = new List<RollerDef>
            {
                new(1150, 460, 1000, 1300, -1),
                new(2200, 380, 2060, 2380, 1),     // the crossfire: facing each other across the barrier
                new(2700, 380, 2560, 2840, -1),
                new(5400, 460, 5250, 5500, -1),
            },
            cells = Pts(350,420, 675,330, 1200,420, 1490,360, 1700,420, 2100,320, 2465,250, 2800,320, 3200,420, 3500,360,
                        3800,420, 4150,420, 4600,420, 4890,360, 5400,420, 5900,420),
            checkpoints = Pts(60,460),   // the start only: no checkpoints in Deep Storage since v0.10.3 (Matt)
            exit = new Vector2(6000, 460),
            strips = Strips(300,40,1, 1000,40,2, 1700,40,0, 2400,40,1, 3100,40,2, 3800,40,0, 4500,40,1, 5200,40,2, 5900,40,0),
            monitors = Pts(1900,150, 3000,150, 4500,150),
            emergency = Pts(500,210, 2450,170, 3500,200, 4890,200, 5950,330),
        };

        // Level 8: the Double Jump, enjoyed. Cargo racks 170-190 px tall (a single jump rises about 129), a two-step stack,
        // a 360 px gap and a crate block; just two Rollers on the floor and two fields.
        static LevelDef CargoStacks() => new LevelDef
        {
            name = "The Cargo Stacks",
            xMax = 6000,
            backdrop = "vault",
            polys = new List<Vector2[]>
            {
                P(-300,FB, -300,-300, -60,-300, -60,460, 900,460, 900,290, 1300,290, 1300,460, 1800,460, 1800,270,
                  2100,270, 2100,120, 2400,120, 2400,280, 2900,280, 2900,460, 3300,460, 3300,FB),
                P(3660,FB, 3660,460, 4400,460, 4400,300, 4600,300, 4600,460, 5920,460, 5920,-300, 6200,-300, 6200,FB),
            },
            pits = new List<Vector3> { new(3300, 3660, 460) },
            zappers = new List<ZapperDef> { Field(1550, 180, phase: 0.3f), Field(4800, 200, off: 1.3f, phase: 0.6f) },
            rollers = new List<RollerDef> { new(4000, 460, 3800, 4250, -1), new(5250, 460, 4950, 5550, -1) },
            cells = Pts(400,420, 800,420, 1100,230, 1550,420, 1950,210, 2250,70, 2650,230, 3100,420, 3480,330, 3900,420,
                        4500,240, 4700,420, 5050,420, 5350,420, 5650,420),
            checkpoints = Pts(60,460),   // the start only: no checkpoints in Deep Storage since v0.10.3 (Matt)
            exit = new Vector2(5800, 460),
            strips = Strips(400,40,0, 1100,40,1, 1700,40,0, 2500,40,2, 3200,40,0, 3900,40,1, 4600,40,0, 5300,40,2),
            monitors = Pts(3480,170, 5000,150),
            glimpses = new List<Vector4> { new(3700, 4300, 190, 1) },   // glimpse 2: its silhouette rises past a backlit slot, going up ahead of him
            emergency = Pts(600,210, 2700,200, 3480,220, 5500,200),
        };

        // Level 9: Sparkers, met safely. One hovers alone over an open floor first (roll out of its ring); then two wall
        // docks send pairs while Rivet is near, with a step and a pit to cross under them; a Roller guards the end.
        static LevelDef SparkerNest() => new LevelDef
        {
            name = "The Sparker Nest",
            xMax = 6000,
            backdrop = "vault",
            polys = new List<Vector2[]>
            {
                P(-300,FB, -300,-300, -60,-300, -60,460, 2300,460, 2300,FB),
                P(2480,FB, 2480,460, 3600,460, 3600,330, 3900,330, 3900,460, 5920,460, 5920,-300, 6200,-300, 6200,FB),
            },
            pits = new List<Vector3> { new(2300, 2480, 460) },
            crates = new List<Rect> { new(4980, 380, 50, 80) },
            zappers = new List<ZapperDef> { Field(800, 200, off: 1.3f), Field(4300, 200, off: 1.3f, phase: 0.5f) },
            sparkers = new List<SparkerDef> { new(1300, 260, 1100, 1500) },
            docks = new List<DockDef> { new(2700, 200, 1, 2700, 3500), new(4900, 200, -1, 4200, 4900) },
            rollers = new List<RollerDef> { new(5350, 460, 5150, 5600, -1) },
            cells = Pts(300,420, 600,420, 1000,420, 1300,420, 1600,420, 2000,420, 2390,360, 2800,420, 3200,420, 3750,270,
                        4100,420, 4600,420, 5005,330, 5400,420, 5750,420),
            checkpoints = Pts(60,460),   // the start only: no checkpoints in Deep Storage since v0.10.3 (Matt)
            exit = new Vector2(5800, 460),
            strips = Strips(300,40,0, 1000,40,1, 1700,40,0, 2400,40,2, 3100,40,1, 3800,40,0, 4500,40,2, 5200,40,1),
            monitors = Pts(1900,150, 4100,150),
            emergency = Pts(500,210, 2390,200, 3750,180, 5600,200),
        };

        // Level 11: the Slam, enjoyed. Twice the way on is a deck that dead-ends in a wall: Slam through its hatch into the
        // low room underneath and roll on. The second room has a Roller right under the hatch (the Slam wrecks it) and
        // another patrols the deck above. Four fields and one dock after.
        static LevelDef HatchFloors() => new LevelDef
        {
            name = "The Hatch Floors",
            xMax = 6000,
            backdrop = "vault",
            polys = new List<Vector2[]>
            {
                P(-300,FB, -300,-300, -60,-300, -60,460, 5920,460, 5920,-300, 6200,-300, 6200,FB),
                P(1200,460, 1200,300, 1260,300, 1260,460),                 // the first deck: its step,
                P(1260,300, 2000,300, 2000,320, 1260,320), P(2120,300, 2400,300, 2400,320, 2120,320),
                P(2400,-300, 2460,-300, 2460,320, 2400,320),               // and the wall it dead-ends in
                P(3000,460, 3000,290, 3060,290, 3060,460),                 // the second deck
                P(3060,290, 3700,290, 3700,310, 3060,310), P(3820,290, 4300,290, 4300,310, 3820,310),
                P(4300,-300, 4360,-300, 4360,310, 4300,310),
            },
            hatches = new List<Rect> { new(2000, 300, 120, 20), new(3700, 290, 120, 20) },
            zappers = new List<ZapperDef>
            {
                Field(800, 200, phase: 0.2f), Field(2750, 200, phase: 0.4f), Field(4700, 200, off: 1.3f), Field(5200, 200, fault: 9),
            },
            rollers = new List<RollerDef>
            {
                new(1000, 460, 900, 1120, -1),
                new(3300, 290, 3120, 3420, -1),
                new(3900, 460, 3800, 4250, -1),     // right under the second hatch
            },
            docks = new List<DockDef> { new(5500, 200, -1, 4700, 5500) },
            cells = Pts(400,420, 650,420, 1230,250, 1600,250, 1900,250, 2060,380, 2300,420, 2600,420, 3030,240, 3250,240,
                        3760,380, 4100,420, 4600,420, 5000,420, 5400,420, 5750,420),
            checkpoints = Pts(60,460),   // the start only: no checkpoints in Deep Storage since v0.10.3 (Matt)
            exit = new Vector2(5800, 460),
            strips = Strips(400,40,0, 1100,40,1, 1800,40,0, 2600,40,2, 3300,40,0, 4000,40,1, 4800,40,0, 5500,40,2),
            monitors = Pts(1800,150, 3500,140),
            emergency = Pts(600,210, 2600,200, 4500,200, 5600,200),
        };

        // Level 12: the second shaft, taller than the Drone Shaft (2,700 px). At its foot, a free bay with its own look
        // gives Rivet a fourth hexagon for the Threshold. Gantries 170 px apart, five Sparker docks
        // up the walls, a Roller on the wide ledge at the first landing, a field across the second, and at the top a
        // hatch to Slam through into the exit room (as in Level 10).
        static LevelDef VentilationSpine() => new LevelDef
        {
            name = "The Ventilation Spine",
            backdrop = "vault",
            vertical = true, roof = -2650, xMax = 1180,
            polys = new List<Vector2[]>
            {
                P(-300,FB, -300,-3000, -60,-3000, -60,460, 1180,460, 1180,392, 1100,392, 1100,-3000, 1400,-3000, 1400,FB),
                P(440,-560, 1100,-560, 1100,-540, 440,-540),                // the first landing, off to the right of the gantry under it (v0.10.2: it covered it, Matt)
                P(500,-1240, 1100,-1240, 1100,-1220, 500,-1220),            // the second
                P(260,-2240, 260,-2260, 820,-2260, 820,-2240),              // the top floor, left of the hatch
                P(940,-2240, 940,-2260, 1100,-2260, 1100,-2240),            // and right of it
                P(680,-2080, 680,-2240, 700,-2240, 700,-2100, 1100,-2100, 1100,-2080),   // the exit room's wall and floor
            },
            hatches = new List<Rect> { new(820, -2260, 120, 20) },
            cubby = new Cubby { x0 = 1100, x1 = 1180, top = 392, floor = 460, grants = "hexagon", cost = 0 },   // free: the fourth hexagon, at the foot of the shaft
            catwalks = Gantries(80,290,300,0, 430,120,300,0, 780,-50,300,0, 430,-220,300,0, 80,-390,300,0,
                                700,-730,300,0, 350,-900,300,0, 0,-1070,300,0,
                                150,-1410,300,0, 550,-1580,300,0, 800,-1750,300,0, 400,-1920,300,0, -40,-2090,300,0),
            rollers = new List<RollerDef> { new(760, -560, 480, 1060, -1) },
            zappers = new List<ZapperDef> { Field(800, -1440, -1240, off: 1.3f, phase: 0.3f), Field(500, -2460, -2260, fault: 6) },
            docks = new List<DockDef>
            {
                new(-60, 180, 1, 40, 1000), new(1100, -300, -1, 40, 1000), new(-60, -1000, 1, 40, 1000, 5.5f),
                new(1100, -1600, -1, 40, 1000, 5.5f), new(-60, -1900, 1, 40, 1000, 5f),
            },
            cells = Pts(230,250, 580,80, 930,-90, 580,-260, 230,-430, 600,-600, 850,-770, 500,-940, 150,-1110, 700,-1280,
                        950,-1280, 300,-1450, 700,-1620, 950,-1790, 550,-1960, 110,-2130, 400,-2300, 1000,-2300),
            checkpoints = Pts(60,460),   // the start only: no checkpoints in Deep Storage since v0.10.3 (Matt)
            exit = new Vector2(980, -2100),
            strips = Strips(240,380,0, 300,-100,2, 800,-480,1, 400,-860,2, 600,-1300,0, 500,-1700,2, 300,-2200,1),
            monitors = Pts(860,160, 820,-1000, 300,-1800),
            glimpses = new List<Vector4> { new(-1200, 700, -1500, 2) },   // glimpse 3: it peers down the shaft at him from above the second landing
            emergency = Pts(1040,200, -10,-300, 1040,-820, -10,-1150, 1040,-1500, -10,-1950, 1040,-2350),
        };

        // Level 13: everything, in the dark. Most strip lights are dead; the fields' glow and the monitors light the way.
        // Six fields (off-times 1.1-1.2 s, two faulty), four Rollers, three docks, two pits and a tall crate stack.
        static LevelDef BlackoutHalls() => new LevelDef
        {
            name = "The Blackout Halls",
            xMax = 6600,
            backdrop = "vault",
            polys = new List<Vector2[]>
            {
                P(-300,FB, -300,-300, -60,-300, -60,460, 1500,460, 1500,380, 2300,380, 2300,FB),
                P(2480,FB, 2480,380, 2900,380, 2900,460, 4100,460, 4100,FB),
                P(4300,FB, 4300,460, 4900,460, 4900,290, 5300,290, 5300,460, 6520,460, 6520,-300, 6800,-300, 6800,FB),
            },
            pits = new List<Vector3> { new(2300, 2480, 380), new(4100, 4300, 460) },
            crates = new List<Rect> { new(850, 380, 50, 80) },
            zappers = new List<ZapperDef>
            {
                Field(600, 200, on: 1.7f, off: 1.2f),
                Field(1800, 120, 380, off: 1.2f, phase: 0.3f), Field(2100, 120, 380, fault: 13),
                Field(3300, 200, off: 1.2f, phase: 0.6f), Field(3750, 200, off: 1.2f, phase: 0.1f, fault: 4),
                Field(5800, 200, on: 1.8f, off: 1.1f, phase: 0.5f),
            },
            rollers = new List<RollerDef>
            {
                new(1200, 460, 1000, 1400, -1),
                new(2700, 380, 2560, 2850, -1),
                new(3500, 460, 3400, 3620, -1),
                new(5100, 290, 4960, 5240, -1),
            },
            docks = new List<DockDef> { new(1300, 200, 1, 1300, 2200), new(4000, 200, -1, 3300, 4000), new(6000, 200, -1, 5400, 6000, 5f) },
            cells = Pts(300,420, 1000,420, 1300,420, 1700,340, 2000,340, 2390,300, 2700,340, 3100,420, 3500,420, 3950,420,
                        4200,370, 4600,420, 5100,230, 5450,420, 5700,420, 6100,420, 6350,420),
            checkpoints = Pts(60,460),   // the start only: no checkpoints in Deep Storage since v0.10.3 (Matt)
            exit = new Vector2(6400, 460),
            strips = Strips(400,40,2, 1100,40,2, 1800,40,1, 2500,40,2, 3200,40,2, 3900,40,1, 4600,40,2, 5300,40,2, 6000,40,1),
            monitors = Pts(2390,150, 4200,150, 6200,150),
            emergency = Pts(600,210, 2390,200, 3200,200, 4700,200, 6300,200),
        };

        // Level 14: the last gauntlet, just under the warehouse foundations. A Roller behind a barrier, a hatch deck with a
        // Roller on it and one under it, fields with 1.1-1.2 s off-times, docks over the pits and the raised gallery; then
        // the last field and a quiet run of orbs to the Well's door.
        static LevelDef Threshold() => new LevelDef
        {
            name = "The Threshold",
            xMax = 6800,
            backdrop = "vault",
            polys = new List<Vector2[]>
            {
                P(-300,FB, -300,-300, -60,-300, -60,460, 1400,460, 1400,FB),
                P(1580,FB, 1580,460, 3800,460, 3800,FB),
                P(2100,460, 2100,300, 2160,300, 2160,460),                 // the hatch deck: its step,
                P(2160,300, 2800,300, 2800,320, 2160,320), P(2920,300, 3200,300, 3200,320, 2920,320),
                P(3200,-300, 3260,-300, 3260,320, 3200,320),               // and its wall
                P(3980,FB, 3980,460, 4500,460, 4500,380, 5200,380, 5200,460, 6720,460, 6720,-300, 7000,-300, 7000,FB),
            },
            pits = new List<Vector3> { new(1400, 1580, 460), new(3800, 3980, 460) },
            hatches = new List<Rect> { new(2800, 300, 120, 20) },
            crates = new List<Rect> { new(680, 380, 50, 80) },
            zappers = new List<ZapperDef>
            {
                Field(500, 200, off: 1.2f, phase: 0.2f),
                Field(1850, 200, off: 1.2f, phase: 0.6f, fault: 8),
                Field(3500, 200, off: 1.1f, phase: 0.4f),
                Field(4250, 200, off: 1.1f, phase: 0.9f),
                Field(5450, 200, on: 1.8f, off: 1.1f, phase: 0.35f, fault: 14),
            },
            rollers = new List<RollerDef>
            {
                new(950, 460, 800, 1200, -1),
                new(2350, 300, 2220, 2500, -1),
                new(3050, 460, 2950, 3150, -1),      // under the hatch
                new(4850, 380, 4650, 5050, -1),
                new(5900, 460, 5700, 6100, -1),
            },
            docks = new List<DockDef>
            {
                new(1580, 200, 1, 1600, 2100), new(3800, 200, -1, 3300, 3800), new(4500, 150, 1, 4500, 5200), new(5400, 200, 1, 5400, 5900),
            },
            cells = Pts(250,420, 680,330, 1100,420, 1490,360, 1750,420, 2130,250, 2450,250, 2860,380, 3100,420, 3650,420,
                        3890,360, 4150,420, 4700,330, 5000,330, 5600,420, 6200,420, 6300,380, 6400,420, 6500,380),
            checkpoints = Pts(60,460),   // the start only: no checkpoints in Deep Storage since v0.10.3 (Matt)
            exit = new Vector2(6600, 460),
            strips = Strips(300,40,2, 1000,40,1, 1700,40,2, 2400,40,2, 3100,40,1, 3800,40,2, 4500,40,2, 5200,40,1, 5900,40,0, 6500,40,0),
            monitors = Pts(2500,140, 4000,150, 6300,140),
            emergency = Pts(400,210, 1490,200, 3650,200, 4850,250, 6650,330),
        };
    }
}
