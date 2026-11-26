using System.Collections.Generic;
using UnityEngine;

namespace Rivet.Sim
{
    // Act One, Deep Storage (spec v1.13 section 21): the buried vault under the warehouse, run by the Watcher. Corridors
    // of faulty security, each level teaching one thing on the way up. This file holds the five original levels, now
    // 1, 3, 7, 10 and 15 of fifteen (Matt, 2026-11-04): rolling and buying Jump (1), timing energy fields and the first
    // Roller (3), Rollers, cover and buying Double Jump (7), climbing past Sparkers and buying Slam (10), and The
    // Watcher (15). The ten between them are in Levels.DeepStorageClimb.cs. Backdrop "vault": hexagonal vault panels, strip lights (many stuttering or dead) and red
    // emergency lamps. Every number is a starting value checked by DeepStorageTests.
    public static partial class Levels
    {
        // A Deep Storage field from the floor (or a step) at y up to top, with the spec's starting rhythm unless given.
        static ZapperDef Field(float x, float top, float y = 460, float on = 1.6f, float off = 1.4f, float phase = 0, int fault = 0)
            => ZapperDef.Field(x, top, y, on, off, phase, fault);

        static List<Vector3> Strips(params float[] xys) { var l = new List<Vector3>(); for (int i = 0; i < xys.Length; i += 3) l.Add(new Vector3(xys[i], xys[i + 1], xys[i + 2])); return l; }

        // Level 1: Rivet wakes on the chamber floor beside the dead stasis cradle with no jump. Tremor-tilted floor plates
        // are ramps that launch him over the cable trenches (the old Loading Floor's measured layout); the Jump bay sits
        // under the exit ledge. Eight orbs are reachable without a jump (the bay costs 6); the one over the exit ledge and the
        // four stacked at the start ask for the jump (backtracking). No enemies.
        static LevelDef StasisVault() => new LevelDef
        {
            name = "The Stasis Vault",
            xMax = 5900,
            backdrop = "vault",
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
            pits = new List<Vector3> { new(1750, 1870, 460), new(3200, 3340, 460), new(4650, 4775, 460) },
            cubby = new Cubby { x0 = 5800, x1 = 5880, top = 392, floor = 460, grants = "jump", cost = 6 },
            signs = new List<Sign>
            {
                new(720, 300, "ROLL  ◀  ▶"),   // clear of the cradle and the hanging cable
                new(1430, 290, "BUILD SPEED. RAMPS LAUNCH."),
                new(5560, 420, "CHARGING BAY ▶"),
                new(5490, 300, "JUMP  ▲", true, "JUMP  (A)"),
            },
            cells = new List<Vector2>
            {
                new(520,420), new(1815,370), new(2700,420), new(3270,360), new(4150,420), new(4712,360),
                new(5250,420), new(5500,420), new(5670,320), new(-40,380), new(-40,320), new(-40,350), new(-40,290),
            },
            checkpoints = Pts(60,460),   // the start only: no checkpoints in Deep Storage since v0.10.3 (Matt)
            exit = new Vector2(5705, 350),
            sparks = new List<Vector3> { new(370, 345, 16) },   // the cable that fell in the intro (DeepStorageVisuals.CableX, tip y 352): live
            strips = Strips(400,40,0, 1100,40,1, 1800,40,2, 2500,40,0, 3200,40,1, 3900,40,0, 4600,40,2, 5300,40,1),
            monitors = new List<Vector2> { new(2150, 150), new(3550, 150) },
            emergency = new List<Vector2> { new(760, 200), new(2900, 210), new(4300, 200), new(5600, 190) },
        };

