using System.Collections.Generic;
using UnityEngine;

namespace Rivet.Sim
{
    // The sandbox: one long test level with a section per power, each with an easy part then a hard part, a checkpoint
    // at its start and a sign naming the power and its controls. Rivet starts with every power. Played from the title
    // menu's Sandbox button; it never touches the story wallet or progress.
    //
    //   1 Roll          x     0-2300   ramps, a ramp-launched pit, a hill, then a Heavy Loader on the flat (quick test)
    //   2 Jump          x  2300-4700   crate steps, pits, a raised block, a long gap, catwalk stairs
    //   3 Magnetism     x  4700-6650   chains over acid: evenly spaced, a rest pillar, then wider and shorter
    //   4 Double Jump   x  6650-8900   a tall step, a 400 px gap, a high ledge across a void
    //   5 Wall Jump     x  8900-11000  a wide 400 px shaft, then a narrow 700 px one
    //   6 Glide         x 11000-13600  a 450 px glide over acid, then a 900 px one
    //   7 Shield        x 13600-15800  timed zappers, always-on zappers, a turret gauntlet
    //   8 Static Burst  x 15800-18450  a lone crawler, a pair, a crawler on a catwalk, a drone, a pack of three
    //   9 Corrupted     x 18450-22000  Heavy Loaders: one wandering towards two orbs, a pair converging on an orb
    //     Robots                       on a pallet, then two guarding the exit (double jump over, burst or shield)
    public static class Sandbox
    {
        const float FB = Levels.FB;
        const float BotY = 460 - RivetSim.BOT_R;   // a crawler's centre on the floor

        static Vector2[] P(params float[] xy)
        {
            var pts = new Vector2[xy.Length / 2];
            for (int i = 0; i < pts.Length; i++) pts[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]);
            return pts;
        }

        static Vector3 Acid(float x0, float x1) => new(x0, x1, RivetSim.TOX);

