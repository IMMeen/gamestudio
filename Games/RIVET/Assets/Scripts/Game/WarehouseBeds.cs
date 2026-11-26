using Rivet.Sim;
using UnityEngine;

namespace Rivet.Game
{
    // Ambient beds for the warehouse levels, 16 to 26 (Matt, 2026-11-06): a quiet looping floor (machinery hum, acid
    // bubbling, wind in the shafts) and sparse one-shots (drips, creaking metal, a far clank) per level. Every weight is
    // 0..1 of RivetAudio's bed ceiling, which sits well under the effects and the wind, so jumps, landings and hurts read.
    // Docs/Reviews/Warehouse_Audio_v1/README.md lists what each level gets.
    public struct Bed
    {
        public float hum, wind, bubble, drip, creak, clank, distant;   // distant: the far city (sirens, a collapse, fire crackle), the city's one-shot
        public bool Any => hum + wind + bubble + drip + creak + clank + distant > 0;
    }

    public static class WarehouseBeds
    {
        // (hum, wind, bubble, drip, creak, clank) by story index 15..25
        static readonly Bed[] Table =
        {
            new Bed { hum = 0.35f, wind = 0.15f, drip = 0.35f, creak = 0.2f, clank = 0.5f },                 // 16 The Loading Floor: the line stopped, a far machine still ticking over
            new Bed { hum = 0.15f, wind = 0.10f, bubble = 0.8f, drip = 0.6f, creak = 0.2f },                 // 17 The Spillway: acid chuckling in its pits
            new Bed { hum = 0f, wind = 0.35f, drip = 0.3f, creak = 0.5f },                                   // 18 The Abandoned Warehouse: cold and quiet, wind and settling metal
            new Bed { hum = 0.6f, wind = 0.10f, bubble = 0.3f, drip = 0.2f, creak = 0.4f, clank = 0.6f },    // 19 The Freight Lifts: lift motors and clanking guides
            new Bed { hum = 0.4f, wind = 0.10f, bubble = 0.6f, drip = 0.3f, creak = 0.2f },                  // 20 The Chemical Vats: pump hum, vats bubbling
            new Bed { hum = 0f, wind = 0.15f, bubble = 1.0f, drip = 0.5f, creak = 0.2f },                    // 21 The Acid Hall: the acid is the sound
            new Bed { hum = 0.5f, wind = 0.10f, bubble = 0.5f, drip = 0.2f, creak = 0.5f, clank = 0.4f },    // 22 The Sinking Lifts: strained motors, acid below
            new Bed { hum = 0f, wind = 0.40f, bubble = 0.4f, drip = 0.3f, creak = 1.0f, clank = 0.2f },      // 23 The Rotting Gantries: rotten steel groaning over the pits
            new Bed { hum = 0.2f, wind = 1.0f, drip = 0.3f, creak = 0.6f },                                  // 24 The Stairwell Shaft: wind up the well
            new Bed { hum = 0.1f, wind = 0.9f, drip = 0.2f, creak = 0.9f },                                  // 25 The Rusted Stack: wind and rust groaning
            new Bed { hum = 0.15f, wind = 1.0f, drip = 0.2f, creak = 0.5f, clank = 0.6f },                   // 26 The Chain Tower: wind and chains knocking
        };

        // the bed for a built-in warehouse level; acid bubbling only sounds where the level has acid
        public static Bed For(int levelIndex, LevelDef def)
        {
            if (levelIndex < Levels.WarehouseStart || levelIndex >= Levels.CityStart) return default;
            int k = levelIndex - Levels.WarehouseStart;
            if (k >= Table.Length) return default;
            var b = Table[k];
            if (def == null || def.toxic.Count == 0) b.bubble = 0;
            return b;
        }
    }

    // Ambient beds for the city, Levels 27-41 (city critique 2026-11-09: the cityDistant clip was only ever played in the
    // rooftop cutscene). Wind is the floor; it gets stronger and colder up the strata, the far city is a rare one-shot, and
    // the underground swaps wind for drips and a low hum. Acid bubbling only where the level has toxic pits. Placeholder
    // levels take the street bed until they are built.
    public static class CityBeds
    {
        // by stratum: streets (27-31), underground (32-35), rooftops (36-41)
        static readonly Bed Streets = new Bed { hum = 0f, wind = 0.45f, bubble = 0.5f, drip = 0f, creak = 0.5f, clank = 0.3f, distant = 0.6f };
        static readonly Bed Underground = new Bed { hum = 0.45f, wind = 0.12f, bubble = 0.4f, drip = 0.8f, creak = 0.3f, clank = 0.4f, distant = 0.15f };
        static readonly Bed Rooftops = new Bed { hum = 0.1f, wind = 0.9f, bubble = 0.3f, drip = 0f, creak = 0.4f, clank = 0.2f, distant = 0.8f };

        public static Bed For(int levelIndex, LevelDef def)
        {
            if (levelIndex < Levels.CityStart || levelIndex >= Levels.Count) return default;
            var b = levelIndex <= 30 ? Streets : levelIndex <= 34 ? Underground : Rooftops;
            if (def == null || def.toxic.Count == 0) b.bubble = 0;
            return b;
        }
    }
}