        // Level 3: low corridors laced with energy fields. One alone under WAIT FOR THE FLICKER, then fields on steps,
        // then a run of three with offset rhythms (a wave to follow), then one that faults. A single Roller waits at the
        // end behind cover, so its beam and pursuit are met once before the Sentry Galleries. Jumping in use: the steps and the Roller.
        static LevelDef SecurityCorridor() => new LevelDef
        {
            name = "The Security Corridor",
            xMax = 5600,
            backdrop = "vault",
            polys = new List<Vector2[]>
            {
                P(-300,FB, -300,-300, -60,-300, -60,460, 1700,460, 1700,400, 1950,400, 1950,340, 2200,340, 2200,280, 2450,280, 2450,460,
                  5520,460, 5520,-300, 5800,-300, 5800,FB),
                P(700,-300, 1500,-300, 1500,250, 700,250),       // low corridor 1
                P(2750,-300, 3850,-300, 3850,250, 2750,250),     // low corridor 2: the wave
                P(4350,-300, 5520,-300, 5520,250, 4350,250),     // the last corridor
            },
            crates = new List<Rect> { new(4700, 380, 50, 80) },   // cover from the Roller's beam
            zappers = new List<ZapperDef>
            {
                Field(1100, 250),
                Field(1830, 190, 400, phase: 0.2f), Field(2080, 130, 340, phase: 0.55f),
                Field(3050, 250, on: 1.4f, off: 1.6f, phase: 0f), Field(3250, 250, on: 1.4f, off: 1.6f, phase: 0.85f), Field(3450, 250, on: 1.4f, off: 1.6f, phase: 0.7f),
                Field(4100, 180, fault: 7),
            },
            rollers = new List<RollerDef> { new(5150, 460, 4900, 5350, -1) },
            signs = new List<Sign>
            {
                new(420, 300, "WAIT FOR THE FLICKER"),
                new(2600, 300, "FOLLOW THE WAVE"),
                new(3980, 120, "THIS ONE IS FAULTY"),
                new(4500, 330, "JUMP THE BEAM ▲", false, "JUMP THE BEAM (A)"),
            },
            cells = new List<Vector2>
            {
                new(350,420), new(600,380), new(1000,420), new(1300,420), new(1820,360), new(2080,300), new(2330,240),
                new(2620,420), new(3150,420), new(3350,420), new(3700,420), new(4100,420), new(4600,420), new(5000,320),
            },
            checkpoints = Pts(60,460),   // the start only: no checkpoints in Deep Storage since v0.10.3 (Matt)
            exit = new Vector2(5400, 460),
            strips = Strips(300,40,0, 1100,250,1, 1700,40,0, 2300,40,2, 3000,250,0, 3600,250,1, 4100,40,1, 4800,250,0, 5300,250,2),
            monitors = new List<Vector2> { new(1690, 130) },
            emergency = new List<Vector2> { new(600, 230), new(2550, 200), new(3950, 230), new(5450, 330) },
        };

        // Level 7: wide halls patrolled by Rollers, blast barriers to hide behind, pits, and live fields to lure them into.
        // The Double Jump bay (30) opens the high exit ledge, 190 px up: out of single-jump reach.
        static LevelDef SentryHalls() => new LevelDef
        {
            name = "The Sentry Halls",
            xMax = 6200,
            backdrop = "vault",
            requires = "double",
            polys = new List<Vector2[]>
            {
                P(-300,FB, -300,-300, -60,-300, -60,460, 1500,460, 1500,FB),
                P(1720,FB, 1720,460, 3000,460, 3000,FB),
                P(3240,FB, 3240,460, 6100,460, 6100,392, 6020,392, 6020,-300, 6300,-300, 6300,FB),
                P(5800,290, 5800,270, 6020,270, 6020,290),       // the high exit ledge
            },
            pits = new List<Vector3> { new(1500, 1720, 460), new(3000, 3240, 460) },
            crates = new List<Rect> { new(760, 380, 50, 80), new(3480, 380, 50, 80), new(4120, 380, 50, 80) },   // blast barriers
            zappers = new List<ZapperDef> { Field(2240, 200, phase: 0.3f), Field(4880, 200, on: 1.2f, off: 1.8f, phase: 0.6f) },
            rollers = new List<RollerDef>
            {
                new(1200, 460, 950, 1450, -1),
                new(2700, 460, 2420, 2950, -1, chaseX0: 2150),    // lure it left: keeping him in range from beyond the field parks it in it
                new(3800, 460, 3600, 4040, -1),
                new(4500, 460, 4220, 4760, -1),
            },
            cubby = new Cubby { x0 = 6020, x1 = 6100, top = 392, floor = 460, grants = "double", cost = 30 },   // 30 since 2026-11-04 (Matt): five levels of orbs come before it
            signs = new List<Sign>
            {
                new(300, 300, "HIDE BEHIND THE BARRIERS"),
                new(1900, 300, "LURE IT INTO THE FIELD"),
                new(5600, 420, "CHARGING BAY ▶"),
                new(5560, 200, "DOUBLE JUMP  ▲▲", true, "DOUBLE JUMP: A, A"),
            },
            cells = new List<Vector2>
            {
                new(400,420), new(785,330), new(1100,420), new(1610,330), new(2000,420), new(2600,420), new(3120,330),
                new(3505,330), new(3900,420), new(4145,330), new(4600,420), new(5300,420), new(5910,230),
            },
            checkpoints = Pts(60,460),   // the start only: no checkpoints in Deep Storage since v0.10.3 (Matt)
            exit = new Vector2(5860, 270),
            strips = Strips(400,40,1, 1100,40,0, 1900,40,2, 2600,40,0, 3500,40,1, 4300,40,0, 5000,40,2, 5700,40,0),
            monitors = new List<Vector2> { new(2080, 150), new(3900, 150) },
            emergency = new List<Vector2> { new(200, 220), new(1610, 200), new(3120, 200), new(5300, 210) },
        };