        public static LevelDef Level() => new LevelDef
        {
            name = "Sandbox",
            id = "sandbox",
            xMax = 22000,
            roof = -1300,          // high, so the shafts and the glide towers have head room (chains hang from a girder)
            camMin = -800,
            fixedPowers = true,
            powerJump = true, powerMagnet = true, powerDouble = true,
            powerWallJump = true, powerGlide = true, powerShield = true, powerBurst = true,
            polys = new List<Vector2[]>
            {
                // 1 Roll: left wall and the first floor, up to the ramp-launched pit
                P(-300,FB, -300,-1400, -60,-1400, -60,460, 1150,460, 1150,FB),
                // 1 Roll: a hill, then on into 2 Jump up to its first pit
                P(1290,FB, 1290,460, 1500,460, 1700,370, 1800,370, 2000,460, 2900,460, 2900,FB),
                // 2 Jump: a raised block, a long gap, then the floor under the catwalk stairs, on into 3 Magnetism
                P(3020,FB, 3020,460, 3300,460, 3300,350, 3500,350, 3500,FB),
                P(3740,FB, 3740,360, 3950,360, 3950,460, 4900,460, 4900,FB),
                // 3 Magnetism: the girder the chains hang from, and a rest pillar between the two acid pools
                P(4850,30, 6650,30, 6650,60, 4850,60),
                P(5560,FB, 5560,430, 5700,430, 5700,FB),
                // 4 Double Jump: a 200 px step, a 400 px gap, a ledge 160 px higher across a void
                P(6650,FB, 6650,460, 7100,460, 7100,260, 7300,260, 7300,FB),
                P(7700,FB, 7700,300, 7900,300, 7900,FB),
                // ... then the floor through 5 Wall Jump to the 6 Glide launch tower
                P(8150,FB, 8150,140, 8350,140, 8350,460, 11250,460, 11250,260, 11450,260, 11450,FB),
                // 5 Wall Jump: shaft A (150 px wide, 400 tall); its left wall stops 80 px off the floor to let Rivet in
                P(9200,380, 9200,60, 9300,60, 9300,380),
                P(9450,460, 9450,60, 9800,60, 9800,460),
                // 5 Wall Jump: shaft B (110 px wide, 700 tall)
                P(10050,380, 10050,-240, 10160,-240, 10160,380),
                P(10270,460, 10270,-240, 10600,-240, 10600,460),
                // 6 Glide: the first landing platform
                P(11900,FB, 11900,260, 12100,260, 12100,FB),
                // 6 Glide landing, 7 Shield corridor and its turret step, 8 Static Burst floor, right wall
                P(13000,FB, 13000,330, 13200,330, 13200,460, 15600,460, 15600,330, 15800,330, 15800,460,
                  22000,460, 22000,-1400, 22250,-1400, 22250,FB),
                // 7 Shield: the corridor's ceiling, so the zappers can't be jumped
                P(13900,180, 15500,180, 15500,220, 13900,220),
            },
            ramps = new List<Ramp> { new(300, 400, 35), new(650, 800, 60), new(1000, 1150, 78) },
            pits = new List<Vector3> { new(1150, 1290, 460), new(2900, 3020, 460) },
            crates = new List<Rect>
            {
                new(2450, 420, 60, 40), new(2560, 380, 60, 80),    // 2 Jump: crate steps
                new(11130, 370, 70, 90),                           // 6 Glide: a step up to the tower
                new(20700, 420, 100, 40),                          // 9 Corrupted Robots: the pallet the pair converge on
            },
            catwalks = new List<CatwalkDef>
            {
                new(4050, 350, 110, false), new(4230, 240, 110, false), new(4410, 130, 110, false),   // 2 Jump stairs
                new(17300, 360, 300, false),                                                          // 8 a bot's beat
            },
            toxic = new List<Vector3> { Acid(4900, 5560), Acid(5700, 6650), Acid(11450, 11900), Acid(12100, 13000) },
            chains = new List<ChainDef>
            {
                new(5050, 260, 60), new(5390, 260, 60),                            // easy: 340 apart, long
                new(5880, 250, 60), new(6230, 230, 60), new(6560, 250, 60),       // hard: wider, shorter
            },
            zappers = new List<ZapperDef>
            {
                new(14100, 220, 460, 2.4f, 0.5f), new(14400, 220, 460, 2.0f, 0.55f, 0.4f),     // easy: time them
                new(14800, 220, 460), new(14950, 220, 460),                                   // hard: always on
                new(15200, 220, 460, 0.9f, 0.5f, 0.2f),                                       // hard: too fast to time
            },
            turrets = new List<TurretDef>
            {
                new(15590, 440, -1, 1.1f, 450, 750), new(15590, 385, -1, 1.5f, 450, 750, 0.5f),
            },
            bots = new List<BotDef>
            {
                new(16100, BotY, 16400, BotY, 70),                                             // easy: one slow crawler
                new(16700, BotY, 17000, BotY, 90), new(16700, BotY, 17000, BotY, 90, 0.5f),   // a pair
                new(17320, 346, 17580, 346, 80, 0.2f),                                         // on the catwalk
                new(17750, 300, 17750, 440, 110),                                              // a drone over the floor
                new(17950, BotY, 18200, BotY, 120), new(17950, BotY, 18200, BotY, 120, 0.33f),
                new(17950, BotY, 18200, BotY, 120, 0.66f),                                     // a pack of three
            },
            signs = new List<Sign>
            {
                new(40, 290, "1  ROLL  ◄ ►", false, "1  ROLL  LEFT STICK"),
                new(2330, 290, "2  JUMP  SPACE", false, "2  JUMP  (A)"),
                new(4730, 290, "3  MAGNETISM  JUMP, THEN X", false, "3  MAGNETISM  JUMP, THEN (X)"),
                new(6680, 290, "4  DOUBLE JUMP  JUMP AGAIN IN THE AIR", false, "4  DOUBLE JUMP  (A) AGAIN IN THE AIR"),
                new(8930, 290, "5  WALL JUMP  JUMP AT A WALL, THEN JUMP AGAIN", false, "5  WALL JUMP  (A) AT A WALL, THEN (A) AGAIN"),
                new(10700, 290, "6  GLIDE  JUMP, THEN HOLD G", false, "6  GLIDE  JUMP, THEN HOLD RT"),
                new(13230, 290, "7  SHIELD  HOLD C (2 S)", false, "7  SHIELD  HOLD LT (2 S)"),
                new(15830, 290, "8  STATIC BURST  F", false, "8  STATIC BURST  (Y)"),
                new(18480, 290, "9  CORRUPTED ROBOTS"),
            },
            cells = new List<Vector2>
            {
                new(350, 400), new(720, 380), new(1220, 330), new(1750, 330), new(2270, 420),
                new(2590, 340), new(2960, 380), new(3400, 300), new(3620, 250), new(3850, 320), new(4460, 90),
                new(5050, 250), new(5390, 250), new(5880, 240), new(6230, 230),
                new(7200, 200), new(7500, 200), new(7800, 250), new(8030, 150), new(8250, 90),
                new(9380, 100), new(10215, 100), new(10215, -200), new(10450, -290),
                new(11680, 240), new(12400, 260), new(12700, 300),
                new(14250, 400), new(14875, 400), new(15300, 400), new(15700, 300),
                new(16250, 380), new(16850, 380), new(17450, 300), new(17700, 250), new(18075, 380),
                new(19500, 420), new(19700, 420), new(20750, 385), new(21600, 300),
            },
            checkpoints = new List<Vector2>
            {
                new(60, 460), new(2380, 460), new(4780, 460), new(5630, 430), new(6730, 460), new(8980, 460),
                new(11080, 460), new(13680, 460), new(15880, 460), new(18530, 460), new(19950, 460),
            },
            exit = new Vector2(21850, 460),
            loaders = new List<LoaderDef>
            {
                new(2050, 460, 2030, 2300, 1),                        // 1: one near the start, on the flat after the hill, for a quick test
                new(19000, 460, 18850, 19750, 1),                     // easy: one Loader, wandering towards two orbs
                new(20200, 460, 20150, 20690, 1, 0.3f),               // hard: a pair either side of the pallet orb
                new(21300, 460, 20810, 21350, -1, 0.6f),
                new(21480, 460, 21450, 21560, 1, 0.5f),               // hard: two guarding the exit
                new(21720, 460, 21640, 21760, -1),
            },
            skylights = Skylights(),
            lamps = new List<Vector2> { new(2000, 170), new(6900, 170), new(9900, -350), new(13400, 170), new(16600, 170), new(19300, 170), new(20750, 170), new(21600, 170) },
        };

        static List<Vector2Int> Skylights()
        {
            var s = new List<Vector2Int>();
            for (int x = 300, k = 0; x < 21900; x += 640, k++) s.Add(new Vector2Int(x, k % 3 == 1 ? 0 : 1));
            return s;
        }
    }
}
