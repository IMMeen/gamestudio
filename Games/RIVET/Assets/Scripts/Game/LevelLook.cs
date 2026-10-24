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
        public Color filter = Color.white;
        public bool dockDoor;           // L1: a big warm loading-dock door light from the right edge
        public bool vatUplight;         // L5: green up-light from the vats onto the back wall
        public float skyFromAbove;      // L9-11: light from the top of the shaft, 0 = none

        // index: the built-in level (0-18); anything else (custom levels, challenges) gets the plain recipe
        public static LevelLook For(int index) => index switch
        {
            // Act One, Deep Storage: darker and colder than the warehouse; the strip lights and emergency lamps are the
            // light (DeepStorageVisuals), with no skylights and no warm lamps
            0 => new LevelLook { temperature = -14, saturation = -18, exposure = 0.25f, lampScale = 0 },          // Stasis Vault
            1 => new LevelLook { temperature = -18, saturation = -20, exposure = 0.3f, lampScale = 0 },           // Security Corridor
            2 => new LevelLook { temperature = -12, saturation = -16, exposure = 0.3f, lampScale = 0 },           // Sentry Halls
            3 => new LevelLook { temperature = -16, saturation = -18, exposure = 0.35f, lampScale = 0 },          // Drone Shaft
            4 => new LevelLook { temperature = -6, tint = 10, saturation = -10, exposure = 0.3f, lampScale = 0 }, // Watcher's Well: magenta
            // Act Two, the warehouse
            5 => new LevelLook { dockDoor = true, temperature = 6 },                                         // Loading Floor
            6 => new LevelLook { acidScale = 1.4f, lampScale = 0.8f, tint = -6 },                           // Spillway: the acid pits light the floor
            7 => new LevelLook { skyScale = 1.25f, lampScale = 0.6f, temperature = -18, saturation = -22 },   // Abandoned Warehouse: cold and quiet
            8 => new LevelLook { beaconScale = 2.6f, lampScale = 0.8f, temperature = 10, filter = new Color(1f, 0.95f, 0.88f) }, // Freight Lifts: amber beacons
            9 => new LevelLook { vatUplight = true, tint = -8, skyScale = 0.85f },                           // Chemical Vats
            10 => new LevelLook { acidScale = 1.7f, skyScale = 0.6f, lampScale = 0.6f, tint = -12 },          // Acid Hall: the acid is the key light
            11 => new LevelLook { beaconScale = 2.2f, filter = new Color(1f, 0.9f, 0.9f), skyScale = 0.8f },  // Sinking Lifts: red beacons dominate
            12 => new LevelLook { lamp = new Color(1f, 0.55f, 0.28f), lampScale = 1.2f, moteScale = 1.8f, temperature = 12, saturation = -4 }, // Rotting Gantries
            13 => new LevelLook { skyFromAbove = 0.5f },                                                       // Stairwell Shaft
            14 => new LevelLook { skyFromAbove = 0.8f, exposure = 1.0f },                                      // Rusted Stack
            15 => new LevelLook { skyFromAbove = 1.2f, exposure = 1.15f, temperature = 8 },                   // Chain Tower: near-daylight at the top
            // Act Three, The Devastation: smoky dusk, warmer and darker as the fires get closer
            16 => new LevelLook { temperature = 14, saturation = -18, exposure = 1.5f, filter = new Color(1f, 0.93f, 0.86f) },  // Fallen Overpass
            17 => new LevelLook { temperature = 18, saturation = -14, exposure = 1.5f, filter = new Color(1f, 0.9f, 0.82f) }, // Broken Streets
            18 => new LevelLook { temperature = 24, saturation = -8, exposure = 1.5f, filter = new Color(1f, 0.86f, 0.76f) },   // Burning Blocks
            _ => new LevelLook(),
        };

        public bool HasGrade => temperature != 0 || tint != 0 || !float.IsNaN(saturation) || !float.IsNaN(exposure) || filter != Color.white;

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
