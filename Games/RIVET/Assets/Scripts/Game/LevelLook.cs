using Rivet.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Rivet.Game
{
    // Each built-in level's colour and light signature (art review item 10), so screenshots are recognisable.
    // Values scale the shared light recipe in LevelLighting; the grade tweaks sit in a second volume (priority 11)
    // on top of the shared Resources/RivetLevelVolume, overriding only what they name.
    public class LevelLook
    {
        public Color lamp = new(1f, 0.8f, 0.52f);
        public float lampScale = 1, skyScale = 1, acidScale = 1, beaconScale = 1, moteScale = 1;
        public float temperature, tint, saturation = float.NaN, exposure = float.NaN;
        public float lift = float.NaN;  // LiftGammaGain lift offset: below 0 lets the unlit frame fall to true black
        public Color filter = Color.white;
        public bool dockDoor;           // L1: a big warm loading-dock door light from the right edge
        public bool vatUplight;         // L5: green up-light from the vats onto the back wall
        public bool stasisGlow;         // Deep Storage L1: a faint blue glow left in the dead stasis cradle
        public bool thinSkylights;       // keep about 60% of the skylights, unevenly
        public float ambientScale = 1;  // multiplies the near-black flat ambient: raise it where landing targets must read
        public float skyFromAbove;      // L9-11: light from the top of the shaft, 0 = none
        public enum KeyKind { None, DockShaft, Pendant, RoofBreach, GantryFlood, WindowShaft, VatLamp, PipeSpill, CollapseShaft }
        public KeyKind key; public float keyX;   // the level's one motivated key light, built at keyX (warehouse key-light preview v1)

        // index: the built-in level (0-18); anything else (custom levels, challenges) gets the plain recipe
        public static LevelLook For(int story) => ForOld(OldIndex(story));

        // The table below was written for the five-level Deep Storage (v0.9.8 numbering: 0-4 vault, 5-15 warehouse,
        // 16-18 city). Since v0.10.0 the vault has fifteen levels, so map each story index back to its table row.
        public static int OldIndex(int story)
        {
            if (story < 0) return story;
            if (story >= Levels.CityStart)
            {
                // the city's fifteen levels (2026-11-09): the first two keep their rows; Levels 29-35 use the Broken Streets row and the
                // Burning Blocks (Level 36) and what follows use its row, until each stratum has its own look (Phase 1)
                if (CityUnderground.Enabled(story)) return 20;   // Phase 2 test: the cold green Underground (Level 32)
                if (CityAtmosphere.Enabled(story)) return 19;   // the Phase 1 look, approved on Level 28 and rolled out over the Streets (Levels 27-31)
                if (story == Levels.CityStart) return 16;
                return story >= Levels.BurningBlocksLevel ? 18 : 17;
            }
            if (story >= Levels.WarehouseStart) return story - 10;
            // vault strata: Cradle Deck -> Stasis Vault / Corridor rows, Galleries -> Halls, Drone Works -> Shaft, Threshold -> Shaft/Well
            if (story <= 1) return 0;
            if (story <= 3) return 1;
            if (story <= 7) return 2;
            if (story <= 13) return 3;
            return 4;
        }

        static LevelLook ForOld(int index) => index switch
        {
            // Act One, Deep Storage: darker and colder than the warehouse; the strip lights and emergency lamps are the
            // light (DeepStorageVisuals), with no skylights and no warm lamps
            // (brighter since v0.8.1, Matt: the dark is kept for The Watcher's Well)
            0 => new LevelLook { temperature = -14, saturation = -14, exposure = 0.6f, lampScale = 0, stasisGlow = true, lift = -0.005f },  // Stasis Vault: the dead cradle's last blue (lighting plan prototype: true blacks)
            1 => new LevelLook { temperature = -18, saturation = -16, exposure = 0.6f, lampScale = 0, lift = -0.005f },           // Security Corridor
            2 => new LevelLook { temperature = -10, saturation = -12, exposure = 0.6f, lampScale = 0, lift = -0.005f },           // Sentry Halls
            3 => new LevelLook { temperature = -16, saturation = -14, exposure = 0.65f, lampScale = 0, lift = -0.005f },          // Drone Shaft
            4 => new LevelLook { temperature = -6, tint = 10, saturation = -10, exposure = 0.05f, lampScale = 0 },   // no lift: the Well is already the dark one (its magenta-only key is a separate, unapproved feature) // Watcher's Well: dark, magenta
            // Act Two, the warehouse
            5 => new LevelLook { thinSkylights = true, ambientScale = 4f, dockDoor = true, temperature = 6, key = KeyKind.DockShaft, keyX = 1700, skyScale = 0.6f },                                         // Loading Floor
            6 => new LevelLook { thinSkylights = true, ambientScale = 4f, acidScale = 1.4f, lampScale = 0.8f, tint = -6, key = KeyKind.GantryFlood, keyX = 1480, skyScale = 0.6f },                           // Spillway: the acid pits light the floor
            7 => new LevelLook { skyScale = 1.0f, lampScale = 1.3f, temperature = -14, saturation = -18, exposure = 1.7f, ambientScale = 5f, key = KeyKind.WindowShaft, keyX = 3100 },   // brighter ambient (Matt): landing targets must read; no extra shadow lift removal   // Abandoned Warehouse: cold and quiet
            8 => new LevelLook { thinSkylights = true, ambientScale = 4f, beaconScale = 2.6f, lampScale = 0.8f, key = KeyKind.Pendant, keyX = 2300, skyScale = 0.6f, temperature = 10, filter = new Color(1f, 0.95f, 0.88f) }, // Freight Lifts: amber beacons
            9 => new LevelLook { thinSkylights = true, ambientScale = 4f, vatUplight = true, tint = -8, skyScale = 0.6f, key = KeyKind.VatLamp, keyX = 3100 },                           // Chemical Vats
            10 => new LevelLook { thinSkylights = true, ambientScale = 4f, acidScale = 1.7f, skyScale = 0.45f, lampScale = 0.6f, tint = -12, key = KeyKind.PipeSpill, keyX = 2480 },          // Acid Hall: the acid is the key light
            11 => new LevelLook { thinSkylights = true, ambientScale = 4f, beaconScale = 2.2f, filter = new Color(1f, 0.9f, 0.9f), skyScale = 0.5f, key = KeyKind.RoofBreach, keyX = 2400 },  // Sinking Lifts: red beacons dominate
            12 => new LevelLook { thinSkylights = true, ambientScale = 4f, lamp = new Color(1f, 0.55f, 0.28f), lampScale = 1.2f, moteScale = 1.8f, temperature = 12, saturation = -4, skyScale = 0.5f, key = KeyKind.CollapseShaft, keyX = 3240 }, // Rotting Gantries
            13 => new LevelLook { skyFromAbove = 0.5f },                                                       // Stairwell Shaft
            14 => new LevelLook { skyFromAbove = 0.8f, exposure = 1.0f },                                      // Rusted Stack
            15 => new LevelLook { skyFromAbove = 1.2f, exposure = 1.15f, temperature = 8 },                   // Chain Tower: near-daylight at the top
            // Act Three, The Devastation: smoky dusk, warmer and darker as the fires get closer
            // (art pass v1, item 8: less exposure and a less warm filter, so Rivet, the Scampers and orbs stand out of the brown)
            16 => new LevelLook { temperature = 10, saturation = -14, exposure = 1.1f, filter = new Color(1f, 0.96f, 0.92f) },  // Fallen Overpass
            17 => new LevelLook { temperature = 14, saturation = -10, exposure = 1.1f, filter = new Color(1f, 0.94f, 0.9f) },  // Broken Streets
            18 => new LevelLook { temperature = 20, saturation = -6, exposure = 1.15f, filter = new Color(1f, 0.92f, 0.86f) },  // Burning Blocks
            20 => new LevelLook { temperature = -10, tint = -34, saturation = -14, exposure = 1.35f, filter = new Color(0.9f, 1f, 0.94f), lift = -0.003f },   // the Underground test: cold green fluorescent, deep blacks
            19 => new LevelLook { temperature = 2, saturation = -20, exposure = 1.45f, filter = Color.white, lift = -0.0025f },   // Broken Streets, Phase 1 prototype: cold, matte, true blacks between the fires
            _ => new LevelLook(),
        };

        public bool HasGrade => temperature != 0 || tint != 0 || !float.IsNaN(saturation) || !float.IsNaN(exposure) || filter != Color.white || !float.IsNaN(lift);

        public void AddGradeVolume(GameObject host)
        {
            if (!HasGrade) return;
            var vol = host.AddComponent<Volume>();
            vol.isGlobal = true; vol.priority = 11;
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            if (temperature != 0 || tint != 0) { var wb = p.Add<WhiteBalance>(true); wb.temperature.Override(temperature); wb.tint.Override(tint); }
            if (!float.IsNaN(saturation) || !float.IsNaN(exposure) || filter != Color.white)
            {
                var ca = p.Add<ColorAdjustments>();
                if (!float.IsNaN(saturation)) ca.saturation.Override(saturation);
                if (!float.IsNaN(exposure)) ca.postExposure.Override(exposure);
                if (filter != Color.white) ca.colorFilter.Override(filter);
            }
            if (!float.IsNaN(lift))
            {
                var lgg = p.Add<LiftGammaGain>(true); lgg.lift.Override(new Vector4(1, 1, 1, lift));
                var smh = p.Add<ShadowsMidtonesHighlights>(true); smh.shadows.Override(new Vector4(1, 1, 1, 0));   // drop the shared grade's shadow lift
            }
            vol.sharedProfile = p;
        }

        // Extra signature lights, built under the level's Lighting object.
        public void AddSignatureLights(LevelDef def, Transform parent)
        {
            if (dockDoor)
            {
                // a wide warm spill through an open loading-dock door just past the level's right edge
                var l = MakeLight("Dock Door Light", parent, RivetSpace.ToWorld(def.xMax + 260, 300, -1.6f), LightType.Spot, new Color(1f, 0.74f, 0.45f), 42, 16);
                l.transform.localRotation = Quaternion.LookRotation(new Vector3(-1f, -0.35f, 0.25f));
                l.spotAngle = 75; l.innerSpotAngle = 30;
            }
            if (stasisGlow)
            {
                var l = MakeLight("Stasis Glow", parent, RivetSpace.ToWorld(210, 300, -1.2f), LightType.Point, new Color(0.45f, 0.7f, 1f), 3.5f, 4.5f);
            }
            if (vatUplight)
                foreach (var a in def.toxic)
                    for (float x = a.x + 100; x < a.y; x += 420)
                    {
                        // green light thrown up the back wall from the vats below
                        var l = MakeLight("Vat Uplight", parent, RivetSpace.ToWorld(x, a.z + 20, 0.6f), LightType.Spot, new Color(0.45f, 1f, 0.35f), 14, 7);
                        l.transform.localRotation = Quaternion.LookRotation(new Vector3(0, 1f, 0.35f));
                        l.spotAngle = 70; l.innerSpotAngle = 25;
                    }
            if (skyFromAbove > 0 && def.vertical)
            {
                // daylight falling down the shaft from the open top: bright up high, gone by the floor
                var top = MakeLight("Shaft Daylight", parent, RivetSpace.ToWorld(def.xMax / 2, def.roof - 150, -1.5f), LightType.Spot, new Color(0.85f, 0.92f, 0.9f), 120 * skyFromAbove, (460 - def.roof) / 100f * 0.75f);
                top.transform.localRotation = Quaternion.LookRotation(new Vector3(0, -1f, 0.12f));
                top.spotAngle = 95; top.innerSpotAngle = 40;
            }
        }

        static Light MakeLight(string name, Transform parent, Vector3 pos, LightType type, Color c, float intensity, float range)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.transform.SetParent(parent, false); l.transform.localPosition = pos;
            l.type = type; l.color = c; l.intensity = intensity; l.range = range; l.shadows = LightShadows.None;
            return l;
        }
    }
}