        // Level 10: a vertical maintenance shaft. Double-jump up zig-zag gantries 170 px apart (a single jump rises about
        // 129) while Sparkers drop from wall docks. The Slam bay is halfway up; above it a Roller patrols a gantry and a
        // sign shows jump, then F / (Y), to crush it. At the top the exit room sits under a hatch only a Slam breaks.
        static LevelDef DroneShaft() => new LevelDef
        {
            name = "The Drone Shaft",
            backdrop = "vault",
            vertical = true, roof = -1800, xMax = 1180,
            requires = "slam",
            polys = new List<Vector2[]>
            {
                P(-300,FB, -300,-2200, -60,-2200, -60,460, 1100,460, 1100,-560, 1180,-560, 1180,-628, 1100,-628, 1100,-2200, 1400,-2200, 1400,FB),
                P(600,-540, 600,-560, 1100,-560, 1100,-540),          // the bay ledge
                P(260,-1390, 260,-1410, 820,-1410, 820,-1390),         // the top floor, left of the hatch
                P(940,-1390, 940,-1410, 1100,-1410, 1100,-1390),       // and right of it
                P(680,-1230, 680,-1390, 700,-1390, 700,-1250, 1100,-1250, 1100,-1230),   // the exit room's wall and floor
            },
            hatches = new List<Rect> { new(820, -1410, 120, 20) },
            catwalks = Gantries(80,290,300,0, 430,120,300,0, 780,-50,300,0, 430,-220,300,0, 80,-390,300,0,
                                150,-730,500,0, 700,-900,300,0, 300,-1070,300,0, -40,-1240,300,0),
            cubby = new Cubby { x0 = 1100, x1 = 1180, top = -628, floor = -560, grants = "slam", cost = 30 },   // 30 since 2026-11-04 (Matt)
            rollers = new List<RollerDef> { new(500, -730, 190, 610, 1) },
            docks = new List<DockDef>
            {
                new(-60, 180, 1, 40, 1000), new(1100, -280, -1, 40, 1000), new(-60, -980, 1, 40, 1000), new(1100, -1600, -1, 300, 1000),
            },
            signs = new List<Sign>
            {
                new(560, 410, "UP. SPARKERS DIVE: ROLL OUT OF THE RING"),
                new(760, -600, "SLAM BAY ▶"),
                new(380, -810, "JUMP, THEN F: SLAM", true, "JUMP (A), THEN (Y): SLAM"),
                new(560, -1450, "SLAM THROUGH THE HATCH", true),
            },
            cells = Pts(230,250, 580,80, 930,-90, 580,-260, 230,-430, 900,-600, 1000,-600, 400,-770, 560,-770, 850,-940, 450,-1110,
                        110,-1280, 400,-1450, 600,-1450, 1000,-1450, 820,-1290, 1000,400, 20,-150),
            checkpoints = Pts(60,460),   // the start only: no checkpoints in Deep Storage since v0.10.3 (Matt)
            exit = new Vector2(980, -1250),
            strips = Strips(240,380,0, 300,-100,1, 800,-480,0, 400,-860,2, 600,-1300,1, 500,-1700,0),
            monitors = new List<Vector2> { new(860, 160), new(820, -1000) },
            emergency = new List<Vector2> { new(1040, 200), new(-10, -300), new(1040, -820), new(-10, -1150), new(1040, -1500) },
        };

        // Level 15: a short corridor with a checkpoint at the arena door, then The Watcher's well: 1,600 px of floor with two
        // blast shields, the Watcher hanging over the middle and the teleporter pad dark at the far side until it's destroyed.
        // Two late fields flicker on in the last phase.
        static LevelDef WatchersWell() => new LevelDef
        {
            name = "The Watcher's Well",
            xMax = 2760,
            backdrop = "vault",
            requires = "watcher",
            polys = new List<Vector2[]>
            {
                P(-300,FB, -300,-300, -60,-300, -60,460, 2700,460, 2700,-300, 3000,-300, 3000,FB),
                P(-60,-300, 880,-300, 880,240, -60,240),          // the approach corridor's low ceiling
            },
            crates = new List<Rect> { new(1240, 340, 60, 120), new(2220, 340, 60, 120) },   // blast shields
            zappers = new List<ZapperDef>
            {
                new(1520, 300, 460, 2.6f, 0.45f, 0) { late = true }, new(1780, 300, 460, 2.6f, 0.45f, 0.5f) { late = true },   // 1780 (was 2000) since v0.9.2: the last phase is fought against the right door, where pinned tentacles lie from 2010
            },
            watcher = new WatcherDef { x0 = 940, x1 = 2560, y = 460, cx = 1760, doorX = 1100 },   // it wakes (and comes down) as Rivet reaches the first shield
            signs = new List<Sign>
            {
                new(110, 330, "IT HAS SEEN YOU"),
                new(560, 330, "SLAM ITS TENTACLES"),
            },
            cells = Pts(250,420, 450,420, 650,420),
            checkpoints = Pts(60,460),   // the start only: no checkpoints in Deep Storage since v0.10.3 (Matt)
            exit = new Vector2(2600, 460),
            strips = Strips(200,240,1, 600,240,0, 1200,40,2, 2300,40,1),
            emergency = new List<Vector2> { new(400, 210), new(1010, 300), new(2560, 200) },
        };
    }
}
